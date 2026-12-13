using System.IO.Pipelines;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Server.Tests.TestUtilities;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Authentication;

/// <summary>
/// Verifies that authority discovery, signing-key retrieval, queue waits, and token requests share one single
/// issuance deadline while preserving caller cancellation semantics and semaphore/cache isolation.
/// </summary>
public sealed class JwtWorkloadAssertionIssuerDeadlineTests : IDisposable
{
    private const string Authority = "https://identity.example.test/realms/hexalith";
    private const string TokenEndpoint = Authority + "/protocol/openid-connect/token";
    private const string JwksEndpoint = Authority + "/jwks";

    private readonly string _certificatePath = Path.Combine(Path.GetTempPath(), "workload-deadline-" + Guid.NewGuid().ToString("N") + ".pfx");
    private readonly string _clientSecret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    /// <summary>
    /// Initializes a new instance of the <see cref="JwtWorkloadAssertionIssuerDeadlineTests"/> class.
    /// </summary>
    public JwtWorkloadAssertionIssuerDeadlineTests()
    {
        using RSA rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=workload-deadline-test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        using X509Certificate2 certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddDays(1));
        File.WriteAllBytes(_certificatePath, certificate.Export(X509ContentType.Pkcs12));
    }

    /// <summary>
    /// Discovery, signing-key retrieval, and token POST share one single budget: time spent in discovery and JWKS
    /// leaves only the remainder for the token POST rather than granting a fresh timeout per request.
    /// </summary>
    [Fact]
    public async Task SingleBudget_SharedAcrossDiscoverySigningKeysAndTokenPost_ExpiresAtRemainingBudget()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        string jwksJson = CreateJwksJson();
        var tokenStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tokenCanceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int tokenAttempt = 0;

        using var handler = new StagedAuthorityTestHandler(async (request, cancellationToken) =>
        {
            string path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/.well-known/openid-configuration", StringComparison.Ordinal))
            {
                clock.Advance(TimeSpan.FromSeconds(4));
                return StagedAuthorityTestHandler.JsonOk(DiscoveryJson());
            }

            if (path.EndsWith("/jwks", StringComparison.Ordinal))
            {
                clock.Advance(TimeSpan.FromSeconds(4));
                return StagedAuthorityTestHandler.JsonOk(jwksJson);
            }

            if (Interlocked.Increment(ref tokenAttempt) == 1)
            {
                tokenStarted.SetResult();
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    tokenCanceled.TrySetResult();
                    throw;
                }
            }

            return TokenJsonResponse(clock.GetUtcNow(), "sample", EventStoreWorkloadOperations.DomainServiceProcess);
        });

        await using ServiceProvider services = BuildClientCredentialsProvider(
            handler,
            clock,
            authorityTimeout: TimeSpan.FromSeconds(10),
            explicitTokenEndpoint: null);
        IWorkloadAssertionIssuer issuer = services.GetRequiredService<IWorkloadAssertionIssuer>();
        var request = new WorkloadAssertionRequest("sample", EventStoreWorkloadOperations.DomainServiceProcess);

        Task<string?> firstAttempt = issuer.IssueAsync(request, TestContext.Current.CancellationToken).AsTask();
        await tokenStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        // 8s of the 10s budget were already consumed by discovery (4s) + JWKS (4s); advancing 1s leaves 1s remaining.
        clock.Advance(TimeSpan.FromSeconds(1));
        tokenCanceled.Task.IsCompleted.ShouldBeFalse();

        // Advancing the final 1s expires the single 10s budget immediately.
        clock.Advance(TimeSpan.FromSeconds(1));
        await tokenCanceled.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        (await firstAttempt.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)).ShouldBeNull();

        // Subsequent issuance succeeds and reuses the cached discovery/JWKS snapshot.
        string? second = await issuer.IssueAsync(request, TestContext.Current.CancellationToken);
        ScopedWorkloadTokenEndpoint.AssertExactlyScoped(second, "sample", EventStoreWorkloadOperations.DomainServiceProcess);
        handler.DiscoveryCalls.ShouldBe(1);
        handler.JwksCalls.ShouldBe(1);
        handler.TokenCalls.ShouldBe(2);
    }

    /// <summary>
    /// Slow discovery consumes part of the single issuance budget so signing-key retrieval expires at the remaining
    /// budget before any token POST is attempted.
    /// </summary>
    [Fact]
    public async Task SingleBudget_SharedAcrossDiscoveryAndSigningKeys_ExpiresBeforeTokenPost()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        string jwksJson = CreateJwksJson();
        var jwksStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var jwksCanceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int jwksAttempt = 0;

        using var handler = new StagedAuthorityTestHandler(async (request, cancellationToken) =>
        {
            string path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/.well-known/openid-configuration", StringComparison.Ordinal))
            {
                clock.Advance(TimeSpan.FromSeconds(6));
                return StagedAuthorityTestHandler.JsonOk(DiscoveryJson(includeJwks: true));
            }

            if (path.EndsWith("/jwks", StringComparison.Ordinal))
            {
                if (Interlocked.Increment(ref jwksAttempt) == 1)
                {
                    jwksStarted.SetResult();
                    try
                    {
                        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                    }
                    catch (OperationCanceledException)
                    {
                        jwksCanceled.TrySetResult();
                        throw;
                    }
                }

                return StagedAuthorityTestHandler.JsonOk(jwksJson);
            }

            return TokenJsonResponse(clock.GetUtcNow(), "sample", EventStoreWorkloadOperations.DomainServiceProcess);
        });

        await using ServiceProvider services = BuildClientCredentialsProvider(
            handler,
            clock,
            authorityTimeout: TimeSpan.FromSeconds(10),
            explicitTokenEndpoint: null);
        IWorkloadAssertionIssuer issuer = services.GetRequiredService<IWorkloadAssertionIssuer>();
        var request = new WorkloadAssertionRequest("sample", EventStoreWorkloadOperations.DomainServiceProcess);

        Task<string?> firstAttempt = issuer.IssueAsync(request, TestContext.Current.CancellationToken).AsTask();
        await jwksStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        // Discovery consumed 6s of the 10s budget, leaving only 4s for JWKS.
        clock.Advance(TimeSpan.FromSeconds(3));
        jwksCanceled.Task.IsCompleted.ShouldBeFalse();

        clock.Advance(TimeSpan.FromSeconds(1));
        await jwksCanceled.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        (await firstAttempt.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)).ShouldBeNull();
        handler.TokenCalls.ShouldBe(0);

        // Subsequent issuance succeeds cleanly without leaked gates.
        string? second = await issuer.IssueAsync(request, TestContext.Current.CancellationToken);
        ScopedWorkloadTokenEndpoint.AssertExactlyScoped(second, "sample", EventStoreWorkloadOperations.DomainServiceProcess);
        handler.DiscoveryCalls.ShouldBe(2);
        handler.JwksCalls.ShouldBe(2);
        handler.TokenCalls.ShouldBe(1);
    }

    /// <summary>
    /// In bound-assertion mode with an explicit token endpoint, the token POST, authority discovery, and signing-key
    /// retrieval all share one single issuance deadline.
    /// </summary>
    [Fact]
    public async Task SingleBudget_BoundAssertion_SharedAcrossTokenPostDiscoveryAndSigningKeys()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow.AddSeconds(-30));
        WorkloadBindingAuthority bindingAuthority = CreateBindingAuthority(clock);
        var jwksStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var jwksCanceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int jwksAttempt = 0;

        using var handler = new StagedAuthorityTestHandler(async (request, cancellationToken) =>
        {
            string path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/.well-known/openid-configuration", StringComparison.Ordinal))
            {
                clock.Advance(TimeSpan.FromSeconds(3));
                return StagedAuthorityTestHandler.JsonOk(JsonSerializer.Serialize(bindingAuthority.GetMetadata()));
            }

            if (path.EndsWith("/jwks", StringComparison.Ordinal))
            {
                if (Interlocked.Increment(ref jwksAttempt) == 1)
                {
                    jwksStarted.SetResult();
                    try
                    {
                        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                    }
                    catch (OperationCanceledException)
                    {
                        jwksCanceled.TrySetResult();
                        throw;
                    }
                }

                return StagedAuthorityTestHandler.JsonOk(JsonSerializer.Serialize(bindingAuthority.GetPublicKeys()));
            }

            clock.Advance(TimeSpan.FromSeconds(5));
            return await IssueBoundTokenResponseAsync(bindingAuthority, request, cancellationToken);
        });

        using var httpClient = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
        using JwtWorkloadAssertionIssuer issuer = CreateBoundIssuer(
            _ => httpClient,
            clock,
            explicitTokenEndpoint: Authority + "/token");
        WorkloadAssertionRequest boundRequest = CreateBoundRequest();

        Task<string?> firstAttempt = issuer.IssueAsync(boundRequest, TestContext.Current.CancellationToken).AsTask();
        await jwksStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        // 8s of the 10s budget were already spent in token POST (5s) + discovery (3s).
        clock.Advance(TimeSpan.FromSeconds(1));
        jwksCanceled.Task.IsCompleted.ShouldBeFalse();

        clock.Advance(TimeSpan.FromSeconds(1));
        await jwksCanceled.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        (await firstAttempt.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)).ShouldBeNull();

        // Subsequent bound issuance completes within budget and caches metadata/JWKS.
        string? second = await issuer.IssueAsync(boundRequest, TestContext.Current.CancellationToken);
        second.ShouldNotBeNull();
        string? third = await issuer.IssueAsync(boundRequest, TestContext.Current.CancellationToken);
        third.ShouldNotBeNull();
        third.ShouldNotBe(second);
        handler.DiscoveryCalls.ShouldBe(2);
        handler.JwksCalls.ShouldBe(2);
        handler.TokenCalls.ShouldBe(3);
    }

    /// <summary>
    /// A caller waiting on the token issuance gate expires within its own budget without canceling the gate holder
    /// and without leaking or over-releasing the semaphore.
    /// </summary>
    [Fact]
    public async Task GateQueueWait_ExpiresWithinSingleBudget_WithoutCancelingHolderOrLeakingGate()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var holderEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseHolder = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        bool holderCanceled = false;

        using var handler = new StagedAuthorityTestHandler(async (request, cancellationToken) =>
        {
            string body = await request.Content!.ReadAsStringAsync(cancellationToken);
            if (body.Contains("eventstore-audience.holder", StringComparison.Ordinal))
            {
                holderEntered.SetResult();
                using CancellationTokenRegistration registration = cancellationToken.Register(() => holderCanceled = true);
                await releaseHolder.Task.WaitAsync(cancellationToken);
                return TokenJsonResponse(clock.GetUtcNow(), "holder", EventStoreWorkloadOperations.DomainServiceProcess);
            }

            return TokenJsonResponse(clock.GetUtcNow(), "after", EventStoreWorkloadOperations.DomainServiceQuery);
        });

        int clientCall = 0;
        using var holderClient = new HttpClient(handler, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(10) };
        using var waiterClient = new HttpClient(handler, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(3) };
        using var afterClient = new HttpClient(handler, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(10) };
        using JwtWorkloadAssertionIssuer issuer = CreateClientCredentialsIssuer(
            () => Interlocked.Increment(ref clientCall) switch
            {
                1 => holderClient,
                2 => waiterClient,
                _ => afterClient,
            },
            clock,
            explicitTokenEndpoint: TokenEndpoint);

        Task<string?> holderTask = issuer.IssueAsync(
            new WorkloadAssertionRequest("holder", EventStoreWorkloadOperations.DomainServiceProcess),
            TestContext.Current.CancellationToken).AsTask();
        await holderEntered.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Task<string?> waiterTask = issuer.IssueAsync(
            new WorkloadAssertionRequest("waiter", EventStoreWorkloadOperations.DomainServiceProcess),
            TestContext.Current.CancellationToken).AsTask();

        // Advance past the waiter's 3s budget while the holder (10s budget) still holds the gate.
        clock.Advance(TimeSpan.FromSeconds(3));
        (await waiterTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)).ShouldBeNull();
        holderCanceled.ShouldBeFalse();
        holderTask.IsCompleted.ShouldBeFalse();

        // Release the holder and confirm both holder and a subsequent issuance succeed cleanly.
        releaseHolder.SetResult();
        string? holderToken = await holderTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        ScopedWorkloadTokenEndpoint.AssertExactlyScoped(holderToken, "holder", EventStoreWorkloadOperations.DomainServiceProcess);

        string? afterToken = await issuer.IssueAsync(
            new WorkloadAssertionRequest("after", EventStoreWorkloadOperations.DomainServiceQuery),
            TestContext.Current.CancellationToken);
        ScopedWorkloadTokenEndpoint.AssertExactlyScoped(afterToken, "after", EventStoreWorkloadOperations.DomainServiceQuery);
        handler.TokenCalls.ShouldBe(2);
    }

    /// <summary>
    /// Time spent waiting behind another caller on the issuance gate is deducted from the waiter's single issuance budget.
    /// </summary>
    [Fact]
    public async Task GateQueueWait_ConsumesSharedBudgetForSubsequentHttpWork()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var holderEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseHolder = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var waiterHttpStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var waiterHttpCanceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        using var handler = new StagedAuthorityTestHandler(async (request, cancellationToken) =>
        {
            string body = await request.Content!.ReadAsStringAsync(cancellationToken);
            if (body.Contains("eventstore-audience.holder", StringComparison.Ordinal))
            {
                holderEntered.SetResult();
                await releaseHolder.Task.WaitAsync(cancellationToken);
                return TokenJsonResponse(clock.GetUtcNow(), "holder", EventStoreWorkloadOperations.DomainServiceProcess);
            }

            waiterHttpStarted.SetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                waiterHttpCanceled.TrySetResult();
                throw;
            }

            return TokenJsonResponse(clock.GetUtcNow(), "waiter", EventStoreWorkloadOperations.DomainServiceQuery);
        });

        await using ServiceProvider services = BuildClientCredentialsProvider(
            handler,
            clock,
            authorityTimeout: TimeSpan.FromSeconds(10),
            explicitTokenEndpoint: TokenEndpoint);
        IWorkloadAssertionIssuer issuer = services.GetRequiredService<IWorkloadAssertionIssuer>();

        Task<string?> holderTask = issuer.IssueAsync(
            new WorkloadAssertionRequest("holder", EventStoreWorkloadOperations.DomainServiceProcess),
            TestContext.Current.CancellationToken).AsTask();
        await holderEntered.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        // Waiter starts at t=1s with a 10s budget (expires at t=11s).
        clock.Advance(TimeSpan.FromSeconds(1));
        Task<string?> waiterTask = issuer.IssueAsync(
            new WorkloadAssertionRequest("waiter", EventStoreWorkloadOperations.DomainServiceQuery),
            TestContext.Current.CancellationToken).AsTask();

        // Holder occupies the gate for 6 more seconds (t=7s), leaving waiter only 4s of its 10s budget.
        clock.Advance(TimeSpan.FromSeconds(6));
        releaseHolder.SetResult();
        string? holderToken = await holderTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        ScopedWorkloadTokenEndpoint.AssertExactlyScoped(holderToken, "holder", EventStoreWorkloadOperations.DomainServiceProcess);

        await waiterHttpStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        // After 3s (t=10s) waiter still has 1s left; at 4s (t=11s) its single budget expires.
        clock.Advance(TimeSpan.FromSeconds(3));
        waiterHttpCanceled.Task.IsCompleted.ShouldBeFalse();
        clock.Advance(TimeSpan.FromSeconds(1));
        await waiterHttpCanceled.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        (await waiterTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)).ShouldBeNull();
    }

    /// <summary>
    /// A bound-assertion caller waiting on the metadata gate expires within its own budget without canceling the
    /// metadata holder or leaving the metadata gate locked.
    /// </summary>
    [Fact]
    public async Task MetadataGateQueueWait_ExpiresWithinSingleBudget_WithoutCancelingHolderOrLeakingGate()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow.AddSeconds(-30));
        WorkloadBindingAuthority bindingAuthority = CreateBindingAuthority(clock);
        var discoveryEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseDiscovery = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        bool holderCanceled = false;

        using var handler = new StagedAuthorityTestHandler(async (request, cancellationToken) =>
        {
            string path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/.well-known/openid-configuration", StringComparison.Ordinal))
            {
                discoveryEntered.SetResult();
                using CancellationTokenRegistration registration = cancellationToken.Register(() => holderCanceled = true);
                await releaseDiscovery.Task.WaitAsync(cancellationToken);
                return StagedAuthorityTestHandler.JsonOk(JsonSerializer.Serialize(bindingAuthority.GetMetadata()));
            }

            if (path.EndsWith("/jwks", StringComparison.Ordinal))
            {
                return StagedAuthorityTestHandler.JsonOk(JsonSerializer.Serialize(bindingAuthority.GetPublicKeys()));
            }

            return await IssueBoundTokenResponseAsync(bindingAuthority, request, cancellationToken);
        });

        int clientCall = 0;
        using var holderClient = new HttpClient(handler, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(10) };
        using var waiterClient = new HttpClient(handler, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(3) };
        using var afterClient = new HttpClient(handler, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(10) };
        using JwtWorkloadAssertionIssuer issuer = CreateBoundIssuer(
            _ => Interlocked.Increment(ref clientCall) switch
            {
                1 => holderClient,
                2 => waiterClient,
                _ => afterClient,
            },
            clock,
            explicitTokenEndpoint: null);
        WorkloadAssertionRequest boundRequest = CreateBoundRequest();

        Task<string?> holderTask = issuer.IssueAsync(boundRequest, TestContext.Current.CancellationToken).AsTask();
        await discoveryEntered.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Task<string?> waiterTask = issuer.IssueAsync(boundRequest, TestContext.Current.CancellationToken).AsTask();

        clock.Advance(TimeSpan.FromSeconds(3));
        (await waiterTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)).ShouldBeNull();
        holderCanceled.ShouldBeFalse();
        holderTask.IsCompleted.ShouldBeFalse();

        releaseDiscovery.SetResult();
        (await holderTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)).ShouldNotBeNull();

        (await issuer.IssueAsync(boundRequest, TestContext.Current.CancellationToken)).ShouldNotBeNull();
        handler.DiscoveryCalls.ShouldBe(1);
        handler.JwksCalls.ShouldBe(1);
        handler.TokenCalls.ShouldBe(2);
    }

    /// <summary>
    /// Authority discovery timeouts on both headers and slow response body streams are bounded by the single deadline
    /// and leave gates reusable for subsequent requests.
    /// </summary>
    /// <param name="phase">Whether discovery stalls before headers or while streaming the body.</param>
    [Theory]
    [InlineData("headers")]
    [InlineData("body")]
    public async Task AuthorityDiscovery_TimeoutOnHeadersAndSlowBody_BoundedBySingleDeadline(string phase)
    {
        var pipe = new Pipe();
        int discoveryAttempt = 0;
        using var handler = new StagedAuthorityTestHandler(async (request, cancellationToken) =>
        {
            string path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/.well-known/openid-configuration", StringComparison.Ordinal))
            {
                if (Interlocked.Increment(ref discoveryAttempt) == 1)
                {
                    if (phase == "headers")
                    {
                        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                    }

                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(pipe.Reader.AsStream()) };
                }

                return StagedAuthorityTestHandler.JsonOk(DiscoveryJson(includeJwks: false));
            }

            return TokenJsonResponse(DateTimeOffset.UtcNow, "sample", EventStoreWorkloadOperations.DomainServiceProcess);
        });

        await using ServiceProvider services = BuildClientCredentialsProvider(
            handler,
            timeProvider: null,
            authorityTimeout: TimeSpan.FromMilliseconds(350),
            explicitTokenEndpoint: null);
        IWorkloadAssertionIssuer issuer = services.GetRequiredService<IWorkloadAssertionIssuer>();
        using var watchdog = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        watchdog.CancelAfter(TimeSpan.FromSeconds(10));

        try
        {
            var request = new WorkloadAssertionRequest("sample", EventStoreWorkloadOperations.DomainServiceProcess);
            (await issuer.IssueAsync(request, watchdog.Token)).ShouldBeNull();

            string? subsequent = await issuer.IssueAsync(request, watchdog.Token);
            ScopedWorkloadTokenEndpoint.AssertExactlyScoped(subsequent, "sample", EventStoreWorkloadOperations.DomainServiceProcess);
            handler.DiscoveryCalls.ShouldBe(2);
            handler.TokenCalls.ShouldBe(1);
        }
        finally
        {
            await pipe.Writer.CompleteAsync();
        }
    }

    /// <summary>
    /// Signing-key (JWKS) retrieval timeouts on both headers and slow response body streams are bounded by the single
    /// deadline and leave gates reusable for subsequent requests.
    /// </summary>
    /// <param name="phase">Whether JWKS retrieval stalls before headers or while streaming the body.</param>
    [Theory]
    [InlineData("headers")]
    [InlineData("body")]
    public async Task SigningKeyRetrieval_TimeoutOnHeadersAndSlowBody_BoundedBySingleDeadline(string phase)
    {
        var pipe = new Pipe();
        string jwksJson = CreateJwksJson();
        int jwksAttempt = 0;
        using var handler = new StagedAuthorityTestHandler(async (request, cancellationToken) =>
        {
            string path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/.well-known/openid-configuration", StringComparison.Ordinal))
            {
                return StagedAuthorityTestHandler.JsonOk(DiscoveryJson(includeJwks: true));
            }

            if (path.EndsWith("/jwks", StringComparison.Ordinal))
            {
                if (Interlocked.Increment(ref jwksAttempt) == 1)
                {
                    if (phase == "headers")
                    {
                        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                    }

                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(pipe.Reader.AsStream()) };
                }

                return StagedAuthorityTestHandler.JsonOk(jwksJson);
            }

            return TokenJsonResponse(DateTimeOffset.UtcNow, "sample", EventStoreWorkloadOperations.DomainServiceProcess);
        });

        await using ServiceProvider services = BuildClientCredentialsProvider(
            handler,
            timeProvider: null,
            authorityTimeout: TimeSpan.FromMilliseconds(350),
            explicitTokenEndpoint: null);
        IWorkloadAssertionIssuer issuer = services.GetRequiredService<IWorkloadAssertionIssuer>();
        using var watchdog = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        watchdog.CancelAfter(TimeSpan.FromSeconds(10));

        try
        {
            var request = new WorkloadAssertionRequest("sample", EventStoreWorkloadOperations.DomainServiceProcess);
            (await issuer.IssueAsync(request, watchdog.Token)).ShouldBeNull();

            string? subsequent = await issuer.IssueAsync(request, watchdog.Token);
            ScopedWorkloadTokenEndpoint.AssertExactlyScoped(subsequent, "sample", EventStoreWorkloadOperations.DomainServiceProcess);
            handler.DiscoveryCalls.ShouldBe(2);
            handler.JwksCalls.ShouldBe(2);
            handler.TokenCalls.ShouldBe(1);
        }
        finally
        {
            await pipe.Writer.CompleteAsync();
        }
    }

    /// <summary>
    /// Caller cancellation cancels promptly across every issuance stage and propagates
    /// <see cref="OperationCanceledException"/> rather than collapsing to a null timeout result.
    /// </summary>
    /// <param name="stage">The stage at which caller cancellation occurs.</param>
    [Theory]
    [InlineData("gate-wait")]
    [InlineData("metadata-gate-wait")]
    [InlineData("discovery-headers")]
    [InlineData("discovery-body")]
    [InlineData("jwks-headers")]
    [InlineData("jwks-body")]
    [InlineData("token-headers")]
    [InlineData("token-body")]
    public async Task CallerCancellation_PropagatesOperationCanceledException_AcrossAllStages(string stage)
    {
        var pipe = new Pipe();
        string jwksJson = CreateJwksJson();
        var stageEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseHolder = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        bool holderCanceled = false;
        WorkloadBindingAuthority bindingAuthority = CreateBindingAuthority(TimeProvider.System);

        using var handler = new StagedAuthorityTestHandler(async (request, cancellationToken) =>
        {
            string path = request.RequestUri!.AbsolutePath;
            if (stage == "metadata-gate-wait")
            {
                if (path.EndsWith("/.well-known/openid-configuration", StringComparison.Ordinal))
                {
                    stageEntered.SetResult();
                    using CancellationTokenRegistration registration = cancellationToken.Register(() => holderCanceled = true);
                    await releaseHolder.Task.WaitAsync(cancellationToken);
                    return StagedAuthorityTestHandler.JsonOk(JsonSerializer.Serialize(bindingAuthority.GetMetadata()));
                }

                if (path.EndsWith("/jwks", StringComparison.Ordinal))
                {
                    return StagedAuthorityTestHandler.JsonOk(JsonSerializer.Serialize(bindingAuthority.GetPublicKeys()));
                }

                return await IssueBoundTokenResponseAsync(bindingAuthority, request, cancellationToken);
            }

            if (stage == "gate-wait")
            {
                stageEntered.SetResult();
                using CancellationTokenRegistration registration = cancellationToken.Register(() => holderCanceled = true);
                await releaseHolder.Task.WaitAsync(cancellationToken);
                return TokenJsonResponse(DateTimeOffset.UtcNow, "holder", EventStoreWorkloadOperations.DomainServiceProcess);
            }

            if (path.EndsWith("/.well-known/openid-configuration", StringComparison.Ordinal))
            {
                if (stage == "discovery-headers")
                {
                    stageEntered.SetResult();
                    await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                }

                if (stage == "discovery-body")
                {
                    stageEntered.SetResult();
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(pipe.Reader.AsStream()) };
                }

                return StagedAuthorityTestHandler.JsonOk(DiscoveryJson(includeJwks: stage is "jwks-headers" or "jwks-body"));
            }

            if (path.EndsWith("/jwks", StringComparison.Ordinal))
            {
                if (stage == "jwks-headers")
                {
                    stageEntered.SetResult();
                    await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                }

                if (stage == "jwks-body")
                {
                    stageEntered.SetResult();
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(pipe.Reader.AsStream()) };
                }

                return StagedAuthorityTestHandler.JsonOk(jwksJson);
            }

            if (stage == "token-headers")
            {
                stageEntered.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }

            if (stage == "token-body")
            {
                stageEntered.SetResult();
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(pipe.Reader.AsStream()) };
            }

            return TokenJsonResponse(DateTimeOffset.UtcNow, "sample", EventStoreWorkloadOperations.DomainServiceProcess);
        });

        using var callerCts = new CancellationTokenSource();
        try
        {
            if (stage == "metadata-gate-wait")
            {
                using var httpClient = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
                using JwtWorkloadAssertionIssuer boundIssuer = CreateBoundIssuer(_ => httpClient, WorkloadSecurityClock.System, explicitTokenEndpoint: null);
                WorkloadAssertionRequest boundRequest = CreateBoundRequest();
                Task<string?> holderTask = boundIssuer.IssueAsync(boundRequest, TestContext.Current.CancellationToken).AsTask();
                await stageEntered.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

                Task<string?> canceledWaiter = boundIssuer.IssueAsync(boundRequest, callerCts.Token).AsTask();
                await callerCts.CancelAsync();
                _ = await Should.ThrowAsync<OperationCanceledException>(
                    () => canceledWaiter.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
                holderCanceled.ShouldBeFalse();

                releaseHolder.SetResult();
                (await holderTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)).ShouldNotBeNull();
                return;
            }

            await using ServiceProvider services = BuildClientCredentialsProvider(
                handler,
                timeProvider: null,
                authorityTimeout: TimeSpan.FromSeconds(30),
                explicitTokenEndpoint: stage is "gate-wait" or "token-headers" or "token-body" ? TokenEndpoint : null);
            IWorkloadAssertionIssuer issuer = services.GetRequiredService<IWorkloadAssertionIssuer>();

            if (stage == "gate-wait")
            {
                Task<string?> holderTask = issuer.IssueAsync(
                    new WorkloadAssertionRequest("holder", EventStoreWorkloadOperations.DomainServiceProcess),
                    TestContext.Current.CancellationToken).AsTask();
                await stageEntered.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

                Task<string?> canceledWaiter = issuer.IssueAsync(
                    new WorkloadAssertionRequest("waiter", EventStoreWorkloadOperations.DomainServiceProcess),
                    callerCts.Token).AsTask();
                await callerCts.CancelAsync();
                _ = await Should.ThrowAsync<OperationCanceledException>(
                    () => canceledWaiter.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
                holderCanceled.ShouldBeFalse();

                releaseHolder.SetResult();
                ScopedWorkloadTokenEndpoint.AssertExactlyScoped(
                    await holderTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken),
                    "holder",
                    EventStoreWorkloadOperations.DomainServiceProcess);
                return;
            }

            Task<string?> pending = issuer.IssueAsync(
                new WorkloadAssertionRequest("sample", EventStoreWorkloadOperations.DomainServiceProcess),
                callerCts.Token).AsTask();
            await stageEntered.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            await callerCts.CancelAsync();
            _ = await Should.ThrowAsync<OperationCanceledException>(
                () => pending.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        }
        finally
        {
            await pipe.Writer.CompleteAsync();
        }
    }

    /// <summary>
    /// Happy-path issuance completing within the single overall budget succeeds and caches discovery, signing keys,
    /// and client-credentials tokens properly.
    /// </summary>
    [Fact]
    public async Task HappyPath_WithinOverallBudget_SucceedsAndCachesDiscoveryKeysAndTokens()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        string jwksJson = CreateJwksJson();

        using var handler = new StagedAuthorityTestHandler((request, _) =>
        {
            string path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/.well-known/openid-configuration", StringComparison.Ordinal))
            {
                clock.Advance(TimeSpan.FromSeconds(2));
                return Task.FromResult(StagedAuthorityTestHandler.JsonOk(DiscoveryJson(includeJwks: true)));
            }

            if (path.EndsWith("/jwks", StringComparison.Ordinal))
            {
                clock.Advance(TimeSpan.FromSeconds(2));
                return Task.FromResult(StagedAuthorityTestHandler.JsonOk(jwksJson));
            }

            clock.Advance(TimeSpan.FromSeconds(2));
            return Task.FromResult(TokenJsonResponse(clock.GetUtcNow(), "sample", EventStoreWorkloadOperations.DomainServiceProcess));
        });

        await using ServiceProvider services = BuildClientCredentialsProvider(
            handler,
            clock,
            authorityTimeout: TimeSpan.FromSeconds(10),
            explicitTokenEndpoint: null);
        IWorkloadAssertionIssuer issuer = services.GetRequiredService<IWorkloadAssertionIssuer>();
        var request = new WorkloadAssertionRequest("sample", EventStoreWorkloadOperations.DomainServiceProcess);

        string? first = await issuer.IssueAsync(request, TestContext.Current.CancellationToken);
        string? second = await issuer.IssueAsync(request, TestContext.Current.CancellationToken);

        ScopedWorkloadTokenEndpoint.AssertExactlyScoped(first, "sample", EventStoreWorkloadOperations.DomainServiceProcess);
        second.ShouldBe(first);
        handler.DiscoveryCalls.ShouldBe(1);
        handler.JwksCalls.ShouldBe(1);
        handler.TokenCalls.ShouldBe(1);
    }

    /// <summary>
    /// Bounded metadata retrieval rejects insecure HTTP JWKS endpoints when HTTPS metadata is required and rejects
    /// oversized streaming discovery responses without exhausting memory.
    /// </summary>
    /// <param name="scenario">The malformed metadata scenario.</param>
    [Theory]
    [InlineData("http-jwks")]
    [InlineData("oversized-discovery")]
    public async Task BoundedMetadataRetriever_RejectsInsecureJwksOrOversizedMetadata(string scenario)
    {
        SyntheticOversizedTokenStream? oversized = null;
        using var handler = new StagedAuthorityTestHandler((request, _) =>
        {
            string path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/.well-known/openid-configuration", StringComparison.Ordinal))
            {
                if (scenario == "oversized-discovery")
                {
                    oversized = new SyntheticOversizedTokenStream();
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(oversized) });
                }

                string insecureDiscovery = JsonSerializer.Serialize(new Dictionary<string, string>
                {
                    ["issuer"] = Authority,
                    ["token_endpoint"] = TokenEndpoint,
                    ["jwks_uri"] = "http://identity.example.test/jwks",
                });
                return Task.FromResult(StagedAuthorityTestHandler.JsonOk(insecureDiscovery));
            }

            return Task.FromResult(TokenJsonResponse(DateTimeOffset.UtcNow, "sample", EventStoreWorkloadOperations.DomainServiceProcess));
        });

        await using ServiceProvider services = BuildClientCredentialsProvider(
            handler,
            timeProvider: null,
            authorityTimeout: TimeSpan.FromSeconds(5),
            explicitTokenEndpoint: null);
        IWorkloadAssertionIssuer issuer = services.GetRequiredService<IWorkloadAssertionIssuer>();

        string? assertion = await issuer.IssueAsync(
            new WorkloadAssertionRequest("sample", EventStoreWorkloadOperations.DomainServiceProcess),
            TestContext.Current.CancellationToken);

        assertion.ShouldBeNull();
        handler.TokenCalls.ShouldBe(0);
        if (scenario == "oversized-discovery")
        {
            oversized.ShouldNotBeNull();
            oversized.BytesRead.ShouldBeLessThanOrEqualTo(BoundedHttpDocumentRetriever.DefaultMaximumResponseBytes + 1);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (File.Exists(_certificatePath))
        {
            File.Delete(_certificatePath);
        }
    }

    private static ServiceProvider BuildClientCredentialsProvider(
        HttpMessageHandler handler,
        TimeProvider? timeProvider,
        TimeSpan authorityTimeout,
        string? explicitTokenEndpoint)
    {
        var settings = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["Authentication:JwtBearer:Authority"] = Authority,
            ["Authentication:JwtBearer:Issuer"] = Authority,
            ["Authentication:JwtBearer:Audience"] = "hexalith-eventstore",
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "RS256",
            ["Authentication:JwtBearer:RequireHttpsMetadata"] = "true",
            ["Authentication:WorkloadIssuer:ClientId"] = "eventstore",
            ["Authentication:WorkloadIssuer:ClientSecret"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)),
            ["Authentication:WorkloadIssuer:TokenEndpoint"] = explicitTokenEndpoint,
        };

        var services = new ServiceCollection();
        _ = services.AddLogging();
        if (timeProvider is not null)
        {
            _ = services.AddSingleton(new WorkloadSecurityClock(timeProvider));
        }

        _ = services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        IHostEnvironment environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(Environments.Production);
        _ = services.AddSingleton(environment);
        _ = services.AddEventStoreWorkloadAssertionIssuer(static options => options.Workload ??= "eventstore");
        _ = services.AddHttpClient(JwtWorkloadAssertionIssuer.HttpClientName)
            .ConfigureHttpClient(client => client.Timeout = authorityTimeout)
            .ConfigurePrimaryHttpMessageHandler(() => handler);
        return services.BuildServiceProvider();
    }

    private JwtWorkloadAssertionIssuer CreateClientCredentialsIssuer(
        Func<HttpClient> clientFactory,
        TimeProvider timeProvider,
        string? explicitTokenEndpoint)
    {
        IHttpClientFactory factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(JwtWorkloadAssertionIssuer.HttpClientName).Returns(_ => clientFactory());
        IOptionsMonitor<JwtBearerAuthenticationOptions> contracts = Substitute.For<IOptionsMonitor<JwtBearerAuthenticationOptions>>();
        contracts.Get(EventStoreWorkloadAuthenticationDefaults.JwtContractOptionsName).Returns(new JwtBearerAuthenticationOptions
        {
            Authority = Authority,
            Issuer = Authority,
            Audience = "hexalith-eventstore",
            AllowedAlgorithms = ["RS256"],
            RequireHttpsMetadata = true,
        });
        IOptionsMonitor<WorkloadAssertionIssuerOptions> issuers = Substitute.For<IOptionsMonitor<WorkloadAssertionIssuerOptions>>();
        issuers.CurrentValue.Returns(new WorkloadAssertionIssuerOptions
        {
            Workload = "eventstore",
            ClientId = "eventstore",
            ClientSecret = _clientSecret,
            TokenEndpoint = explicitTokenEndpoint,
        });
        IHostEnvironment environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(Environments.Production);
        return new JwtWorkloadAssertionIssuer(
            contracts,
            issuers,
            environment,
            factory,
            new WorkloadSecurityClock(timeProvider),
            NullLogger<JwtWorkloadAssertionIssuer>.Instance);
    }

    private JwtWorkloadAssertionIssuer CreateBoundIssuer(
        Func<string, HttpClient> clientFactory,
        TimeProvider timeProvider,
        string? explicitTokenEndpoint)
        => CreateBoundIssuer(clientFactory, new WorkloadSecurityClock(timeProvider), explicitTokenEndpoint);

    private JwtWorkloadAssertionIssuer CreateBoundIssuer(
        Func<string, HttpClient> clientFactory,
        WorkloadSecurityClock clock,
        string? explicitTokenEndpoint)
    {
        IHttpClientFactory factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(JwtWorkloadAssertionIssuer.HttpClientName).Returns(call => clientFactory(call.Arg<string>()));
        IOptionsMonitor<JwtBearerAuthenticationOptions> contracts = Substitute.For<IOptionsMonitor<JwtBearerAuthenticationOptions>>();
        contracts.Get(EventStoreWorkloadAuthenticationDefaults.JwtContractOptionsName).Returns(new JwtBearerAuthenticationOptions
        {
            Authority = Authority,
            Issuer = Authority,
            Audience = "eventstore",
            AllowedAlgorithms = ["RS256"],
            RequireHttpsMetadata = true,
        });
        IOptionsMonitor<WorkloadAssertionIssuerOptions> issuers = Substitute.For<IOptionsMonitor<WorkloadAssertionIssuerOptions>>();
        issuers.CurrentValue.Returns(new WorkloadAssertionIssuerOptions
        {
            Workload = "timesheets",
            ClientId = "synthetic-client",
            ClientSecret = _clientSecret,
            TokenEndpoint = explicitTokenEndpoint,
            EnableResourceBindingRequests = true,
        });
        IHostEnvironment environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(Environments.Production);
        return new JwtWorkloadAssertionIssuer(
            contracts,
            issuers,
            environment,
            factory,
            clock,
            NullLogger<JwtWorkloadAssertionIssuer>.Instance);
    }

    private WorkloadBindingAuthority CreateBindingAuthority(TimeProvider timeProvider)
    {
        var options = new WorkloadAuthorityOptions
        {
            Enabled = true,
            NonconformingDevelopmentFixture = true,
            Issuer = Authority,
            KeyId = "deadline-test-key",
            SigningCertificatePath = _certificatePath,
            Grants =
            [
                new WorkloadAuthorityGrant
                {
                    GrantId = "deadline-grant",
                    Revision = 1,
                    ClientId = "synthetic-client",
                    Workload = "timesheets",
                    Audience = "eventstore",
                    ClientSecretSha256 = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(_clientSecret))),
                    NotBefore = DateTimeOffset.UtcNow.AddMinutes(-5),
                    ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(30),
                    Operations = ["gateway:query"],
                    Bindings = new Dictionary<string, string[]>(StringComparer.Ordinal)
                    {
                        [EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] = ["synthetic-tenant"],
                        [EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType] = ["timesheets"],
                    },
                },
            ],
        };
        IOptionsMonitor<WorkloadAuthorityOptions> monitor = Substitute.For<IOptionsMonitor<WorkloadAuthorityOptions>>();
        monitor.CurrentValue.Returns(options);
        IHostEnvironment devEnvironment = Substitute.For<IHostEnvironment>();
        devEnvironment.EnvironmentName.Returns(Environments.Development);
        return new WorkloadBindingAuthority(monitor, devEnvironment, timeProvider);
    }

    private static WorkloadAssertionRequest CreateBoundRequest()
        => new(
            "eventstore",
            "gateway:query",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] = "synthetic-tenant",
                [EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType] = "timesheets",
            });

    private static async Task<HttpResponseMessage> IssueBoundTokenResponseAsync(
        WorkloadBindingAuthority bindingAuthority,
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        string form = await request.Content!.ReadAsStringAsync(cancellationToken);
        Dictionary<string, string> fields = form.Split('&')
            .Select(static pair => pair.Split('=', 2))
            .ToDictionary(
                static pair => Uri.UnescapeDataString(pair[0].Replace('+', ' ')),
                static pair => Uri.UnescapeDataString(pair[1].Replace('+', ' ')),
                StringComparer.Ordinal);
        WorkloadAuthorizationDetails details = WorkloadAuthorizationDetails.Decode(fields["authorization_details"])!;
        string? token = bindingAuthority.Issue(fields["client_id"], fields["client_secret"], fields["scope"], details);
        return StagedAuthorityTestHandler.JsonOk(JsonSerializer.Serialize(new { access_token = token, expires_in = 120 }));
    }

    private static string DiscoveryJson(bool includeJwks = true)
    {
        var payload = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["issuer"] = Authority,
            ["token_endpoint"] = TokenEndpoint,
        };
        if (includeJwks)
        {
            payload["jwks_uri"] = JwksEndpoint;
        }

        return JsonSerializer.Serialize(payload);
    }

    private string CreateJwksJson()
    {
        WorkloadBindingAuthority authority = CreateBindingAuthority(TimeProvider.System);
        return JsonSerializer.Serialize(authority.GetPublicKeys());
    }

    private static HttpResponseMessage TokenJsonResponse(DateTimeOffset now, string audience, string operation)
    {
        string token = ScopedWorkloadTokenEndpoint.UnsignedToken([audience], operation, now.UtcDateTime, TimeSpan.FromSeconds(120));
        return StagedAuthorityTestHandler.JsonOk(JsonSerializer.Serialize(new { access_token = token, expires_in = 120 }));
    }
}
