using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Client.Handlers;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.Testing.Fakes;
using Hexalith.EventStore.Client.Registration;
using Hexalith.EventStore.Client.Subscriptions;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.DomainService.Tests.Fixtures;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests;

/// <summary>
/// Story 5.5 (FR28, NFR1): the canonical domain-service host, through its real HTTP pipeline, admits operational
/// routes only with the Dapr app-channel token plus a short-lived EventStore workload assertion for exactly this
/// audience and operation; forged headers and wire administrator flags grant nothing and cause zero domain work.
/// </summary>
public sealed partial class DomainServiceTrustBoundaryTests
{
    private const string AppId = "sample";
    private const string Caller = "eventstore";
    private const string ChannelToken = "story-5-5-domain-channel-token";
    private const string Issuer = "hexalith-dev";
    private const string AuthorityIssuer = "https://identity.example.test/realms/hexalith";
    private static readonly string SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

    /// <summary>A valid assertion for the route's operation reaches the domain processor exactly once.</summary>
    [Fact]
    public async Task ValidWorkloadAssertion_ProcessesTheCommand()
    {
        var processor = new CapturingWidgetProcessor();
        await using WebApplication app = await StartAsync(processor: processor);
        using HttpRequestMessage request = ProcessRequest(Assertion([EventStoreWorkloadOperations.DomainServiceProcess]));

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        processor.Commands.ShouldHaveSingleItem().CommandType.ShouldBe(nameof(CreateWidget));
    }

    /// <summary>Direct denied origin invocations audit before 403, or return bounded retryable 503 when audit is unavailable.</summary>
    [Theory]
    [InlineData("binding")]
    [InlineData("origin")]
    [InlineData("audit")]
    public async Task DirectOriginDenialRequiresDurableAuditBeforeAcknowledgment(string failure)
    {
        var processor = new CapturingWidgetProcessor();
        var store = new InMemoryReadModelStore();
        IReadModelStore failing = Substitute.For<IReadModelStore>();
        failing.GetAsync<TrustedEffectOriginDenialRecord>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<ReadModelEntry<TrustedEffectOriginDenialRecord>>(new InvalidOperationException("unlogged secret")));
        await using WebApplication app = await StartAsync(processor: processor,
            settings: failure == "origin" ? new() { ["EventStore:TrustedEffectOrigin:EventStoreWorkloadId"] = "other-eventstore" } : null,
            configureServices: services => services.AddSingleton<IReadModelStore>(failure == "audit" ? failing : store));
        app.Services.GetRequiredService<IReadModelStore>().ShouldBeSameAs(failure == "audit" ? failing : store);
        IReadModelBatchStore batchStore = app.Services.GetRequiredService<IReadModelBatchStore>();
        batchStore.ShouldBeOfType<InMemoryReadModelStore>();
        if (failure != "audit") batchStore.ShouldBeSameAs(store);
        using HttpRequestMessage request = ProcessRequest(Assertion([EventStoreWorkloadOperations.DomainServiceProcess]));
        DomainServiceRequest original = (await request.Content!.ReadFromJsonAsync<DomainServiceRequest>(TestContext.Current.CancellationToken))!;
        var identity = new EffectIdentity("tenant-a", "widget", "source", 3, EffectKindCatalog.CascadeExpire, "widget", "widget-1", 0);
        string messageId = EffectIdentityCodec.ComputeMessageId(identity);
        CommandEnvelope command = original.Command with { MessageId = messageId, CausationId = "source-message", UserId = "reactor" };
        var origin = new TrustedEffectOrigin(identity, "reactor", "cascade-expire", "source-message", command.CommandType,
            failure == "binding" || failure == "audit" ? "wrong-digest" : EffectIdentityCodec.RenderDigest(SHA256.HashData(command.Payload)));
        request.Content = JsonContent.Create(original with { Command = command, TrustedEffectOrigin = origin });
        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(failure == "audit" ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBeEmpty();
        processor.Commands.ShouldBeEmpty();
        if (failure == "audit")
        {
            response.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromSeconds(1));
            store.Snapshot<TrustedEffectOriginDenialRecord>("statestore", DomainServiceTrustedEffectOrigin.DenialKey).ShouldBeNull();
        }
        else
        {
            var record = store.Snapshot<TrustedEffectOriginDenialRecord>("statestore", DomainServiceTrustedEffectOrigin.DenialKey).ShouldNotBeNull();
            record.ReasonCode.ShouldBe("origin-binding-denied");
            record.Count.ShouldBe(1);
        }
    }

    /// <summary>
    /// A domain-service host that replaces <see cref="TimeProvider"/> with a clock frozen far in the past still admits
    /// a current assertion through the real pipeline: workload-assertion security keeps its own wall clock.
    /// </summary>
    [Fact]
    public async Task HostTimeProviderFrozenInThePast_StillAdmitsACurrentAssertion()
    {
        var processor = new CapturingWidgetProcessor();
        await using WebApplication app = await StartAsync(
            processor: processor,
            configureServices: services => services.AddSingleton<TimeProvider>(new FrozenTimeProvider(new DateTimeOffset(2001, 1, 1, 0, 0, 0, TimeSpan.Zero))));
        using HttpRequestMessage request = ProcessRequest(Assertion([EventStoreWorkloadOperations.DomainServiceProcess]));

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        _ = processor.Commands.ShouldHaveSingleItem();
    }

    /// <summary>
    /// Every absent, forged, wrong, stale, duplicate, conflicting, or channel-less credential is denied before the
    /// domain processor runs, with bounded reason and correlation telemetry and no token in any log.
    /// </summary>
    /// <param name="scenario">The denial scenario.</param>
    /// <param name="expectedStatus">The expected bounded status.</param>
    /// <param name="expectedReason">The expected bounded reason.</param>
    [Theory]
    [InlineData("no-credentials", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.ChannelTokenMissing)]
    [InlineData("forged-caller-header", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.AssertionMissing)]
    [InlineData("missing-channel-token", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.ChannelTokenMissing)]
    [InlineData("wrong-channel-token", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.ChannelTokenInvalid)]
    [InlineData("duplicate-channel-token", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.ChannelTokenDuplicate)]
    [InlineData("wrong-operation", HttpStatusCode.Forbidden, WorkloadAuthenticationReasons.OperationNotGranted)]
    [InlineData("wrong-audience", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.AudienceInvalid)]
    [InlineData("audience-with-trailing-slash", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.AudienceInvalid)]
    [InlineData("wrong-caller", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.CallerNotAllowed)]
    [InlineData("conflicting-caller", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.CallerConflict)]
    [InlineData("expired", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.AssertionExpired)]
    [InlineData("future-issued", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.AssertionNotYetValid)]
    [InlineData("ambiguous-caller", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.AssertionMalformed)]
    [InlineData("ambiguous-binding", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.BindingAmbiguous)]
    [InlineData("missing-operation", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.OperationMissing)]
    [InlineData("wrong-algorithm", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.SignatureInvalid)]
    [InlineData("long-lived", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.AssertionStale)]
    [InlineData("wrong-key", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.SignatureInvalid)]
    [InlineData("duplicate-assertion", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.AssertionDuplicate)]
    [InlineData("human-bearer", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.CredentialConflict)]
    public async Task InvalidCredential_IsDeniedBeforeDomainWork(string scenario, HttpStatusCode expectedStatus, string expectedReason)
    {
        var processor = new CapturingWidgetProcessor();
        var logs = new CapturingLoggerProvider();
        await using WebApplication app = await StartAsync(processor: processor, logs: logs);
        string valid = Assertion([EventStoreWorkloadOperations.DomainServiceProcess]);
        string? assertion = scenario switch
        {
            "no-credentials" or "forged-caller-header" => null,
            "wrong-operation" => Assertion([EventStoreWorkloadOperations.DomainServiceQuery]),
            "wrong-audience" => Assertion([EventStoreWorkloadOperations.DomainServiceProcess], audience: "tenants"),
            "audience-with-trailing-slash" => Assertion([EventStoreWorkloadOperations.DomainServiceProcess], audience: AppId + "/"),
            "wrong-caller" => Assertion([EventStoreWorkloadOperations.DomainServiceProcess], caller: "sample-api"),
            "expired" => Assertion([EventStoreWorkloadOperations.DomainServiceProcess], issuedAt: DateTime.UtcNow.AddMinutes(-10)),
            "future-issued" => Assertion([EventStoreWorkloadOperations.DomainServiceProcess], issuedAt: DateTime.UtcNow.AddHours(1), notBefore: DateTime.UtcNow.AddMinutes(-1)),
            "ambiguous-caller" => Assertion([EventStoreWorkloadOperations.DomainServiceProcess], extraClaims: new Dictionary<string, object>
            {
                [EventStoreWorkloadAuthenticationDefaults.CallerClaimType] = new[] { Caller, "another-caller" },
            }),
            "ambiguous-binding" => Assertion([EventStoreWorkloadOperations.DomainServiceProcess], extraClaims: new Dictionary<string, object>
            {
                [EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] = new[] { "tenant-a", "tenant-b" },
            }),
            "missing-operation" => Assertion([]),
            "wrong-algorithm" => Assertion([EventStoreWorkloadOperations.DomainServiceProcess], algorithm: SecurityAlgorithms.HmacSha384),
            "long-lived" => Assertion([EventStoreWorkloadOperations.DomainServiceProcess], lifetime: TimeSpan.FromHours(1)),
            "wrong-key" => Assertion([EventStoreWorkloadOperations.DomainServiceProcess], signingKey: Convert.ToBase64String(new byte[32])),
            _ => valid,
        };
        using HttpRequestMessage request = ProcessRequest(
            assertion,
            channelTokens: scenario switch
            {
                "no-credentials" or "missing-channel-token" => [],
                "wrong-channel-token" => ["wrong-channel-token"],
                "duplicate-channel-token" => [ChannelToken, ChannelToken],
                _ => [ChannelToken],
            },
            adminFlag: true);
        switch (scenario)
        {
            case "forged-caller-header":
                request.Headers.Add(EventStoreWorkloadAuthenticationDefaults.DaprCallerHeaderName, Caller);
                break;
            case "conflicting-caller":
                request.Headers.Add(EventStoreWorkloadAuthenticationDefaults.DaprCallerHeaderName, "sample-api");
                break;
            case "duplicate-assertion":
                request.Headers.Add(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName, valid);
                break;
            case "human-bearer":
                request.Headers.Add("Authorization", "Bearer " + valid);
                break;
        }

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(expectedStatus, scenario);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBeEmpty(scenario);
        processor.Commands.ShouldBeEmpty(scenario);
        string denial = logs.Messages
            .Where(static message => message.Contains("InternalAuthenticationDenied", StringComparison.Ordinal))
            .ShouldHaveSingleItem(scenario);
        denial.ShouldContain($"Reason={expectedReason}", Case.Sensitive, scenario);
        denial.ShouldContain("CorrelationId=story-5-5-domain", Case.Sensitive, scenario);
        logs.Messages.ShouldAllBe(message => !message.Contains(valid, StringComparison.Ordinal));
        logs.Messages.ShouldAllBe(message => !message.Contains(ChannelToken, StringComparison.Ordinal));
    }

    /// <summary>
    /// A wire administrator flag is removed at the boundary unless the domain's verifier confirms current authority;
    /// a verifier failure fails closed before any domain work.
    /// </summary>
    /// <param name="verifier">The verifier behavior: none, allow, deny, or throw.</param>
    /// <param name="expectedFlag">Whether the processor must observe the flag.</param>
    /// <param name="invalidCorrelation">Whether to send an out-of-contract wire correlation.</param>
    [Theory]
    [InlineData("none", false, false)]
    [InlineData("allow", true, false)]
    [InlineData("deny", false, false)]
    [InlineData("deny", false, true)]
    public async Task WireAdministratorFlag_IsHonoredOnlyAfterCurrentVerification(string verifier, bool expectedFlag, bool invalidCorrelation)
    {
        var processor = new CapturingWidgetProcessor();
        var verifierCalls = new ConcurrentQueue<DomainServiceAdministratorClaim>();
        var logs = new CapturingLoggerProvider();
        await using WebApplication app = await StartAsync(
            processor: processor,
            logs: logs,
            configureServices: services =>
            {
                if (verifier != "none")
                {
                    _ = services.AddSingleton<IDomainServiceAdministratorVerifier>(new DelegateVerifier(claim =>
                    {
                        verifierCalls.Enqueue(claim);
                        return verifier == "allow";
                    }));
                }
            });
        using HttpRequestMessage request = ProcessRequest(
            Assertion([EventStoreWorkloadOperations.DomainServiceProcess]),
            adminFlag: true,
            adminFlagKey: "Actor:GlobalAdmin",
            correlationId: invalidCorrelation ? new string('x', 129) : "corr-1");

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        CommandEnvelope command = processor.Commands.ShouldHaveSingleItem();
        bool hasFlag = command.Extensions?.TryGetValue(DomainServiceAdministratorAssertions.GlobalAdminExtensionKey, out string? value) == true
            && value == "true";
        hasFlag.ShouldBe(expectedFlag);
        command.Extensions!.Keys.ShouldAllBe(key => key == DomainServiceAdministratorAssertions.GlobalAdminExtensionKey || key == "keep");
        command.Extensions!["keep"].ShouldBe("me");
        var removals = logs.Entries.Where(static entry => entry.EventId.Id == 5521).ToArray();
        if (verifier == "allow") removals.ShouldBeEmpty();
        else
        {
            var removed = removals.ShouldHaveSingleItem();
            removed.Level.ShouldBe(verifier == "none" ? LogLevel.Debug : LogLevel.Warning);
            removed.Message.ShouldContain("SecurityEvent=WireAdminAssertionRemoved");
            removed.Message.ShouldContain(invalidCorrelation ? "CorrelationId=story-5-5-domain" : "CorrelationId=corr-1");
            removed.Message.ShouldNotContain(new string('x', 129));
        }
        if (verifier != "none")
        {
            DomainServiceAdministratorClaim claim = verifierCalls.ShouldHaveSingleItem();
            claim.UserId.ShouldBe("acting-user");
            claim.Domain.ShouldBe("widget");
        }
    }

    /// <summary>
    /// Story 5.5 (P-4): an unavailable administrator verifier fails <c>/process</c> and <c>/query</c> closed before any
    /// domain work with a bounded, retryable 503. The command emits its bounded reason and correlation identifier;
    /// the protected query suppresses internal denial diagnostics. Neither exposes raw exception details.
    /// </summary>
    /// <param name="timeout">Whether the verifier times out without request cancellation.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WireAdministratorFlag_VerifierFailure_FailsClosedWithBoundedUnavailable(bool timeout)
    {
        string internalDetail = "verifier-internal-detail-" + Guid.NewGuid().ToString("N");
        var processor = new CapturingWidgetProcessor();
        var logs = new CapturingLoggerProvider();
        var verifierCalls = new ConcurrentQueue<DomainServiceAdministratorClaim>();
        IDomainQueryHandler handler = Substitute.For<IDomainQueryHandler>();
        _ = handler.Domain.Returns("widget");
        _ = handler.QueryType.Returns("probe-administrator-hint");
        await using WebApplication app = await StartAsync(
            processor: processor,
            logs: logs,
            configureServices: services =>
            {
                _ = services.AddScoped(_ => handler);
                _ = services.AddSingleton<IDomainServiceAdministratorVerifier>(
                    new DelegateVerifier(claim =>
                    {
                        verifierCalls.Enqueue(claim);
                        throw timeout ? new TaskCanceledException(internalDetail) : new InvalidOperationException(internalDetail);
                    }));
            });
        HttpClient client = app.GetTestClient();
        using HttpRequestMessage command = ProcessRequest(Assertion([EventStoreWorkloadOperations.DomainServiceProcess]), adminFlag: true);
        var query = new QueryEnvelope("tenant-a", "widget", "widget-1", "probe-administrator-hint", [], "corr-q", "acting-user", isGlobalAdmin: true);
        using var queryRequest = new HttpRequestMessage(HttpMethod.Post, "/query")
        {
            Content = JsonContent.Create(query, options: JsonSerializerOptions.Web),
        };
        AddInternalHeaders(queryRequest, Assertion([EventStoreWorkloadOperations.DomainServiceQuery]), [ChannelToken]);

        int commandLogStart = logs.Messages.Count;
        using HttpResponseMessage commandResponse = await client.SendAsync(command, TestContext.Current.CancellationToken);
        // Exercise the real registered cleanup pass before inspecting host-wide privacy diagnostics.
        app.Services.GetRequiredService<IReadModelBatchStore>().ShouldBeSameAs(
            app.Services.GetRequiredService<IReadModelStore>().ShouldBeOfType<InMemoryReadModelStore>());
        await app.Services.GetServices<IHostedService>().OfType<DomainSharedProjectionScratchCleanupService>()
            .Single().RunPassAsync(TestContext.Current.CancellationToken);
        string processDenial = logs.Messages.Skip(commandLogStart).Where(static message => message.Contains(
            "Reason=" + WorkloadAuthenticationReasons.AdministratorVerifierUnavailable,
            StringComparison.Ordinal)).ShouldHaveSingleItem();
        processDenial.ShouldContain("Path=/process", Case.Sensitive);
        processDenial.ShouldContain("CorrelationId=story-5-5-domain", Case.Sensitive);
        processDenial.ShouldContain("StatusCode=503", Case.Sensitive);
        string[] logsBeforeQuery = [.. logs.Messages];
        int queryLogStart = logs.Messages.Count;

        using HttpResponseMessage queryResponse = await client.SendAsync(queryRequest, TestContext.Current.CancellationToken);
        // The real query host suppresses detailed read diagnostics before the verifier runs.
        logs.Messages.ShouldBe(logsBeforeQuery);

        foreach (HttpResponseMessage response in new[] { commandResponse, queryResponse })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            body.ShouldBeEmpty();
            body.ShouldNotContain(internalDetail);
            body.ShouldNotContain(nameof(InvalidOperationException));
        }

        processor.Commands.ShouldBeEmpty();
        _ = await handler.DidNotReceiveWithAnyArgs().ExecuteAsync(default!, default);
        verifierCalls.Count.ShouldBe(2);
        verifierCalls.Select(static claim => claim.CorrelationId).ShouldBe(["corr-1", "corr-q"]);
        verifierCalls.ShouldAllBe(static claim => claim.TenantId == "tenant-a"
            && claim.Domain == "widget" && claim.UserId == "acting-user");
        logs.Messages.Skip(queryLogStart).ShouldNotContain(static message => message.Contains(
            "SecurityEvent=InternalAuthenticationDenied", StringComparison.Ordinal));
        logs.Messages.ShouldAllBe(message => !message.Contains(internalDetail, StringComparison.Ordinal));
        logs.Messages.Skip(commandLogStart).ShouldAllBe(static message => !message.Contains(
            nameof(InvalidOperationException), StringComparison.Ordinal));
    }

    /// <summary>
    /// Story 5.5 (P-13): every registered verifier must confirm current authority; a single refusal removes the wire
    /// administrator flag whatever the registration order.
    /// </summary>
    /// <param name="verdicts">The ordered verifier verdicts.</param>
    /// <param name="expectedFlag">Whether the processor must observe the flag.</param>
    [Theory]
    [InlineData("allow,deny", false)]
    [InlineData("deny,allow", false)]
    [InlineData("allow,allow", true)]
    public async Task WireAdministratorFlag_RequiresEveryVerifierToConfirm(string verdicts, bool expectedFlag)
    {
        ArgumentNullException.ThrowIfNull(verdicts);
        var processor = new CapturingWidgetProcessor();
        await using WebApplication app = await StartAsync(
            processor: processor,
            configureServices: services =>
            {
                foreach (string verdict in verdicts.Split(','))
                {
                    _ = services.AddSingleton<IDomainServiceAdministratorVerifier>(new DelegateVerifier(_ => verdict == "allow"));
                }
            });
        using HttpRequestMessage request = ProcessRequest(Assertion([EventStoreWorkloadOperations.DomainServiceProcess]), adminFlag: true);

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        CommandEnvelope command = processor.Commands.ShouldHaveSingleItem();
        (command.Extensions?.TryGetValue(DomainServiceAdministratorAssertions.GlobalAdminExtensionKey, out string? value) == true && value == "true")
            .ShouldBe(expectedFlag, verdicts);
    }

    /// <summary>
    /// Story 5.5 (P-9): an assertion that also carries <c>sub</c>, <c>global_admin</c>, roles, tenant, domain, and
    /// permission claims authenticates as the minimal workload principal only: none of those claims survive.
    /// </summary>
    [Fact]
    public async Task WorkloadPrincipal_IsRebuiltMinimal()
    {
        await using WebApplication app = await StartAsync(beforeSdk: application =>
            application.MapPost("/probe/principal", (HttpContext context) => Results.Json(
                    context.User.Claims.Select(static claim => new[] { claim.Type, claim.Value }).ToArray()))
                .RequireAuthorization(EventStoreDomainServicePolicies.AnyWorkload));
        DateTime issuedAt = DateTime.UtcNow;
        TimeSpan lifetime = TimeSpan.FromMinutes(2);
        using HttpRequestMessage request = JsonPost("/probe/principal", "{}");
        AddInternalHeaders(
            request,
            Assertion(
                [EventStoreWorkloadOperations.DomainServiceQuery],
                issuedAt: issuedAt,
                lifetime: lifetime,
                extraClaims: new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["sub"] = "human-administrator",
                    ["role"] = "Admin",
                    ["roles"] = new[] { "global-admin", "tenant-admin" },
                    [System.Security.Claims.ClaimTypes.Role] = "Admin",
                    ["eventstore:domain"] = "widget",
                    ["eventstore:permission"] = "command:submit",
                    ["is_global_admin"] = "true",
                    ["name"] = "Mallory",
                }),
            [ChannelToken]);

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        string[][] claims = (await response.Content.ReadFromJsonAsync<string[][]>(TestContext.Current.CancellationToken))!;
        claims.Select(static claim => claim[0]).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ShouldBe(
            new[]
            {
                System.Security.Claims.ClaimTypes.NameIdentifier,
                EventStoreWorkloadAuthenticationDefaults.OperationClaimType,
                EventStoreWorkloadAuthenticationDefaults.VerifiedExpirationClaimType,
                EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType,
            }.Order(StringComparer.Ordinal));
        claims.Single(static claim => claim[0] == System.Security.Claims.ClaimTypes.NameIdentifier)[1].ShouldBe("workload:" + Caller);
        claims.Single(static claim => claim[0] == EventStoreWorkloadAuthenticationDefaults.OperationClaimType)[1]
            .ShouldBe(EventStoreWorkloadOperations.DomainServiceQuery);
        claims.Single(static claim => claim[0] == EventStoreWorkloadAuthenticationDefaults.VerifiedExpirationClaimType)[1]
            .ShouldBe(new DateTimeOffset(issuedAt.Add(lifetime)).ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture));
        claims.ShouldAllBe(static claim => claim[1] != "human-administrator" && claim[1] != "true" && claim[1] != "tenant-a");
    }

    /// <summary>The query administrator hint reaches the handler only after verification.</summary>
    /// <param name="verifier">The administrator verifier behavior.</param>
    [Theory]
    [InlineData("none")]
    [InlineData("allow")]
    [InlineData("deny")]
    public async Task QueryAdministratorHint_IsClearedUnlessVerified(string verifier)
    {
        var observed = new ConcurrentQueue<QueryEnvelope>();
        var logs = new CapturingLoggerProvider();
        IDomainQueryHandler handler = Substitute.For<IDomainQueryHandler>();
        _ = handler.Domain.Returns("widget");
        _ = handler.QueryType.Returns("probe-administrator-hint");
        _ = handler.ExecuteAsync(Arg.Any<QueryEnvelope>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            observed.Enqueue(call.Arg<QueryEnvelope>());
            return QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { ok = true }));
        });
        await using WebApplication app = await StartAsync(logs: logs, configureServices: services =>
        {
            _ = services.AddScoped(_ => handler);
            if (verifier != "none")
            {
                _ = services.AddSingleton<IDomainServiceAdministratorVerifier>(new DelegateVerifier(_ => verifier == "allow"));
            }
        });
        var query = new QueryEnvelope("tenant-a", "widget", "widget-1", "probe-administrator-hint", [], "corr-q", "acting-user", isGlobalAdmin: true);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/query")
        {
            Content = JsonContent.Create(query, options: JsonSerializerOptions.Web),
        };
        AddInternalHeaders(request, Assertion([EventStoreWorkloadOperations.DomainServiceQuery]), [ChannelToken]);

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        observed.ShouldHaveSingleItem().IsGlobalAdmin.ShouldBe(verifier == "allow");
        // The protected query pipeline suppresses detailed diagnostics, including administrator assertion logs.
        logs.Entries.ShouldNotContain(static entry => entry.EventId.Id == 5521);
        using IServiceScope scope = app.Services.CreateScope();
        QueryEnvelope rebuilt = await DomainServiceAdministratorAssertions.RebuildAsync(scope.ServiceProvider, query, TestContext.Current.CancellationToken);
        rebuilt.IsGlobalAdmin.ShouldBe(verifier == "allow");
        var removals = logs.Entries.Where(static entry => entry.EventId.Id == 5521).ToArray();
        if (verifier == "allow") removals.ShouldBeEmpty();
        else
        {
            var removed = removals.ShouldHaveSingleItem();
            removed.Level.ShouldBe(verifier == "none" ? LogLevel.Debug : LogLevel.Warning);
            removed.Message.ShouldContain("SecurityEvent=WireAdminAssertionRemoved");
            removed.Message.ShouldContain("CorrelationId=corr-q");
        }
    }

    /// <summary>Every canonical operational route enforces its own operation through the real pipeline.</summary>
    /// <param name="route">The route.</param>
    [Theory]
    [InlineData("/process")]
    [InlineData("/replay-state")]
    [InlineData("/query")]
    [InlineData("/project")]
    [InlineData("/project/v2")]
    [InlineData("/project/v2/reconcile")]
    [InlineData("/project/rebuild/v1")]
    [InlineData("/project/rebuild/part/v1")]
    [InlineData("/project/rebuild/stage/v1")]
    [InlineData("/project/rebuild/commit/v1")]
    [InlineData("/project/rebuild/abort/v1")]
    [InlineData("/project/rebuild/verify/v1")]
    [InlineData("/project/rebuild/reclaim-guarded/v1")]
    [InlineData("/project/rebuild/reclaim-recovery/v1")]
    [InlineData("/project/source-guard/owner-proof/v1")]
    [InlineData("/project/source-guard/applied-receipt/v1")]
    [InlineData("/project/source-guard/reconcile-applied-receipt/v1")]
    [InlineData("/project/rebuild/shared/v1")]
    [InlineData("/admin/operational-index-metadata")]
    public async Task EveryOperationalRoute_RequiresItsOwnOperation(string route)
    {
        await using WebApplication app = await StartAsync();
        EventStoreDomainServiceRoutes.TryGet(route, out EventStoreDomainServiceRoute? catalogRoute).ShouldBeTrue();
        string otherOperation = catalogRoute!.Operation == EventStoreWorkloadOperations.DomainServiceMetadata
            ? EventStoreWorkloadOperations.DomainServiceProcess
            : EventStoreWorkloadOperations.DomainServiceMetadata;
        HttpClient client = app.GetTestClient();

        using HttpRequestMessage anonymous = JsonPost(route, "{}");
        using HttpResponseMessage anonymousResponse = await client.SendAsync(anonymous, TestContext.Current.CancellationToken);
        using HttpRequestMessage forbidden = JsonPost(route, "{}");
        AddInternalHeaders(forbidden, Assertion([otherOperation]), [ChannelToken]);
        using HttpResponseMessage forbiddenResponse = await client.SendAsync(forbidden, TestContext.Current.CancellationToken);
        using HttpRequestMessage allowed = JsonPost(route, "{}");
        AddInternalHeaders(allowed, Assertion([catalogRoute.Operation]), [ChannelToken]);
        using HttpResponseMessage allowedResponse = await client.SendAsync(allowed, TestContext.Current.CancellationToken);

        anonymousResponse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, route);
        forbiddenResponse.StatusCode.ShouldBe(HttpStatusCode.Forbidden, route);
        allowedResponse.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized, route);
        allowedResponse.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden, route);
    }

    /// <summary>The three probes stay anonymous while protected routes challenge the same anonymous caller.</summary>
    [Fact]
    public async Task Probes_StayAnonymous_WhileTheRootRequiresCredentials()
    {
        await using WebApplication app = await StartAsync();
        HttpClient client = app.GetTestClient();

        foreach (string probe in EventStoreDomainServiceRoutes.AnonymousProbeRoutes)
        {
            using HttpResponseMessage probeResponse = await client.GetAsync(probe, TestContext.Current.CancellationToken);
            probeResponse.StatusCode.ShouldBe(probe == "/alive" ? HttpStatusCode.OK : HttpStatusCode.ServiceUnavailable, probe);
        }

        // The Tier-3 readiness probe invokes /alive through EventStore's sidecar, whose ACL admits POST only.
        using HttpResponseMessage postedProbe = await client.PostAsync("/alive", content: null, TestContext.Current.CancellationToken);
        postedProbe.StatusCode.ShouldBe(HttpStatusCode.OK);

        using HttpResponseMessage root = await client.GetAsync("/", TestContext.Current.CancellationToken);
        root.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    /// <summary>The compatibility root requires both credentials and returns only its constant service label.</summary>
    /// <param name="includeChannelToken">Whether the request carries the valid Dapr channel token.</param>
    /// <param name="includeAssertion">Whether the request carries a valid workload assertion.</param>
    /// <param name="expectedStatus">The expected HTTP status.</param>
    [Theory]
    [InlineData(false, false, HttpStatusCode.Unauthorized)]
    [InlineData(true, false, HttpStatusCode.Unauthorized)]
    [InlineData(false, true, HttpStatusCode.Unauthorized)]
    [InlineData(true, true, HttpStatusCode.OK)]
    public async Task Root_RequiresChannelTokenAndWorkloadAssertion(
        bool includeChannelToken,
        bool includeAssertion,
        HttpStatusCode expectedStatus)
    {
        var processor = new CapturingWidgetProcessor();
        await using WebApplication app = await StartAsync(processor: processor);
        using HttpRequestMessage request = new(HttpMethod.Get, "/");
        AddInternalHeaders(request,
            includeAssertion ? Assertion([EventStoreWorkloadOperations.DomainServiceProcess]) : null,
            includeChannelToken ? [ChannelToken] : []);

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(expectedStatus);
        processor.Commands.ShouldBeEmpty();
        if (expectedStatus == HttpStatusCode.OK)
        {
            (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
                .ShouldBe("Hexalith EventStore domain service");
        }
    }

    /// <summary>The domain-event subscription route requires the app-channel token; a forged delivery is refused.</summary>
    [Fact]
    public async Task SubscriptionRoute_RequiresTheAppChannelToken()
    {
        await using WebApplication app = await StartAsync(configureServices: services =>
            services.AddEventStoreDomainEvents(
                typeof(DomainServiceTrustBoundaryTests).Assembly,
                options => options.SubscriptionRoute = "/widget/events"));
        HttpClient client = app.GetTestClient();

        using HttpRequestMessage forged = JsonPost("/widget/events", "{}");
        forged.Headers.Add(EventStoreWorkloadAuthenticationDefaults.DaprCallerHeaderName, Caller);
        using HttpResponseMessage forgedResponse = await client.SendAsync(forged, TestContext.Current.CancellationToken);
        using HttpRequestMessage discovery = new(HttpMethod.Get, "/dapr/subscribe");
        using HttpResponseMessage discoveryResponse = await client.SendAsync(discovery, TestContext.Current.CancellationToken);
        using HttpRequestMessage delivered = JsonPost("/widget/events", "{}");
        delivered.Headers.Add(DaprAppChannelToken.HeaderName, ChannelToken);
        using HttpResponseMessage deliveredResponse = await client.SendAsync(delivered, TestContext.Current.CancellationToken);

        forgedResponse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        discoveryResponse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        deliveredResponse.StatusCode.ShouldNotBeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);
        using var admittedDiscovery = new HttpRequestMessage(HttpMethod.Get, "/dapr/subscribe");
        admittedDiscovery.Headers.Add(DaprAppChannelToken.HeaderName, ChannelToken);
        using HttpResponseMessage admittedDiscoveryResponse = await client.SendAsync(admittedDiscovery, TestContext.Current.CancellationToken);
        admittedDiscoveryResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    /// <summary>
    /// A structured CloudEvent shaped like an EventStore publication reaches the handler through the real
    /// <c>UseEventStoreDomainService()</c> pipeline, whose unwrapping forwards the CloudEvent headers the callback admits.
    /// </summary>
    [Fact]
    public async Task SubscriptionRoute_StructuredCloudEventThroughTheSdkPipelineRunsTheHandler()
    {
        var handler = new CountingWidgetEventHandler();
        IEventStoreSubscriberPoisonSink sink = Substitute.For<IEventStoreSubscriberPoisonSink>();
        _ = sink.ObserveAsync(Arg.Any<EventStoreSubscriberDelivery>(), Arg.Any<EventStoreSubscriberFailure?>(), Arg.Any<CancellationToken>())
            .Returns(EventStoreSubscriberPoisonOutcome.Retryable);
        await using WebApplication app = await StartAsync(configureServices: services =>
        {
            services.AddSingleton(sink);
            services.AddSingleton<IEventStoreDomainEventHandler<WidgetCreated>>(handler);
            services.AddEventStoreDomainEvents(typeof(DomainServiceTrustBoundaryTests).Assembly, options =>
            {
                options.SubscriptionRoute = "/widget/events";
                options.TopicName = "widget.events";
            });
        });
        string messageId = UniqueIdHelper.GenerateSortableUniqueStringId();
        var envelope = new EventStoreDomainEventEnvelope(messageId, "widget-1", "tenant-a", typeof(WidgetCreated).FullName!, 1,
            DateTimeOffset.UtcNow, "corr-1", "json", "{}"u8.ToArray()) { Domain = "widget" };
        // EventPublisher sets id, source and type; the sidecar adds topic and pubsubname on delivery.
        string cloudEvent = JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["specversion"] = "1.0",
            ["id"] = messageId,
            ["source"] = "hexalith-eventstore/tenant-a/widget",
            ["type"] = envelope.EventTypeName,
            ["topic"] = "widget.events",
            ["pubsubname"] = "pubsub",
            ["datacontenttype"] = "application/json",
            ["data"] = envelope,
        }, JsonSerializerOptions.Web);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/widget/events")
        {
            Content = new StringContent(cloudEvent, Encoding.UTF8, "application/cloudevents+json"),
        };
        request.Headers.Add(DaprAppChannelToken.HeaderName, ChannelToken);

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        handler.Count.ShouldBe(1);
        _ = await sink.Received(1).ObserveAsync(
            Arg.Is<EventStoreSubscriberDelivery>(delivery => delivery.Id == messageId
                && delivery.Source == "hexalith-eventstore/tenant-a/widget"
                && delivery.SubscriptionRoute == "/widget/events" && delivery.TopicName == "widget.events"),
            null,
            Arg.Any<CancellationToken>());
    }

    /// <summary>The <c>EventStore:SubscriberDelivery</c> section binds the delivery policy and the isolated sink.</summary>
    [Fact]
    public async Task SubscriberDeliverySettingsBindFromConfiguration()
    {
        await using WebApplication app = await StartAsync(
            settings: new Dictionary<string, string?>
            {
                ["EventStore:SubscriberDelivery:MaximumDeliveryAttempts"] = "7",
                ["EventStore:SubscriberDelivery:MaximumDeliveryAge"] = "02:00:00",
                ["EventStore:SubscriberDelivery:AcknowledgedSkips"] = "UnknownEventType, NoHandlers",
                ["EventStore:SubscriberDelivery:DevelopmentMarkerCapacity"] = "42",
                ["EventStore:SubscriberDelivery:DevelopmentMarkerRetention"] = "00:30:00",
                ["EventStore:SubscriberDelivery:DevelopmentOperationsAppId"] = "eventstore-operations",
            },
            configureServices: services => services.AddEventStoreDomainEvents(
                typeof(DomainServiceTrustBoundaryTests).Assembly,
                options => options.SubscriptionRoute = "/widget/events"));

        EventStoreDomainEventsOptions options = app.Services.GetRequiredService<IOptions<EventStoreDomainEventsOptions>>().Value;
        options.MaximumDeliveryAttempts.ShouldBe(7);
        options.MaximumDeliveryAge.ShouldBe(TimeSpan.FromHours(2));
        options.AcknowledgedSkips.ShouldBe(Hexalith.EventStore.Contracts.Routing.EventStoreSubscriptionSkipPolicy.UnknownEventType
            | Hexalith.EventStore.Contracts.Routing.EventStoreSubscriptionSkipPolicy.NoHandlers);
        options.DevelopmentMarkerCapacity.ShouldBe(42);
        options.DevelopmentMarkerRetention.ShouldBe(TimeSpan.FromMinutes(30));
        options.SubscriptionRoute.ShouldBe("/widget/events");
        app.Services.GetRequiredService<IEventStoreSubscriberPoisonSink>()
            .ShouldBeOfType<DevelopmentSubscriberPoisonSink>().OperationsAppId.ShouldBe("eventstore-operations");
    }

    /// <summary>
    /// Production authority mode: an RS256 assertion from the authority admits the call, and unreachable issuer
    /// metadata is a bounded, retryable 503 with no domain work.
    /// </summary>
    [Fact]
    public async Task ProductionAuthorityMode_AdmitsAuthorityAssertionAndFailsClosedWhenMetadataIsUnavailable()
    {
        using RSA rsa = RSA.Create(2048);
        var signingKey = new RsaSecurityKey(rsa) { KeyId = "story-5-5" };
        var processor = new CapturingWidgetProcessor();
        var logs = new CapturingLoggerProvider();
        await using WebApplication app = await StartAsync(
            environmentName: Environments.Production,
            settings: new Dictionary<string, string?>
            {
                ["Authentication:JwtBearer:Authority"] = AuthorityIssuer,
                ["Authentication:JwtBearer:Issuer"] = AuthorityIssuer,
                ["Authentication:JwtBearer:SigningKey"] = null,
                ["Authentication:JwtBearer:AllowedAlgorithms:0"] = SecurityAlgorithms.RsaSha256,
                ["Authentication:JwtBearer:RequireHttpsMetadata"] = "true",
            },
            processor: processor,
            logs: logs);
        JwtBearerOptions bearer = app.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(EventStoreWorkloadAuthenticationDefaults.WorkloadScheme);
        var configuration = new OpenIdConnectConfiguration { Issuer = AuthorityIssuer };
        configuration.SigningKeys.Add(signingKey);
        bearer.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
        string authorityAssertion = RsaAssertion(signingKey, [EventStoreWorkloadOperations.DomainServiceProcess]);

        using HttpRequestMessage admitted = ProcessRequest(authorityAssertion);
        using HttpResponseMessage admittedResponse = await app.GetTestClient().SendAsync(admitted, TestContext.Current.CancellationToken);
        admittedResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        _ = processor.Commands.ShouldHaveSingleItem();

        bearer.ConfigurationManager = new UnavailableConfigurationManager();
        using HttpRequestMessage unavailable = ProcessRequest(authorityAssertion);
        using HttpResponseMessage unavailableResponse = await app.GetTestClient().SendAsync(unavailable, TestContext.Current.CancellationToken);
        unavailableResponse.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        processor.Commands.Count.ShouldBe(1);
        logs.Messages.ShouldContain(message => message.Contains($"Reason={WorkloadAuthenticationReasons.VerifierUnavailable}", StringComparison.Ordinal));
    }

    /// <summary>
    /// Story 5.5 (P-15): a Keycloak-shaped authority token is accepted: a multi-value <c>aud</c> that includes this
    /// receiver, operations as a JSON array, and Keycloak's own claims, which never reach the rebuilt principal.
    /// </summary>
    [Fact]
    public async Task ProductionAuthorityMode_AcceptsAKeycloakShapedAssertion()
    {
        using RSA rsa = RSA.Create(2048);
        var signingKey = new RsaSecurityKey(rsa) { KeyId = "story-5-5-keycloak" };
        var processor = new CapturingWidgetProcessor();
        await using WebApplication app = await StartAsync(
            environmentName: Environments.Production,
            settings: new Dictionary<string, string?>
            {
                ["Authentication:JwtBearer:Authority"] = AuthorityIssuer,
                ["Authentication:JwtBearer:Issuer"] = AuthorityIssuer,
                ["Authentication:JwtBearer:SigningKey"] = null,
                ["Authentication:JwtBearer:AllowedAlgorithms:0"] = SecurityAlgorithms.RsaSha256,
                ["Authentication:JwtBearer:RequireHttpsMetadata"] = "true",
            },
            processor: processor);
        JwtBearerOptions bearer = app.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(EventStoreWorkloadAuthenticationDefaults.WorkloadScheme);
        var configuration = new OpenIdConnectConfiguration { Issuer = AuthorityIssuer };
        configuration.SigningKeys.Add(signingKey);
        bearer.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
        DateTime issued = DateTime.UtcNow;
        string keycloakAssertion = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = AuthorityIssuer,
            IssuedAt = issued,
            NotBefore = issued,
            Expires = issued.AddSeconds(300),
            Claims = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["aud"] = new[] { "account", AppId },
                [EventStoreWorkloadAuthenticationDefaults.CallerClaimType] = Caller,
                [EventStoreWorkloadAuthenticationDefaults.OperationClaimType] = new[] { EventStoreWorkloadOperations.DomainServiceProcess },
                ["typ"] = "Bearer",
                ["scope"] = "eventstore-audience.sample eventstore-operation.domain-service.process",
                ["sub"] = Guid.NewGuid().ToString("D"),
                ["preferred_username"] = "service-account-eventstore",
                ["clientHost"] = "127.0.0.1",
            },
            SigningCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.RsaSha256),
        });

        using HttpRequestMessage request = ProcessRequest(keycloakAssertion);
        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        _ = processor.Commands.ShouldHaveSingleItem();
    }

    /// <summary>Outside Development a host without the app-channel token never starts.</summary>
    [Fact]
    public async Task ProductionWithoutChannelToken_FailsStartup()
    {
        InvalidOperationException failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(
            environmentName: Environments.Production,
            settings: new Dictionary<string, string?>
            {
                [DaprAppChannelToken.ConfigurationKey] = null,
                ["Authentication:JwtBearer:Authority"] = AuthorityIssuer,
                ["Authentication:JwtBearer:Issuer"] = AuthorityIssuer,
                ["Authentication:JwtBearer:SigningKey"] = null,
                ["Authentication:JwtBearer:AllowedAlgorithms:0"] = SecurityAlgorithms.RsaSha256,
                ["Authentication:JwtBearer:RequireHttpsMetadata"] = "true",
            }));

        failure.Message.ShouldContain(DaprAppChannelToken.ConfigurationKey);
        failure.Message.ShouldNotContain(ChannelToken);
    }

    /// <summary>
    /// A host override of an SDK route must carry the same policy: a weaker override or an extra anonymous endpoint
    /// fails startup, while an override with the exact policy starts and is enforced.
    /// </summary>
    /// <param name="overrideKind">weak-project, anonymous-extra, or secured-project.</param>
    [Theory]
    [InlineData("weak-project")]
    [InlineData("anonymous-extra")]
    [InlineData("weak-subscribe")]
    [InlineData("public-project")]
    [InlineData("public-sidecar")]
    [InlineData("mismatched-public")]
    [InlineData("broad-public")]
    [InlineData("secured-project")]
    [InlineData("authorization-only-project")]
    public async Task HostOverrides_MustCarryTheSdkPolicy(string overrideKind)
    {
        int hits = 0;
        void MapOverrides(WebApplication app)
        {
            switch (overrideKind)
            {
                case "weak-project":
                    _ = app.MapPost("/project", () => Interlocked.Increment(ref hits));
                    break;
                case "anonymous-extra":
                    _ = app.MapGet("/faults/hit-count", () => hits).AllowAnonymous();
                    break;
                case "weak-subscribe":
                    // A pre-mapped discovery route without the sidecar-channel policy would fall through to the
                    // any-workload fallback and silently deny every subscription discovery.
                    _ = app.MapSubscribeHandler();
                    break;
                case "public-project":
                    _ = app.MapPost("/project/v2", () => Interlocked.Increment(ref hits))
                        .RequireAuthorization(EventStoreDomainServicePolicies.Project)
                        .AllowEventStorePublicEndpoint("/project/v2");
                    break;
                case "public-sidecar":
                    _ = app.MapPost("/dapr/subscribe", () => Interlocked.Increment(ref hits))
                        .RequireEventStoreSidecarChannel()
                        .AllowEventStorePublicEndpoint("/dapr/subscribe");
                    break;
                case "mismatched-public":
                    _ = app.MapGet("/faults/hit-count", () => hits)
                        .AllowEventStorePublicEndpoint("/faults/other");
                    break;
                case "broad-public":
                    _ = app.MapGet("/faults/{id}", (string id) => id)
                        .AllowEventStorePublicEndpoint("/faults/{id}");
                    break;
                case "authorization-only-project":
                    _ = app.MapPost("/project", () => Interlocked.Increment(ref hits))
                        .RequireAuthorization(EventStoreDomainServicePolicies.Project);
                    break;
                default:
                    _ = app.MapPost("/project", () => Interlocked.Increment(ref hits))
                        .RequireEventStoreDomainServicePolicy("/project");
                    break;
            }
        }

        if (overrideKind != "secured-project")
        {
            InvalidOperationException failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(beforeSdk: MapOverrides));
            failure.Message.ShouldContain(overrideKind switch
            {
                "weak-project" or "authorization-only-project" => "/project",
                "weak-subscribe" => "/dapr/subscribe",
                "public-project" => "/project/v2",
                "public-sidecar" => "/dapr/subscribe",
                "broad-public" => "/faults/{id}",
                _ => "/faults/hit-count",
            });
            hits.ShouldBe(0);
            return;
        }

        await using WebApplication app = await StartAsync(beforeSdk: MapOverrides);
        using HttpRequestMessage forged = JsonPost("/project", "{}");
        forged.Headers.Add(DaprAppChannelToken.HeaderName, ChannelToken);
        forged.Headers.Add(EventStoreWorkloadAuthenticationDefaults.DaprCallerHeaderName, Caller);
        using HttpResponseMessage forgedResponse = await app.GetTestClient().SendAsync(forged, TestContext.Current.CancellationToken);
        using HttpRequestMessage allowed = JsonPost("/project", "{}");
        AddInternalHeaders(allowed, Assertion([EventStoreWorkloadOperations.DomainServiceProject]), [ChannelToken]);
        using HttpResponseMessage allowedResponse = await app.GetTestClient().SendAsync(allowed, TestContext.Current.CancellationToken);

        forgedResponse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        allowedResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        hits.ShouldBe(1);
    }

    /// <summary>A catalog policy's name cannot stand in for its operation requirement.</summary>
    [Fact]
    public async Task StartupRejectsCanonicalPolicyMissingItsOperationRequirement()
    {
        InvalidOperationException failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(
            configureServices: services => services.PostConfigure<AuthorizationOptions>(options =>
                options.AddPolicy(EventStoreDomainServicePolicies.Project,
                    EventStoreWorkloadAuthenticationExtensions.CreateAnyWorkloadPolicy(EventStoreWorkloadAuthenticationDefaults.WorkloadScheme)))));
        failure.Message.ShouldContain("/project");
        failure.Message.ShouldContain("resolved policy must require the cataloged workload operation");
    }

    /// <summary>Legacy public-endpoint markers cannot create anonymous exceptions on conforming SDK hosts.</summary>
    [Fact]
    public async Task ExplicitPublicEndpoint_FailsClosedAtStartup()
    {
        await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(beforeSdk: application =>
            application.MapGet("/metadata/timesheets", () => "timesheets")
                .AllowEventStorePublicEndpoint("/metadata/timesheets")));
    }

    /// <summary>A late canonical replacement cannot bypass the catalog guard after startup validation.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LateCanonicalReplacementWithoutCatalogGuardIsDeniedBeforeHandler(bool emptyMethods)
    {
        int calls = 0;
        var initial = new Microsoft.AspNetCore.Routing.RouteEndpointBuilder(_ => Task.CompletedTask,
            Microsoft.AspNetCore.Routing.Patterns.RoutePatternFactory.Parse("/project"), 0);
        initial.Metadata.Add(new Microsoft.AspNetCore.Routing.HttpMethodMetadata([HttpMethods.Post]));
        initial.Metadata.Add(new Microsoft.AspNetCore.Authorization.AuthorizeAttribute(EventStoreDomainServicePolicies.Project));
        initial.Metadata.Add(new DomainRouteCatalogGuardMetadata());
        var source = new HttpHostSecurityMutableEndpointSource(initial.Build());
        await using WebApplication app = await StartAsync(beforeSdk: application =>
            ((Microsoft.AspNetCore.Routing.IEndpointRouteBuilder)application).DataSources.Add(source));
        var replacement = new Microsoft.AspNetCore.Routing.RouteEndpointBuilder(_ => { calls++; return Task.CompletedTask; },
            Microsoft.AspNetCore.Routing.Patterns.RoutePatternFactory.Parse("/project"), 0);
        replacement.Metadata.Add(new Microsoft.AspNetCore.Routing.HttpMethodMetadata(emptyMethods ? [] : [HttpMethods.Post]));
        replacement.Metadata.Add(new Microsoft.AspNetCore.Authorization.AuthorizeAttribute(EventStoreDomainServicePolicies.Project));
        source.Replace(replacement.Build());
        using HttpRequestMessage request = JsonPost("/project", "{}");
        AddInternalHeaders(request, Assertion([EventStoreWorkloadOperations.DomainServiceProject]), [ChannelToken]);
        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        calls.ShouldBe(0);
    }

    /// <summary>Empty method metadata requires the canonical POST catalog guard and preserves guarded overrides.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EmptyMethodCanonicalOverrideRequiresCatalogGuard(bool guarded)
    {
        int calls = 0;
        void MapOverride(WebApplication application)
        {
            var endpoint = application.MapPost("/project", () => { calls++; return Results.Ok(); })
                .WithMetadata(new Microsoft.AspNetCore.Routing.HttpMethodMetadata([]));
            if (guarded) endpoint.RequireEventStoreDomainServicePolicy("/project");
            else endpoint.RequireAuthorization(EventStoreDomainServicePolicies.Project);
        }
        if (!guarded)
        {
            await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(beforeSdk: MapOverride));
            calls.ShouldBe(0);
            return;
        }
        await using WebApplication app = await StartAsync(beforeSdk: MapOverride);
        using HttpRequestMessage request = JsonPost("/project", "{}");
        AddInternalHeaders(request, Assertion([EventStoreWorkloadOperations.DomainServiceProject]), [ChannelToken]);
        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        calls.ShouldBe(1);
    }

    /// <summary>The real actor discovery route admits a channel token and refuses an untokened request.</summary>
    [Fact]
    public async Task ActorConfigurationRoute_RequiresTheAppChannelToken()
    {
        await using WebApplication app = await StartAsync(
            configureServices: services => services.AddActors(configure: null),
            beforeSdk: application => application.MapActorsHandlers().RequireEventStoreSidecarChannel());
        using HttpResponseMessage denied = await app.GetTestClient().GetAsync("/dapr/config", TestContext.Current.CancellationToken);
        using var admitted = new HttpRequestMessage(HttpMethod.Get, "/dapr/config");
        admitted.Headers.Add(DaprAppChannelToken.HeaderName, ChannelToken);
        using HttpResponseMessage response = await app.GetTestClient().SendAsync(admitted, TestContext.Current.CancellationToken);

        denied.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    /// <summary>A canonical route cannot use subscription metadata to replace its operation policy with the channel policy.</summary>
    [Fact]
    public async Task TopicMarkedCanonicalOverride_StillRequiresTheCatalogOperationPolicy()
    {
        InvalidOperationException failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(
            beforeSdk: application => application.MapPost("/project", () => Results.Ok())
                .WithTopic("pubsub", "widget.events").RequireEventStoreSidecarChannel()));

        failure.Message.ShouldContain(EventStoreDomainServicePolicies.Project);
    }

    /// <summary>Invalid production contracts and lifetime bounds fail startup with the setting name.</summary>
    /// <param name="scenario">The invalid setting.</param>
    [Theory]
    [InlineData("jwt-contract")]
    [InlineData("lifetime-zero")]
    [InlineData("lifetime-too-large")]
    public async Task ProductionInvalidCredentialConfiguration_FailsStartup(string scenario)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Authentication:JwtBearer:Authority"] = AuthorityIssuer,
            ["Authentication:JwtBearer:Issuer"] = AuthorityIssuer,
            ["Authentication:JwtBearer:SigningKey"] = null,
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = SecurityAlgorithms.RsaSha256,
            ["Authentication:JwtBearer:RequireHttpsMetadata"] = "true",
        };
        if (scenario == "jwt-contract") settings["Authentication:JwtBearer:Audience"] = null;
        else settings["Authentication:Workload:MaximumLifetimeSeconds"] = scenario == "lifetime-zero" ? "0" : "3600";

        InvalidOperationException failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(
            environmentName: Environments.Production, settings: settings));

        failure.Message.ShouldContain(scenario == "jwt-contract" ? "Authentication:JwtBearer" : "MaximumLifetimeSeconds");
        failure.Message.ShouldNotContain(ChannelToken);
        failure.Message.ShouldNotContain(SigningKey);
    }

    /// <summary>Development logs the missing setting and still denies protected work under unusable credentials.</summary>
    /// <param name="scenario">The missing or invalid receiver setting.</param>
    /// <param name="reason">The bounded denial reason.</param>
    [Theory]
    [InlineData("channel", WorkloadAuthenticationReasons.ChannelUnconfigured)]
    [InlineData("lifetime", WorkloadAuthenticationReasons.VerifierUnconfigured)]
    public async Task DevelopmentInvalidCredentialConfiguration_LogsTheSettingAndDeniesWork(string scenario, string reason)
    {
        var logs = new CapturingLoggerProvider();
        var processor = new CapturingWidgetProcessor();
        var settings = new Dictionary<string, string?>
        {
            [scenario == "channel" ? DaprAppChannelToken.ConfigurationKey : "Authentication:Workload:MaximumLifetimeSeconds"]
                = scenario == "channel" ? null : "3600",
        };
        await using WebApplication app = await StartAsync(settings: settings, logs: logs, processor: processor);
        var gap = logs.Entries.Where(static entry => entry.EventId.Id == 5531).ShouldHaveSingleItem();
        gap.Level.ShouldBe(LogLevel.Warning);
        gap.Message.ShouldContain(scenario == "channel" ? DaprAppChannelToken.ConfigurationKey : "MaximumLifetimeSeconds");
        gap.Message.ShouldNotContain(ChannelToken);
        gap.Message.ShouldNotContain(SigningKey);
        using HttpRequestMessage request = ProcessRequest(Assertion([EventStoreWorkloadOperations.DomainServiceProcess]));
        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        processor.Commands.ShouldBeEmpty();
        logs.Messages.ShouldContain(message => message.Contains("Reason=" + reason, StringComparison.Ordinal));
    }

    /// <summary>Authority-mode trusted-effect submitters refuse startup without their own workload client.</summary>
    /// <param name="missing">The absent client setting.</param>
    [Theory]
    [InlineData("ClientId")]
    [InlineData("ClientSecret")]
    public async Task TrustedEffectSubmitter_WithoutAuthorityClientCredentials_FailsStartup(string missing)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Authentication:JwtBearer:Authority"] = AuthorityIssuer,
            ["Authentication:JwtBearer:Issuer"] = AuthorityIssuer,
            ["Authentication:JwtBearer:SigningKey"] = null,
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = SecurityAlgorithms.RsaSha256,
            ["Authentication:JwtBearer:RequireHttpsMetadata"] = "true",
            ["Authentication:WorkloadIssuer:ClientId"] = AppId,
            ["Authentication:WorkloadIssuer:ClientSecret"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)),
        };
        settings["Authentication:WorkloadIssuer:" + missing] = null;

        OptionsValidationException failure = await Should.ThrowAsync<OptionsValidationException>(() => StartAsync(
            environmentName: Environments.Production, settings: settings,
            configureServices: services => services.AddHttpClient("trusted-effects").AddEventStoreTrustedEffectWorkloadAssertion()));

        failure.Message.ShouldContain("Authentication:WorkloadIssuer:" + missing);
    }

    /// <summary>Unsafe correlation headers use the server trace identifier in bounded authentication-denial logs.</summary>
    /// <param name="scenario">The unsafe correlation value.</param>
    [Theory]
    [InlineData("oversized")]
    [InlineData("comma")]
    [InlineData("equals")]
    public async Task InvalidCorrelationHeader_UsesTheTraceIdentifierInDenialTelemetry(string scenario)
    {
        var logs = new CapturingLoggerProvider();
        await using WebApplication app = await StartAsync(logs: logs);
        string correlation = scenario switch { "comma" => "bad,correlation", "equals" => "bad=correlation", _ => new string('x', 129) };
        using HttpRequestMessage request = ProcessRequest(null);
        request.Headers.Remove("X-Correlation-ID");
        request.Headers.Add("X-Correlation-ID", correlation);
        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var denial = logs.Entries.Where(static entry => entry.EventId.Id == 5501).ShouldHaveSingleItem();
        denial.TraceId.ShouldNotBeNullOrEmpty();
        denial.Message.ShouldContain("CorrelationId=" + denial.TraceId);
        denial.Message.ShouldNotContain(correlation);
    }

    /// <summary>An otherwise validated principal with conflicting authorized parties cannot become a workload.</summary>
    [Fact]
    public void WorkloadEvaluator_RejectsAmbiguousCallerClaims()
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var principal = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
        [
            new System.Security.Claims.Claim("iat", now.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new System.Security.Claims.Claim("exp", (now + 120).ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new System.Security.Claims.Claim(EventStoreWorkloadAuthenticationDefaults.CallerClaimType, Caller),
            new System.Security.Claims.Claim(EventStoreWorkloadAuthenticationDefaults.CallerClaimType, "another-caller"),
            new System.Security.Claims.Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceProcess),
        ]));

        WorkloadAssertionEvaluation evaluation = WorkloadAssertionEvaluator.Evaluate(principal,
            EventStoreWorkloadAuthenticationDefaults.WorkloadScheme,
            new WorkloadAuthenticationOptions { Audience = AppId, AllowedCallers = [Caller] },
            allowedCallersOverride: null, daprCallerHeader: default, DateTimeOffset.UtcNow, TimeSpan.Zero);

        evaluation.Succeeded.ShouldBeFalse();
        evaluation.ReasonCode.ShouldBe(WorkloadAuthenticationReasons.CallerAmbiguous);
        evaluation.Principal.ShouldBeNull();
    }

    /// <summary>An explicit JWT algorithm-validation failure retains its bounded reason code.</summary>
    [Fact]
    public void WorkloadEvaluator_ClassifiesInvalidAlgorithms()
        => WorkloadAssertionEvaluator.ClassifyFailure(new SecurityTokenInvalidAlgorithmException())
            .ShouldBe(WorkloadAuthenticationReasons.AlgorithmInvalid);

    private static async Task<WebApplication> StartAsync(
        string environmentName = "Development",
        Dictionary<string, string?>? settings = null,
        CapturingWidgetProcessor? processor = null,
        CapturingLoggerProvider? logs = null,
        Action<IServiceCollection>? configureServices = null,
        Action<WebApplication>? beforeSdk = null)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environmentName });
        _ = builder.WebHost.UseTestServer();
        var configuration = new Dictionary<string, string?>
        {
            [DaprAppChannelToken.ConfigurationKey] = ChannelToken,
            ["EventStore:DomainService:AppId"] = AppId,
            ["Authentication:JwtBearer:Issuer"] = Issuer,
            ["Authentication:JwtBearer:Audience"] = "hexalith-eventstore",
            ["Authentication:JwtBearer:SigningKey"] = SigningKey,
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = SecurityAlgorithms.HmacSha256,
            ["Authentication:JwtBearer:RequireHttpsMetadata"] = "false",
        };
        foreach (KeyValuePair<string, string?> setting in settings ?? [])
        {
            configuration[setting.Key] = setting.Value;
        }

        if (configuration.TryGetValue("Authentication:JwtBearer:Authority", out string? authority) && authority is not null)
        {
            _ = configuration.Remove("Authentication:JwtBearer:AllowedAlgorithms:0", out _);
            configuration["Authentication:JwtBearer:AllowedAlgorithms:0"] = SecurityAlgorithms.RsaSha256;
        }

        _ = builder.Configuration.AddInMemoryCollection(configuration);
        builder.Logging.ClearProviders();
        builder.Logging.AddFilter(typeof(DomainServiceAdministratorAssertions).FullName, LogLevel.Debug);
        if (logs is not null)
        {
            _ = builder.Logging.AddProvider(logs);
        }

        _ = builder.AddEventStoreDomainService(typeof(WidgetAggregate).Assembly);
        // This suite isolates workload/channel/authority verification. Catalog admission has its
        // own real-HTTP, Dapr and mTLS positive/negative qualification fixture.
        builder.Services.AddScoped<IDomainRouteCatalogGuard, DomainRouteCatalogIsolatedGuard>();
        var readModelStore = new InMemoryReadModelStore();
        builder.Services.AddSingleton<IReadModelStore>(readModelStore);
        // Fault-only store overrides still need a local batch implementation for hosted cleanup.
        builder.Services.AddSingleton<IReadModelBatchStore>(services =>
            services.GetRequiredService<IReadModelStore>() as IReadModelBatchStore ?? readModelStore);
        builder.Services.AddEventStoreReadModelStore();
        if (processor is not null)
        {
            _ = builder.Services.AddKeyedSingleton<IDomainProcessor>("widget", processor);
            _ = builder.Services.AddKeyedSingleton<IAsyncDomainProcessor>("widget", processor);
        }

        configureServices?.Invoke(builder.Services);
        WebApplication app = builder.Build();
        beforeSdk?.Invoke(app);
        _ = app.UseEventStoreDomainService();
        try
        {
            await app.StartAsync(TestContext.Current.CancellationToken);
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }

        return app;
    }

    private static HttpRequestMessage ProcessRequest(
        string? assertion,
        IReadOnlyList<string>? channelTokens = null,
        bool adminFlag = false,
        string adminFlagKey = "actor:globalAdmin",
        string correlationId = "corr-1")
    {
        Dictionary<string, string> extensions = new(StringComparer.Ordinal) { ["keep"] = "me" };
        if (adminFlag)
        {
            extensions[adminFlagKey] = "true";
        }

        var body = new DomainServiceRequest(
            new CommandEnvelope(
                MessageId: UniqueIdHelper.GenerateSortableUniqueStringId(),
                TenantId: "tenant-a",
                Domain: "widget",
                AggregateId: "widget-1",
                CommandType: nameof(CreateWidget),
                Payload: JsonSerializer.SerializeToUtf8Bytes(new CreateWidget()),
                CorrelationId: correlationId,
                CausationId: null,
                UserId: "acting-user",
                Extensions: extensions),
            CurrentState: null);
        var request = new HttpRequestMessage(HttpMethod.Post, "/process")
        {
            Content = JsonContent.Create(body, options: JsonSerializerOptions.Web),
        };
        AddInternalHeaders(request, assertion, channelTokens ?? [ChannelToken]);
        return request;
    }

    private static HttpRequestMessage JsonPost(string route, string json)
        => new(HttpMethod.Post, route) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static void AddInternalHeaders(HttpRequestMessage request, string? assertion, IReadOnlyList<string> channelTokens)
    {
        request.Headers.Add("X-Correlation-ID", "story-5-5-domain");
        if (channelTokens.Count > 0)
        {
            request.Headers.Add(DaprAppChannelToken.HeaderName, channelTokens);
        }

        if (assertion is not null)
        {
            request.Headers.Add(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName, assertion);
        }
    }

    private static string Assertion(
        IReadOnlyCollection<string> operations,
        string audience = AppId,
        string caller = Caller,
        DateTime? issuedAt = null,
        TimeSpan? lifetime = null,
        string? signingKey = null,
        IReadOnlyDictionary<string, object>? extraClaims = null,
        DateTime? notBefore = null,
        string algorithm = SecurityAlgorithms.HmacSha256)
    {
        DateTime issued = issuedAt ?? DateTime.UtcNow;
        var claims = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [EventStoreWorkloadAuthenticationDefaults.CallerClaimType] = caller,
            [EventStoreWorkloadAuthenticationDefaults.OperationClaimType] = operations.ToArray(),
            ["global_admin"] = "true",
            ["eventstore:tenant"] = "tenant-a",
        };
        foreach (KeyValuePair<string, object> claim in extraClaims ?? new Dictionary<string, object>())
        {
            claims[claim.Key] = claim.Value;
        }

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = audience,
            IssuedAt = issued,
            NotBefore = notBefore ?? issued,
            Expires = issued.Add(lifetime ?? TimeSpan.FromMinutes(2)),
            Claims = claims,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey ?? SigningKey)),
                algorithm),
        };
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(descriptor);
    }

    private static string RsaAssertion(SecurityKey signingKey, IReadOnlyCollection<string> operations)
    {
        DateTime issued = DateTime.UtcNow;
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = AuthorityIssuer,
            Audience = AppId,
            IssuedAt = issued,
            NotBefore = issued,
            Expires = issued.AddMinutes(5),
            Claims = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                [EventStoreWorkloadAuthenticationDefaults.CallerClaimType] = Caller,
                [EventStoreWorkloadAuthenticationDefaults.OperationClaimType] = operations.ToArray(),
            },
            SigningCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.RsaSha256),
        };
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(descriptor);
    }

    private sealed class CapturingWidgetProcessor : IDomainProcessor, IAsyncDomainProcessor
    {
        private readonly ConcurrentQueue<CommandEnvelope> _commands = new();

        public IReadOnlyCollection<CommandEnvelope> Commands => [.. _commands];

        public Task<DomainResult> ProcessAsync(CommandEnvelope command, object? currentState)
            => ProcessAsync(command, currentState, CancellationToken.None);

        public Task<DomainResult> ProcessAsync(CommandEnvelope command, object? currentState, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(command);
            _commands.Enqueue(command);
            return Task.FromResult(DomainResult.Success(new IEventPayload[] { new WidgetCreated() }));
        }
    }

    private sealed class FrozenTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class DelegateVerifier(Func<DomainServiceAdministratorClaim, bool> verify) : IDomainServiceAdministratorVerifier
    {
        public Task<bool> IsCurrentGlobalAdministratorAsync(DomainServiceAdministratorClaim claim, CancellationToken cancellationToken)
            => Task.FromResult(verify(claim));
    }

    private sealed class UnavailableConfigurationManager : BaseConfigurationManager, IConfigurationManager<OpenIdConnectConfiguration>
    {
        /// <inheritdoc />
        public Task<OpenIdConnectConfiguration> GetConfigurationAsync(CancellationToken cancel)
            => throw new InvalidOperationException("IDX20803: Unable to obtain configuration.");

        /// <inheritdoc />
        public override Task<BaseConfiguration> GetBaseConfigurationAsync(CancellationToken cancel)
            => throw new InvalidOperationException("IDX20803: Unable to obtain configuration.");

        /// <inheritdoc />
        public override void RequestRefresh()
        {
        }
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        private readonly ConcurrentQueue<string> _messages = new();
        private readonly ConcurrentQueue<(EventId EventId, LogLevel Level, string Message, string? TraceId)> _entries = new();

        /// <summary>Gets emitted event metadata and the active trace identifier at logging time.</summary>
        public IReadOnlyCollection<(EventId EventId, LogLevel Level, string Message, string? TraceId)> Entries => [.. _entries];

        public IReadOnlyCollection<string> Messages => [.. _messages];

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(_messages, _entries);

        public void Dispose()
        {
        }

        private sealed class CapturingLogger(ConcurrentQueue<string> messages, ConcurrentQueue<(EventId EventId, LogLevel Level, string Message, string? TraceId)> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull
                => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                string message = formatter(state, exception) + (exception is null ? string.Empty : " | " + exception);
                messages.Enqueue(message);
                entries.Enqueue((eventId, logLevel, message, Activity.Current?.TraceId.ToString()));
            }
        }
    }

    private sealed class CountingWidgetEventHandler : IEventStoreDomainEventHandler<WidgetCreated>
    {
        public int Count { get; private set; }

        public Task HandleAsync(WidgetCreated @event, EventStoreDomainEventContext context, CancellationToken cancellationToken = default)
        {
            Count++;
            return Task.CompletedTask;
        }
    }
}
