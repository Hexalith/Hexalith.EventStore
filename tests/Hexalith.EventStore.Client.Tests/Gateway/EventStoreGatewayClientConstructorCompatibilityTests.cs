using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Registration;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.Testing.Http;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Client.Tests.Gateway;

/// <summary>
/// Regression tests ensuring <see cref="EventStoreGatewayClient"/> preserves the published
/// three-argument CLR constructor alongside the four-argument constructor for source, binary,
/// and dependency-injection consumers.
/// </summary>
public sealed class EventStoreGatewayClientConstructorCompatibilityTests
{
    private const string Tenant = "tenant-a";
    private const string Domain = "orders";
    private const string AggregateId = "order-1";

    /// <summary>
    /// Verifies that the exact published three-argument public CLR constructor signature exists
    /// and is invocable with both null and non-null workload assertions.
    /// </summary>
    [Fact]
    public async Task PublishedThreeArgumentClrConstructorExistsAndIsInvocable()
    {
        ConstructorInfo? constructor = typeof(EventStoreGatewayClient).GetConstructor(
            BindingFlags.Public | BindingFlags.Instance,
            binder: null,
            [
                typeof(HttpClient),
                typeof(IOptions<EventStoreGatewayClientOptions>),
                typeof(IEventStoreGatewayWorkloadAssertionSource),
            ],
            modifiers: null);

        constructor.ShouldNotBeNull();
        constructor.IsPublic.ShouldBeTrue();

        CancellationToken ct = TestContext.Current.CancellationToken;
        var streamRequest = new StreamReadRequest(Tenant, Domain, AggregateId);

        // Invoke with null workloadAssertions (mirrors compiled 2-arg or 3-arg null callers).
        HttpRequestMessage? plainRequest = null;
        using HttpClient plainHttp = CreateStreamHttpClient(req => plainRequest = req);
        plainHttp.MaxResponseContentBufferSize = 10_000_000;
        IOptions<EventStoreGatewayClientOptions> options = Options.Create(new EventStoreGatewayClientOptions
        {
            MaxStreamReadResponseBytes = 4096,
        });

        object nullAssertionInstance = constructor.Invoke([plainHttp, options, null]);
        EventStoreGatewayClient nullAssertionClient = nullAssertionInstance.ShouldBeOfType<EventStoreGatewayClient>();
        plainHttp.MaxResponseContentBufferSize.ShouldBe(4096);

        StreamReadPage plainPage = await nullAssertionClient.ReadStreamAsync(streamRequest, ct);
        plainPage.AggregateId.ShouldBe(AggregateId);
        plainRequest.ShouldNotBeNull();
        plainRequest.Headers.Contains("X-Hexalith-Workload-Assertion").ShouldBeFalse();
        plainRequest.Headers.Contains("X-Hexalith-Bound-Stream-Read-Proof").ShouldBeFalse();

        _ = await Should.ThrowAsync<InvalidOperationException>(
            () => nullAssertionClient.ReadWorkloadStreamAsync(streamRequest, ct));

        // Invoke with non-null workloadAssertions (mirrors compiled 3-arg workload callers).
        IEventStoreGatewayWorkloadAssertionSource assertions = CreateAssertionSource("legacy-assertion");
        HttpRequestMessage? workloadRequest = null;
        using HttpClient workloadHttp = CreateStreamHttpClient(req => workloadRequest = req);

        object workloadInstance = constructor.Invoke([workloadHttp, options, assertions]);
        EventStoreGatewayClient workloadClient = workloadInstance.ShouldBeOfType<EventStoreGatewayClient>();

        StreamReadPage workloadPage = await workloadClient.ReadWorkloadStreamAsync(streamRequest, ct);
        workloadPage.AggregateId.ShouldBe(AggregateId);
        workloadRequest.ShouldNotBeNull();
        workloadRequest.Headers.GetValues("X-Hexalith-Workload-Assertion").ShouldBe(["legacy-assertion"]);
        workloadRequest.Headers.Contains("X-Hexalith-Bound-Stream-Read-Proof").ShouldBeFalse();
    }

    /// <summary>
    /// Verifies that the four-argument public CLR constructor exists, carries
    /// <see cref="ActivatorUtilitiesConstructorAttribute"/>, defaults both optional dependencies
    /// to <see langword="null"/>, and forwards both workload assertions and stream read proofs.
    /// </summary>
    [Fact]
    public async Task FourArgumentClrConstructorExistsAndIsInvocable()
    {
        ConstructorInfo? constructor = typeof(EventStoreGatewayClient).GetConstructor(
            BindingFlags.Public | BindingFlags.Instance,
            binder: null,
            [
                typeof(HttpClient),
                typeof(IOptions<EventStoreGatewayClientOptions>),
                typeof(IEventStoreGatewayWorkloadAssertionSource),
                typeof(IEventStoreGatewayStreamReadProofSource),
            ],
            modifiers: null);

        constructor.ShouldNotBeNull();
        constructor.IsPublic.ShouldBeTrue();
        constructor.GetCustomAttribute<ActivatorUtilitiesConstructorAttribute>().ShouldNotBeNull();

        ParameterInfo[] parameters = constructor.GetParameters();
        parameters[2].HasDefaultValue.ShouldBeTrue();
        parameters[2].DefaultValue.ShouldBeNull();
        parameters[3].HasDefaultValue.ShouldBeTrue();
        parameters[3].DefaultValue.ShouldBeNull();

        CancellationToken ct = TestContext.Current.CancellationToken;
        var streamRequest = new StreamReadRequest(Tenant, Domain, AggregateId);
        IEventStoreGatewayWorkloadAssertionSource assertions = CreateAssertionSource("four-arg-assertion");
        IEventStoreGatewayStreamReadProofSource proofs = CreateProofSource("four-arg-proof");
        HttpRequestMessage? captured = null;
        using HttpClient http = CreateStreamHttpClient(req => captured = req);
        IOptions<EventStoreGatewayClientOptions> options = Options.Create(new EventStoreGatewayClientOptions());

        object instance = constructor.Invoke([http, options, assertions, proofs]);
        EventStoreGatewayClient client = instance.ShouldBeOfType<EventStoreGatewayClient>();

        StreamReadPage page = await client.ReadWorkloadStreamAsync(streamRequest, ct);
        page.AggregateId.ShouldBe(AggregateId);
        captured.ShouldNotBeNull();
        captured.Headers.GetValues("X-Hexalith-Workload-Assertion").ShouldBe(["four-arg-assertion"]);
        captured.Headers.GetValues("X-Hexalith-Bound-Stream-Read-Proof").ShouldBe(["four-arg-proof"]);
    }

    /// <summary>
    /// Verifies that 2-argument, 3-argument, and 4-argument positional and named source calls
    /// compile without overload ambiguity and wire optional dependencies accurately.
    /// </summary>
    [Fact]
    public async Task SourceCallsWithPositionalAndNamedArgumentsCompileAndBehaveCorrectly()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var streamRequest = new StreamReadRequest(Tenant, Domain, AggregateId);
        IOptions<EventStoreGatewayClientOptions> options = Options.Create(new EventStoreGatewayClientOptions());

        // 2-arg positional
        using HttpClient http2 = CreateStreamHttpClient(_ => { });
        var twoArg = new EventStoreGatewayClient(http2, options);
        (await twoArg.ReadStreamAsync(streamRequest, ct)).AggregateId.ShouldBe(AggregateId);

        // 3-arg positional with explicit null
        using HttpClient http3Null = CreateStreamHttpClient(_ => { });
        var threeArgNull = new EventStoreGatewayClient(http3Null, options, null);
        (await threeArgNull.ReadStreamAsync(streamRequest, ct)).AggregateId.ShouldBe(AggregateId);

        // 3-arg positional with assertions
        IEventStoreGatewayWorkloadAssertionSource assertions3 = CreateAssertionSource("pos-3-assertion");
        HttpRequestMessage? captured3 = null;
        using HttpClient http3 = CreateStreamHttpClient(req => captured3 = req);
        var threeArg = new EventStoreGatewayClient(http3, options, assertions3);
        (await threeArg.ReadWorkloadStreamAsync(streamRequest, ct)).AggregateId.ShouldBe(AggregateId);
        captured3.ShouldNotBeNull();
        captured3.Headers.GetValues("X-Hexalith-Workload-Assertion").ShouldBe(["pos-3-assertion"]);
        captured3.Headers.Contains("X-Hexalith-Bound-Stream-Read-Proof").ShouldBeFalse();

        // 3-arg named workloadAssertions
        IEventStoreGatewayWorkloadAssertionSource assertionsNamed = CreateAssertionSource("named-3-assertion");
        HttpRequestMessage? capturedNamedAssertions = null;
        using HttpClient http3NamedAssertions = CreateStreamHttpClient(req => capturedNamedAssertions = req);
        var threeArgNamedAssertions = new EventStoreGatewayClient(http3NamedAssertions, options, workloadAssertions: assertionsNamed);
        (await threeArgNamedAssertions.ReadWorkloadStreamAsync(streamRequest, ct)).AggregateId.ShouldBe(AggregateId);
        capturedNamedAssertions.ShouldNotBeNull();
        capturedNamedAssertions.Headers.GetValues("X-Hexalith-Workload-Assertion").ShouldBe(["named-3-assertion"]);
        capturedNamedAssertions.Headers.Contains("X-Hexalith-Bound-Stream-Read-Proof").ShouldBeFalse();

        // 3-arg named streamReadProofs (omitting workloadAssertions)
        IEventStoreGatewayStreamReadProofSource proofsOnly = CreateProofSource("named-proof-only");
        using HttpClient http3NamedProofs = CreateStreamHttpClient(_ => throw new InvalidOperationException("Unexpected transport"));
        var threeArgNamedProofs = new EventStoreGatewayClient(http3NamedProofs, options, streamReadProofs: proofsOnly);
        _ = await Should.ThrowAsync<InvalidOperationException>(() => threeArgNamedProofs.ReadWorkloadStreamAsync(streamRequest, ct));
        _ = await proofsOnly.Received(1).IssueAsync(streamRequest, ct);

        // 4-arg positional
        IEventStoreGatewayWorkloadAssertionSource assertions4 = CreateAssertionSource("pos-4-assertion");
        IEventStoreGatewayStreamReadProofSource proofs4 = CreateProofSource("pos-4-proof");
        HttpRequestMessage? captured4 = null;
        using HttpClient http4 = CreateStreamHttpClient(req => captured4 = req);
        var fourArg = new EventStoreGatewayClient(http4, options, assertions4, proofs4);
        (await fourArg.ReadWorkloadStreamAsync(streamRequest, ct)).AggregateId.ShouldBe(AggregateId);
        captured4.ShouldNotBeNull();
        captured4.Headers.GetValues("X-Hexalith-Workload-Assertion").ShouldBe(["pos-4-assertion"]);
        captured4.Headers.GetValues("X-Hexalith-Bound-Stream-Read-Proof").ShouldBe(["pos-4-proof"]);

        // 4-arg named
        IEventStoreGatewayWorkloadAssertionSource assertions4Named = CreateAssertionSource("named-4-assertion");
        IEventStoreGatewayStreamReadProofSource proofs4Named = CreateProofSource("named-4-proof");
        HttpRequestMessage? captured4Named = null;
        using HttpClient http4Named = CreateStreamHttpClient(req => captured4Named = req);
        var fourArgNamed = new EventStoreGatewayClient(
            http4Named,
            options,
            workloadAssertions: assertions4Named,
            streamReadProofs: proofs4Named);
        (await fourArgNamed.ReadWorkloadStreamAsync(streamRequest, ct)).AggregateId.ShouldBe(AggregateId);
        captured4Named.ShouldNotBeNull();
        captured4Named.Headers.GetValues("X-Hexalith-Workload-Assertion").ShouldBe(["named-4-assertion"]);
        captured4Named.Headers.GetValues("X-Hexalith-Bound-Stream-Read-Proof").ShouldBe(["named-4-proof"]);
    }

    /// <summary>
    /// Verifies that <see cref="EventStoreServiceCollectionExtensions.AddEventStoreGatewayClient"/>
    /// resolves <see cref="EventStoreGatewayClient"/> across all four optional dependency combinations.
    /// </summary>
    /// <param name="registerAssertions">Whether <see cref="IEventStoreGatewayWorkloadAssertionSource"/> is registered.</param>
    /// <param name="registerProofs">Whether <see cref="IEventStoreGatewayStreamReadProofSource"/> is registered.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task AddEventStoreGatewayClientResolvesAllOptionalDependencyCombinations(
        bool registerAssertions,
        bool registerProofs)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        HttpRequestMessage? captured = null;
        using var handler = new MockHttpMessageHandler(req =>
        {
            captured = req;
            return CreateStreamResponse();
        });

        var services = new ServiceCollection();
        _ = services
            .AddEventStoreGatewayClient(options => options.BaseAddress = new Uri("https://eventstore.test/"))
            .ConfigurePrimaryHttpMessageHandler(() => handler);

        IEventStoreGatewayWorkloadAssertionSource? assertions = null;
        if (registerAssertions)
        {
            assertions = CreateAssertionSource("di-assertion");
            _ = services.AddSingleton(assertions);
        }

        IEventStoreGatewayStreamReadProofSource? proofs = null;
        if (registerProofs)
        {
            proofs = CreateProofSource("di-proof");
            _ = services.AddSingleton(proofs);
        }

        using ServiceProvider provider = services.BuildServiceProvider();
        IEventStoreGatewayClient resolved = provider.GetRequiredService<IEventStoreGatewayClient>();
        _ = resolved.ShouldBeOfType<EventStoreGatewayClient>();

        await AssertClientDependencyWiringAsync(resolved, registerAssertions, registerProofs, proofs, () => captured, ct);
    }

    /// <summary>
    /// Verifies that <see cref="ActivatorUtilities.CreateInstance{T}"/> and direct
    /// <see cref="IServiceProvider"/> constructor selection both resolve
    /// <see cref="EventStoreGatewayClient"/> across all four optional dependency combinations.
    /// </summary>
    /// <param name="registerAssertions">Whether <see cref="IEventStoreGatewayWorkloadAssertionSource"/> is registered.</param>
    /// <param name="registerProofs">Whether <see cref="IEventStoreGatewayStreamReadProofSource"/> is registered.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task ActivatorUtilitiesAndDirectServiceProviderResolveAllOptionalDependencyCombinations(
        bool registerAssertions,
        bool registerProofs)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;

        // ActivatorUtilities.CreateInstance<EventStoreGatewayClient>(provider, httpClient)
        {
            HttpRequestMessage? captured = null;
            using HttpClient http = CreateStreamHttpClient(req => captured = req);
            var services = new ServiceCollection();
            _ = services.AddOptions<EventStoreGatewayClientOptions>();

            if (registerAssertions)
            {
                _ = services.AddSingleton(CreateAssertionSource("di-assertion"));
            }

            IEventStoreGatewayStreamReadProofSource? proofs = null;
            if (registerProofs)
            {
                proofs = CreateProofSource("di-proof");
                _ = services.AddSingleton(proofs);
            }

            using ServiceProvider provider = services.BuildServiceProvider();
            EventStoreGatewayClient client = ActivatorUtilities.CreateInstance<EventStoreGatewayClient>(provider, http);
            await AssertClientDependencyWiringAsync(client, registerAssertions, registerProofs, proofs, () => captured, ct);
        }

        // Direct ServiceProvider resolution (services.AddTransient<EventStoreGatewayClient>())
        {
            HttpRequestMessage? captured = null;
            using HttpClient http = CreateStreamHttpClient(req => captured = req);
            var services = new ServiceCollection();
            _ = services.AddOptions<EventStoreGatewayClientOptions>();
            _ = services.AddSingleton(http);
            _ = services.AddTransient<EventStoreGatewayClient>();

            if (registerAssertions)
            {
                _ = services.AddSingleton(CreateAssertionSource("di-assertion"));
            }

            IEventStoreGatewayStreamReadProofSource? proofs = null;
            if (registerProofs)
            {
                proofs = CreateProofSource("di-proof");
                _ = services.AddSingleton(proofs);
            }

            using ServiceProvider provider = services.BuildServiceProvider();
            EventStoreGatewayClient client = provider.GetRequiredService<EventStoreGatewayClient>();
            await AssertClientDependencyWiringAsync(client, registerAssertions, registerProofs, proofs, () => captured, ct);
        }
    }

    private static async Task AssertClientDependencyWiringAsync(
        IEventStoreGatewayClient client,
        bool registerAssertions,
        bool registerProofs,
        IEventStoreGatewayStreamReadProofSource? proofs,
        Func<HttpRequestMessage?> getCaptured,
        CancellationToken cancellationToken)
    {
        var streamRequest = new StreamReadRequest(Tenant, Domain, AggregateId);

        if (registerAssertions)
        {
            StreamReadPage page = await client.ReadWorkloadStreamAsync(streamRequest, cancellationToken);
            page.AggregateId.ShouldBe(AggregateId);

            HttpRequestMessage captured = getCaptured().ShouldNotBeNull();
            captured.Headers.GetValues("X-Hexalith-Workload-Assertion").ShouldBe(["di-assertion"]);
            if (registerProofs)
            {
                captured.Headers.GetValues("X-Hexalith-Bound-Stream-Read-Proof").ShouldBe(["di-proof"]);
                _ = await proofs!.Received(1).IssueAsync(streamRequest, cancellationToken);
            }
            else
            {
                captured.Headers.Contains("X-Hexalith-Bound-Stream-Read-Proof").ShouldBeFalse();
            }
        }
        else
        {
            _ = await Should.ThrowAsync<InvalidOperationException>(
                () => client.ReadWorkloadStreamAsync(streamRequest, cancellationToken));
            getCaptured().ShouldBeNull();

            if (registerProofs)
            {
                _ = await proofs!.Received(1).IssueAsync(streamRequest, cancellationToken);
            }

            StreamReadPage plainPage = await client.ReadStreamAsync(streamRequest, cancellationToken);
            plainPage.AggregateId.ShouldBe(AggregateId);
            HttpRequestMessage captured = getCaptured().ShouldNotBeNull();
            captured.Headers.Contains("X-Hexalith-Workload-Assertion").ShouldBeFalse();
            captured.Headers.Contains("X-Hexalith-Bound-Stream-Read-Proof").ShouldBeFalse();
        }
    }

    private static IEventStoreGatewayWorkloadAssertionSource CreateAssertionSource(string assertion)
    {
        IEventStoreGatewayWorkloadAssertionSource source = Substitute.For<IEventStoreGatewayWorkloadAssertionSource>();
        _ = source.IssueAsync(
                EventStoreGatewayWorkloadOperations.StreamRead,
                Tenant,
                Domain,
                Arg.Any<CancellationToken>())
            .Returns(new ValueTask<string?>(assertion));
        return source;
    }

    private static IEventStoreGatewayStreamReadProofSource CreateProofSource(string proof)
    {
        IEventStoreGatewayStreamReadProofSource source = Substitute.For<IEventStoreGatewayStreamReadProofSource>();
        _ = source.IssueAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<string?>(proof));
        return source;
    }

    private static HttpClient CreateStreamHttpClient(Action<HttpRequestMessage> onRequest)
    {
        var handler = new MockHttpMessageHandler(req =>
        {
            onRequest(req);
            return CreateStreamResponse();
        });
        return new HttpClient(handler) { BaseAddress = new Uri("https://eventstore.test/") };
    }

    private static HttpResponseMessage CreateStreamResponse()
    {
        string json = JsonSerializer.Serialize(
            new StreamReadPage(
                Tenant,
                Domain,
                AggregateId,
                [],
                new StreamReadMetadata(0, null, null, 0, 0, false, null)),
            EventStoreGatewayClient.JsonOptions);
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
    }
}
