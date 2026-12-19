using System.Net;
using System.Text;

using Dapr.Client;

using Hexalith.EventStore.Client.Secrets;
using Hexalith.EventStore.Contracts.Secrets;
using Hexalith.EventStore.HealthChecks;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Security;

/// <summary>
/// Unit tests covering the full I/O &amp; Edge-Case Matrix for <see cref="DaprOpenBaoSecretProvider"/>,
/// <see cref="DaprSecretIdempotencyDigestKeyProvider"/>, <see cref="JwtWorkloadAssertionIssuer"/> OpenBao integration,
/// <see cref="DaprSecretStoreHealthCheck"/>, and static boundary guards against Vault/OpenBao SDKs or BulkGetSecret.
/// </summary>
public sealed class DaprOpenBaoSecretProviderTests
{
    private static readonly string RepoRoot = Path.GetFullPath(
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    [Fact]
    public async Task GetSecretAsync_ValidMap_CachesWithinMaxAgeAndRecordsReadinessAcknowledgement()
    {
        var clock = new ControllableTimeProvider(new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero));
        string runtimeSecret = $"gen1-{Guid.NewGuid():N}";
        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = daprClient.GetSecretAsync("openbao", "eventstore/oidc-workload-client", null, Arg.Any<CancellationToken>())
            .Returns(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["generation"] = "gen-1",
                ["clientId"] = "eventstore-prod",
                ["clientSecret"] = runtimeSecret,
            });

        using var provider = new DaprOpenBaoSecretProvider(daprClient, timeProvider: clock);
        SecretMapDescriptor descriptor = CreateOidcDescriptor("eventstore/oidc-workload-client", TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15));

        using SecretRetrievalResult first = await provider.GetSecretAsync(descriptor);
        first.Generation.ShouldBe("gen-1");
        first.TryGetNonSecret("clientId", out string clientId).ShouldBeTrue();
        clientId.ShouldBe("eventstore-prod");
        first.TryGetSensitiveUtf8("clientSecret", out string secret).ShouldBeTrue();
        secret.ShouldBe(runtimeSecret);
        first.ToString().ShouldNotContain(runtimeSecret);

        // Advance time within maxAge -> cache hit, no second DAPR call.
        clock.Advance(TimeSpan.FromMinutes(4));
        using SecretRetrievalResult second = await provider.GetSecretAsync(descriptor);
        second.Generation.ShouldBe("gen-1");
        _ = await daprClient.Received(1).GetSecretAsync("openbao", "eventstore/oidc-workload-client", null, Arg.Any<CancellationToken>());

        SecretReadinessSnapshot snapshot = provider.GetReadinessSnapshots().Single();
        snapshot.IsReady.ShouldBeTrue();
        snapshot.AcknowledgedGeneration.ShouldBe("gen-1");
        snapshot.FailureCategory.ShouldBeNull();
    }

    [Fact]
    public async Task GetSecretAsync_CacheExpiryAndFailedRefresh_ZeroesExpiredBuffersAndNeverServesStale()
    {
        var clock = new ControllableTimeProvider(new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero));
        DaprClient daprClient = Substitute.For<DaprClient>();
        const string sensitiveValue = "expired-secret-must-be-zeroed";
        int callCount = 0;
        _ = daprClient.GetSecretAsync("openbao", "eventstore/oidc-workload-client", null, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                callCount++;
                if (callCount == 1)
                {
                    return Task.FromResult(new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["generation"] = "gen-1",
                        ["clientId"] = "eventstore-prod",
                        ["clientSecret"] = sensitiveValue,
                    });
                }

                throw new InvalidOperationException("raw-provider-error-" + sensitiveValue);
            });

        using var provider = new DaprOpenBaoSecretProvider(
            daprClient,
            Options.Create(new DaprOpenBaoSecretProviderOptions { FailedRefreshRecheckInterval = TimeSpan.FromSeconds(10) }),
            timeProvider: clock);
        SecretMapDescriptor descriptor = CreateOidcDescriptor("eventstore/oidc-workload-client", TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15));

        SecretRetrievalResult initial = await provider.GetSecretAsync(descriptor);
        SecretBuffer ownedBuffer = initial.SensitiveValues["clientSecret"];
        initial.Dispose();
        ownedBuffer.IsDisposed.ShouldBeTrue();

        // Advance past maxAge -> refresh fails -> expired secret is NEVER returned, readiness turns false, error is value-free.
        clock.Advance(TimeSpan.FromMinutes(6));
        SecretRetrievalException failure = await Should.ThrowAsync<SecretRetrievalException>(
            async () => await provider.GetSecretAsync(descriptor));
        failure.FailureCategory.ShouldBe("store-unavailable");
        failure.ToString().ShouldNotContain(sensitiveValue);

        // Readiness remains false during bounded recheck window without hammering DAPR.
        SecretReadinessSnapshot boundedCheck = await provider.ValidateReadinessAsync(descriptor);
        boundedCheck.IsReady.ShouldBeFalse();
        boundedCheck.AcknowledgedGeneration.ShouldBeNull();
        boundedCheck.FailureCategory.ShouldBe("store-unavailable");
        callCount.ShouldBe(2);
    }

    [Fact]
    public async Task GetSecretAsync_PlannedRotation_AtomicallySwapsGenerationAndSupportsRollback()
    {
        var clock = new ControllableTimeProvider(new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero));
        DaprClient daprClient = Substitute.For<DaprClient>();
        string gen1Value = $"mat1-{Guid.NewGuid():N}";
        string gen2Value = $"mat2-{Guid.NewGuid():N}";
        string currentGeneration = "gen-1";
        string currentSecret = gen1Value;

        _ = daprClient.GetSecretAsync("openbao", "eventstore/oidc-workload-client", null, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["generation"] = currentGeneration,
                ["clientId"] = "eventstore-prod",
                ["clientSecret"] = currentSecret,
            }));

        using var provider = new DaprOpenBaoSecretProvider(daprClient, timeProvider: clock);
        SecretMapDescriptor descriptor = CreateOidcDescriptor("eventstore/oidc-workload-client", TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(10));

        using (SecretRetrievalResult r1 = await provider.GetSecretAsync(descriptor))
        {
            r1.Generation.ShouldBe("gen-1");
            r1.TryGetSensitiveUtf8("clientSecret", out string s1).ShouldBeTrue();
            s1.ShouldBe(gen1Value);
        }

        // Publish gen-2 during overlap window and advance past maxAge -> consumer swaps atomically & acknowledges gen-2.
        currentGeneration = "gen-2";
        currentSecret = gen2Value;
        clock.Advance(TimeSpan.FromMinutes(3));

        using (SecretRetrievalResult r2 = await provider.GetSecretAsync(descriptor))
        {
            r2.Generation.ShouldBe("gen-2");
            r2.TryGetSensitiveUtf8("clientSecret", out string s2).ShouldBeTrue();
            s2.ShouldBe(gen2Value);
        }

        SecretReadinessSnapshot ack = await provider.ValidateReadinessAsync(descriptor);
        ack.IsReady.ShouldBeTrue();
        ack.AcknowledgedGeneration.ShouldBe("gen-2");

        // Rollback by publishing restored generation gen-3 carrying prior credential -> consumer swaps cleanly.
        currentGeneration = "gen-3-rollback";
        currentSecret = gen1Value;
        clock.Advance(TimeSpan.FromMinutes(3));

        using SecretRetrievalResult r3 = await provider.GetSecretAsync(descriptor);
        r3.Generation.ShouldBe("gen-3-rollback");
        r3.TryGetSensitiveUtf8("clientSecret", out string s3).ShouldBeTrue();
        s3.ShouldBe(gen1Value);
    }

    [Theory]
    [InlineData("missing-key", "missing-key")]
    [InlineData("extra-key", "unexpected-key")]
    [InlineData("missing-generation", "invalid-generation")]
    [InlineData("wrong-generation", "generation-mismatch")]
    [InlineData("invalid-store", "invalid-store-name")]
    [InlineData("cache-gte-overlap", "invalid-descriptor")]
    [InlineData("bad-base64", "invalid-shape")]
    [InlineData("short-base64", "invalid-shape")]
    [InlineData("private-key-in-public-slot", "invalid-shape")]
    [InlineData("access-denied", "access-denied")]
    public async Task GetSecretAsync_NegativeMatrix_FailsClosedWithSafeCategory(string scenario, string expectedCategory)
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        SecretMapDescriptor descriptor = CreateOidcDescriptor("eventstore/oidc-workload-client", TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15));

        string dummyRuntimeSecret = $"neg-{Guid.NewGuid():N}";
        switch (scenario)
        {
            case "missing-key":
                _ = daprClient.GetSecretAsync("openbao", descriptor.LogicalName, null, Arg.Any<CancellationToken>())
                    .Returns(new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["generation"] = "gen-1",
                        ["clientId"] = "eventstore-prod",
                    });
                break;
            case "extra-key":
                _ = daprClient.GetSecretAsync("openbao", descriptor.LogicalName, null, Arg.Any<CancellationToken>())
                    .Returns(new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["generation"] = "gen-1",
                        ["clientId"] = "eventstore-prod",
                        ["clientSecret"] = dummyRuntimeSecret,
                        ["unexpected"] = "rogue",
                    });
                break;
            case "missing-generation":
                _ = daprClient.GetSecretAsync("openbao", descriptor.LogicalName, null, Arg.Any<CancellationToken>())
                    .Returns(new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["clientId"] = "eventstore-prod",
                        ["clientSecret"] = dummyRuntimeSecret,
                    });
                break;
            case "wrong-generation":
                descriptor = descriptor with { ExpectedGeneration = "gen-expected" };
                _ = daprClient.GetSecretAsync("openbao", descriptor.LogicalName, null, Arg.Any<CancellationToken>())
                    .Returns(new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["generation"] = "gen-actual",
                        ["clientId"] = "eventstore-prod",
                        ["clientSecret"] = dummyRuntimeSecret,
                    });
                break;
            case "invalid-store":
                descriptor = descriptor with { StoreName = "kubernetes" };
                break;
            case "cache-gte-overlap":
                descriptor = descriptor with { CacheMaxAge = TimeSpan.FromMinutes(15), RotationOverlap = TimeSpan.FromMinutes(15) };
                break;
            case "bad-base64":
                descriptor = new SecretMapDescriptor(
                    "openbao",
                    "eventstore/idempotency-digest-keys",
                    [
                        new("generation", SecretValueShape.GenerationMarker, true, false),
                        new("v1", SecretValueShape.Base64Key32Bytes, true, true),
                    ],
                    TimeSpan.FromMinutes(5),
                    TimeSpan.FromMinutes(15));
                _ = daprClient.GetSecretAsync("openbao", descriptor.LogicalName, null, Arg.Any<CancellationToken>())
                    .Returns(new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["generation"] = "gen-1",
                        ["v1"] = "not-valid-base64!!!",
                    });
                break;
            case "short-base64":
                descriptor = new SecretMapDescriptor(
                    "openbao",
                    "eventstore/idempotency-digest-keys",
                    [
                        new("generation", SecretValueShape.GenerationMarker, true, false),
                        new("v1", SecretValueShape.Base64Key32Bytes, true, true),
                    ],
                    TimeSpan.FromMinutes(5),
                    TimeSpan.FromMinutes(15));
                _ = daprClient.GetSecretAsync("openbao", descriptor.LogicalName, null, Arg.Any<CancellationToken>())
                    .Returns(new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["generation"] = "gen-1",
                        ["v1"] = Convert.ToBase64String(new byte[16]),
                    });
                break;
            case "private-key-in-public-slot":
                descriptor = new SecretMapDescriptor(
                    "openbao",
                    "shared/actor-context-verification-keys",
                    [
                        new("generation", SecretValueShape.GenerationMarker, true, false),
                        new("publicKeyPem", SecretValueShape.PemPublicKey, true, false),
                    ],
                    TimeSpan.FromMinutes(5),
                    TimeSpan.FromMinutes(15));
                string syntheticPem = "-----BEGIN " + "PRIVATE KEY-----\nabc\n-----END " + "PRIVATE KEY-----";
                _ = daprClient.GetSecretAsync("openbao", descriptor.LogicalName, null, Arg.Any<CancellationToken>())
                    .Returns(new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["generation"] = "gen-1",
                        ["publicKeyPem"] = syntheticPem,
                    });
                break;
            case "access-denied":
                _ = daprClient.GetSecretAsync("openbao", descriptor.LogicalName, null, Arg.Any<CancellationToken>())
                    .Returns<Task<Dictionary<string, string>>>(_ => throw new InvalidOperationException("PermissionDenied: access denied by secret scope"));
                break;
        }

        using var provider = new DaprOpenBaoSecretProvider(daprClient);
        SecretRetrievalException ex = await Should.ThrowAsync<SecretRetrievalException>(
            async () => await provider.GetSecretAsync(descriptor));
        ex.FailureCategory.ShouldBe(expectedCategory);
    }

    [Fact]
    public async Task GetSecretAsync_CancellationTokenCanceled_PropagatesOperationCanceledException()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        _ = daprClient.GetSecretAsync("openbao", "eventstore/oidc-workload-client", null, Arg.Any<CancellationToken>())
            .Returns<Task<Dictionary<string, string>>>(call => Task.FromCanceled<Dictionary<string, string>>(call.Arg<CancellationToken>()));

        using var provider = new DaprOpenBaoSecretProvider(daprClient);
        SecretMapDescriptor descriptor = CreateOidcDescriptor("eventstore/oidc-workload-client", TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15));

        _ = await Should.ThrowAsync<OperationCanceledException>(
            async () => await provider.GetSecretAsync(descriptor, cts.Token));
    }

    [Fact]
    public async Task SecretStoreHealthCheck_ReflectsReadyAndUnhealthyWithoutDisclosingValues()
    {
        const string secretSentinel = "health-check-sentinel-value-do-not-leak";
        var clock = new ControllableTimeProvider(new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero));
        DaprClient daprClient = Substitute.For<DaprClient>();
        bool failStore = false;
        _ = daprClient.GetSecretAsync("openbao", "eventstore/oidc-workload-client", null, Arg.Any<CancellationToken>())
            .Returns(_ => failStore
                ? Task.FromException<Dictionary<string, string>>(new InvalidOperationException("error " + secretSentinel))
                : Task.FromResult(new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["generation"] = "gen-7",
                    ["clientId"] = "eventstore-prod",
                    ["clientSecret"] = secretSentinel,
                }));

        SecretMapDescriptor descriptor = CreateOidcDescriptor("eventstore/oidc-workload-client", TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15));
        var providerOptions = new DaprOpenBaoSecretProviderOptions();
        providerOptions.RequiredSecrets.Add(descriptor);

        using var provider = new DaprOpenBaoSecretProvider(daprClient, Options.Create(providerOptions), clock);
        var check = new DaprSecretStoreHealthCheck(provider, Options.Create(providerOptions));

        HealthCheckResult healthy = await check.CheckHealthAsync(new HealthCheckContext());
        healthy.Status.ShouldBe(HealthStatus.Healthy);
        healthy.Data["secret:eventstore/oidc-workload-client:ready"].ShouldBe(true);
        healthy.Data["secret:eventstore/oidc-workload-client:generation"].ShouldBe("gen-7");
        string.Join(" ", healthy.Data.Values).ShouldNotContain(secretSentinel);

        // Expire cache and simulate store outage -> readiness fails closed without disclosing value.
        failStore = true;
        clock.Advance(TimeSpan.FromMinutes(6));
        HealthCheckResult unhealthy = await check.CheckHealthAsync(new HealthCheckContext());
        unhealthy.Status.ShouldBe(HealthStatus.Unhealthy);
        unhealthy.Data["secret:eventstore/oidc-workload-client:ready"].ShouldBe(false);
        unhealthy.Data["secret:eventstore/oidc-workload-client:failureCategory"].ShouldBe("store-unavailable");
        (unhealthy.Description ?? string.Empty).ShouldNotContain(secretSentinel);
        string.Join(" ", unhealthy.Data.Values).ShouldNotContain(secretSentinel);
    }

    [Fact]
    public async Task JwtWorkloadAssertionIssuer_UsesOpenBaoSecretProviderAndFailsClosedWithoutFallback()
    {
        string runtimeOidcSecret = $"oidc-{Guid.NewGuid():N}";
        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = daprClient.GetSecretAsync("openbao", "eventstore/oidc-workload-client", null, Arg.Any<CancellationToken>())
            .Returns(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["generation"] = "gen-1",
                ["clientId"] = "eventstore-oidc-client",
                ["clientSecret"] = runtimeOidcSecret,
            });

        using var secretProvider = new DaprOpenBaoSecretProvider(daprClient);
        string? capturedForm = null;
        string issuedToken = CreateUnsignedTestJwt("https://idp.example.test", "sample", "command:process");

        using var handler = new StubHttpMessageHandler(async request =>
        {
            capturedForm = await request.Content!.ReadAsStringAsync().ConfigureAwait(false);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    $$"""{"access_token":"{{issuedToken}}","expires_in":120}""",
                    Encoding.UTF8,
                    "application/json"),
            };
        });
        IHttpClientFactory httpClientFactory = Substitute.For<IHttpClientFactory>();
        _ = httpClientFactory.CreateClient(JwtWorkloadAssertionIssuer.HttpClientName)
            .Returns(_ => new HttpClient(handler, disposeHandler: false));

        IHostEnvironment env = Substitute.For<IHostEnvironment>();
        _ = env.EnvironmentName.Returns(Environments.Production);

        IOptionsMonitor<JwtBearerAuthenticationOptions> contractOptions = Substitute.For<IOptionsMonitor<JwtBearerAuthenticationOptions>>();
        _ = contractOptions.Get(EventStoreWorkloadAuthenticationDefaults.JwtContractOptionsName).Returns(new JwtBearerAuthenticationOptions
        {
            Authority = "https://idp.example.test",
            Issuer = "https://idp.example.test",
            Audience = "eventstore",
            AllowedAlgorithms = ["RS256"],
            RequireHttpsMetadata = true,
        });

        IOptionsMonitor<WorkloadAssertionIssuerOptions> issuerOptions = Substitute.For<IOptionsMonitor<WorkloadAssertionIssuerOptions>>();
        _ = issuerOptions.CurrentValue.Returns(new WorkloadAssertionIssuerOptions
        {
            Workload = "eventstore",
            TokenEndpoint = "https://idp.example.test/oauth/token",
            ClientSecretStoreName = "openbao",
            ClientSecretName = "eventstore/oidc-workload-client",
            ClientSecretGeneration = "gen-1",
        });

        using var issuer = new JwtWorkloadAssertionIssuer(
            contractOptions,
            issuerOptions,
            env,
            httpClientFactory,
            new WorkloadSecurityClock(TimeProvider.System),
            NullLogger<JwtWorkloadAssertionIssuer>.Instance,
            secretProvider);

        string? token = await issuer.IssueAsync(new WorkloadAssertionRequest("sample", "command:process"));
        token.ShouldBe(issuedToken);
        capturedForm.ShouldNotBeNull();
        capturedForm.ShouldContain("client_id=eventstore-oidc-client");
        capturedForm.ShouldContain($"client_secret={runtimeOidcSecret}");

        // Fail closed when secret provider is absent (even if inline ClientSecret was somehow set).
        using var issuerWithoutProvider = new JwtWorkloadAssertionIssuer(
            contractOptions,
            issuerOptions,
            env,
            httpClientFactory,
            new WorkloadSecurityClock(TimeProvider.System),
            NullLogger<JwtWorkloadAssertionIssuer>.Instance,
            secretProvider: null);

        string? failedToken = await issuerWithoutProvider.IssueAsync(new WorkloadAssertionRequest("sample", "command:process"));
        failedToken.ShouldBeNull();
    }

    [Fact]
    public void ApplicationSource_ImportsZeroVaultOrOpenBaoSdksAndNeverUsesBulkGetSecretOrVersionId()
    {
        string srcDir = Path.Combine(RepoRoot, "src");
        foreach (string csproj in Directory.EnumerateFiles(srcDir, "*.csproj", SearchOption.AllDirectories))
        {
            string xml = File.ReadAllText(csproj);
            xml.ShouldNotContain("VaultSharp", customMessage: $"{csproj} must not import Vault/OpenBao SDKs.");
            xml.ShouldNotContain("OpenBao", customMessage: $"{csproj} must not import OpenBao SDK packages.");
        }

        foreach (string csFile in Directory.EnumerateFiles(srcDir, "*.cs", SearchOption.AllDirectories))
        {
            string normalized = csFile.Replace('\\', '/');
            if (normalized.Contains("/obj/", StringComparison.Ordinal)
                || normalized.Contains("/bin/", StringComparison.Ordinal)
                || normalized.Contains("/Hexalith.EventStore.Testing/", StringComparison.Ordinal))
            {
                continue;
            }

            string code = File.ReadAllText(csFile);
            code.ShouldNotContain("GetBulkSecretAsync", customMessage: $"{csFile} must never use DAPR BulkGetSecret.");
            code.ShouldNotContain("VaultSharp", customMessage: $"{csFile} must never import VaultSharp.");
            if (code.Contains("GetSecretAsync", StringComparison.Ordinal))
            {
                code.ShouldNotContain("\"version_id\"", customMessage: $"{csFile} must never pin serving-path metadata.version_id.");
            }
        }
    }

    [Fact]
    public async Task GetSecretAsync_ConcurrentReadsAndInvalidations_NeverReturnEmptyOrZeroedBytes()
    {
        string expectedSecret = $"race-check-{Guid.NewGuid():N}";
        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = daprClient.GetSecretAsync("openbao", "eventstore/oidc-workload-client", null, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["generation"] = "gen-1",
                ["clientId"] = "eventstore-prod",
                ["clientSecret"] = expectedSecret,
            }));

        using var provider = new DaprOpenBaoSecretProvider(daprClient);
        SecretMapDescriptor descriptor = CreateOidcDescriptor("eventstore/oidc-workload-client", TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15));

        Task[] readers = Enumerable.Range(0, 6).Select(_ => Task.Run(async () =>
        {
            for (int i = 0; i < 40; i++)
            {
                using SecretRetrievalResult result = await provider.GetSecretAsync(descriptor).ConfigureAwait(false);
                result.TryGetSensitiveUtf8("clientSecret", out string secret).ShouldBeTrue();
                secret.ShouldBe(expectedSecret);
            }
        })).ToArray();

        Task invalidator = Task.Run(() =>
        {
            for (int i = 0; i < 80; i++)
            {
                provider.Invalidate("eventstore/oidc-workload-client");
            }
        });

        await Task.WhenAll([.. readers, invalidator]);
    }

    [Fact]
    public async Task GetSecretAsync_DescriptorChangesOrShorterMaxAge_DoesNotServeStaleIncompatibleEntry()
    {
        var clock = new ControllableTimeProvider(new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero));
        string runtimeSecret = $"desc-{Guid.NewGuid():N}";
        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = daprClient.GetSecretAsync("openbao", "eventstore/oidc-workload-client", null, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["generation"] = "gen-1",
                ["clientId"] = "eventstore-prod",
                ["clientSecret"] = runtimeSecret,
                ["extraKey"] = "present",
            }));

        using var provider = new DaprOpenBaoSecretProvider(daprClient, timeProvider: clock);
        SecretMapDescriptor looseDescriptor = CreateOidcDescriptor("eventstore/oidc-workload-client", TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(30))
            with { AllowExactDeclaredKeysOnly = false };
        SecretMapDescriptor strictDescriptor = CreateOidcDescriptor("eventstore/oidc-workload-client", TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(30))
            with { AllowExactDeclaredKeysOnly = true };

        using (SecretRetrievalResult loose = await provider.GetSecretAsync(looseDescriptor))
        {
            loose.Generation.ShouldBe("gen-1");
        }

        // Switching to strict exact-keys descriptor must not reuse the loose cached entry.
        SecretRetrievalException ex = await Should.ThrowAsync<SecretRetrievalException>(
            async () => await provider.GetSecretAsync(strictDescriptor));
        ex.FailureCategory.ShouldBe("unexpected-key");

        // Configured non-openbao store name on provider options fails closed.
        using var badStoreProvider = new DaprOpenBaoSecretProvider(
            daprClient,
            Options.Create(new DaprOpenBaoSecretProviderOptions { StoreName = "kubernetes" }),
            clock);
        SecretRetrievalException badStoreEx = await Should.ThrowAsync<SecretRetrievalException>(
            async () => await badStoreProvider.GetSecretAsync(looseDescriptor));
        badStoreEx.FailureCategory.ShouldBe("invalid-store-name");
    }

    [Fact]
    public void ValidateWorkloadAssertionIssuerOptions_PartialDaprSecretCoordinates_FailsValidation()
    {
        IHostEnvironment env = Substitute.For<IHostEnvironment>();
        _ = env.EnvironmentName.Returns(Environments.Production);
        IOptionsMonitor<JwtBearerAuthenticationOptions> contractOptions = Substitute.For<IOptionsMonitor<JwtBearerAuthenticationOptions>>();
        _ = contractOptions.Get(EventStoreWorkloadAuthenticationDefaults.JwtContractOptionsName).Returns(new JwtBearerAuthenticationOptions
        {
            Authority = "https://idp.example.test",
            Issuer = "https://idp.example.test",
            Audience = "eventstore",
            AllowedAlgorithms = ["RS256"],
            RequireHttpsMetadata = true,
        });

        var validator = new ValidateWorkloadAssertionIssuerOptions(contractOptions, env);
        var partialStoreOnly = new WorkloadAssertionIssuerOptions
        {
            Workload = "sample",
            ClientId = "sample-client",
            ClientSecret = $"inline-{Guid.NewGuid():N}",
            ClientSecretStoreName = "kubernetes",
        };

        ValidateOptionsResult result = validator.Validate(null, partialStoreOnly);
        result.Failed.ShouldBeTrue();
        result.FailureMessage.ShouldNotBeNull();
        result.FailureMessage.ShouldContain("ClientSecretStoreName");
        result.FailureMessage.ShouldContain("inline");
    }

    private static SecretMapDescriptor CreateOidcDescriptor(string logicalName, TimeSpan maxAge, TimeSpan overlap)
        => new(
            "openbao",
            logicalName,
            [
                new(SecretMapDescriptor.GenerationKeyName, SecretValueShape.GenerationMarker, Required: true, Sensitive: false),
                new("clientId", SecretValueShape.NonSecretText, Required: true, Sensitive: false),
                new("clientSecret", SecretValueShape.OpaqueSecret, Required: true, Sensitive: true),
            ],
            maxAge,
            overlap);

    private static string CreateUnsignedTestJwt(string issuer, string audience, string operation)
    {
        byte[] key = Encoding.UTF8.GetBytes("test-only-signing-key-at-least-32-bytes-long!");
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            NotBefore = DateTime.UtcNow.AddMinutes(-1),
            Expires = DateTime.UtcNow.AddMinutes(5),
            Claims = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                [EventStoreWorkloadAuthenticationDefaults.CallerClaimType] = "eventstore",
                [EventStoreWorkloadAuthenticationDefaults.OperationClaimType] = operation,
            },
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256),
        };
        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    private sealed class ControllableTimeProvider(DateTimeOffset startUtc) : TimeProvider
    {
        private DateTimeOffset _now = startUtc;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => responder(request);
    }
}
