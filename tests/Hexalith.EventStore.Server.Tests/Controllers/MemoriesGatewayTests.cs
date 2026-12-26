using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;

using Hexalith.EventStore.Authentication;
using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.Server.Tests.Fakes;
using Hexalith.EventStore.Server.Tests.TestUtilities;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.Validation;

using Hexalith.EventStore.Server.Pipeline;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Controllers;

/// <summary>Exercises the two Memories routes through workload authentication and the real gateway controllers.</summary>
public sealed class MemoriesGatewayTests
{
    private const string Caller = "memories";
    private const string Tenant = "tenant-a";
    private const string Domains = "memories-cases,memories-memory-units,memories-tenants";
    private const string MessageId = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
    private const string ReadPath = "/api/v1/streams/read/workload";
    private const string CommandPath = "/api/v1/commands/bound/workload";
    private readonly IRequestDispatcher _mediator = Substitute.For<IRequestDispatcher>();
    private readonly IActorProxyFactory _proxies = Substitute.For<IActorProxyFactory>();

    /// <summary>One key authorizes separately signed commands and full native reads for each allowed domain.</summary>
    [Theory]
    [InlineData("memories-cases")]
    [InlineData("memories-memory-units")]
    [InlineData("memories-tenants")]
    public async Task SharedRegistrationReturnsNativePayloadAndAcceptsBoundCommandAsync(string domain)
    {
        using RSA key = RSA.Create(2048);
        await using WebApplication app = await StartGatewayAsync(key);
        using HttpClient client = app.GetTestClient();
        var envelope = ArrangeNativeStream(domain);
        _mediator.SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>()).Returns(new SubmitCommandResult("correlation-1"));

        string signingKey = Convert.ToBase64String(key.ExportPkcs8PrivateKey());
        var read = new StreamReadRequest(Tenant, domain, envelope.AggregateId) { RequireNativeProof = true };
        var command = Command(domain);
        string readProof = BoundStreamReadProof.Issue(read, Caller, signingKey, DateTimeOffset.UtcNow);
        string commandProof = BoundWorkloadCommandProof.Issue(command, Caller, signingKey, DateTimeOffset.UtcNow);

        using var rejected = await PostAsync(client, CommandPath, command, readProof);
        rejected.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        _mediator.ReceivedCalls().ShouldBeEmpty();
        using var accepted = await PostAsync(client, CommandPath, command, commandProof);
        accepted.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await _mediator.Received(1).SendAsync(Arg.Is<SubmitCommand>(c => c.Domain == domain && c.Tenant == Tenant
            && c.UserId == command.PrincipalId), Arg.Any<CancellationToken>());

        using var wrongPurpose = await PostAsync(client, ReadPath, read, commandProof);
        wrongPurpose.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        _proxies.ReceivedCalls().ShouldBeEmpty();
        using var response = await PostAsync(client, ReadPath, read, readProof);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var page = await response.Content.ReadFromJsonAsync<StreamReadPage>(TestContext.Current.CancellationToken);
        page.ShouldNotBeNull().Metadata.NativeProof.ShouldBe(SourceProofCodec.ToNative(
            SourceProofCodec.Extend(SourceProofCodec.CreateSeed(envelope.Identity, MessageId), envelope)));
        page.Events.Single().Payload.ShouldBe(envelope.Payload);
        page.Events.Single().NativeEventDigest.ShouldBe(SourceProofCodec.ComputeEventHash(envelope));
    }

    /// <summary>Requires an independent proof even when the assertion already binds the target.</summary>
    [Theory]
    [InlineData("missing", HttpStatusCode.Forbidden)]
    [InlineData("bound-jwt-only", HttpStatusCode.Forbidden)]
    [InlineData("bound-jwt-conflicting-tenant", HttpStatusCode.Forbidden)]
    [InlineData("bound-jwt-conflicting-domain", HttpStatusCode.Forbidden)]
    [InlineData("bound-jwt-additional", HttpStatusCode.Forbidden)]
    [InlineData("bound-jwt-partial", HttpStatusCode.Forbidden)]
    [InlineData("bound-jwt-malformed-proof", HttpStatusCode.Forbidden)]
    [InlineData("bound-jwt-expired-proof", HttpStatusCode.Forbidden)]
    [InlineData("future-proof", HttpStatusCode.Forbidden)]
    [InlineData("wrong-proof-caller", HttpStatusCode.Forbidden)]
    [InlineData("wrong-aggregate", HttpStatusCode.Forbidden)]
    [InlineData("changed-domain", HttpStatusCode.Forbidden)]
    [InlineData("missing-assertion", HttpStatusCode.Unauthorized)]
    [InlineData("missing-channel", HttpStatusCode.Unauthorized)]
    [InlineData("wrong-operation", HttpStatusCode.Forbidden)]
    [InlineData("memories-domain-service", HttpStatusCode.Unauthorized)]
    [InlineData("memories-access-telemetry", HttpStatusCode.Unauthorized)]
    [InlineData("memories-access-telemetry-clock", HttpStatusCode.Unauthorized)]
    [InlineData("bound-jwt-and-proof", HttpStatusCode.OK)]
    [InlineData("wrong-verb", HttpStatusCode.MethodNotAllowed)]
    [InlineData("wrong-tenant-header", HttpStatusCode.Forbidden)]
    [InlineData("bound-jwt-invalid-proof", HttpStatusCode.Forbidden)]
    [InlineData("wrong-key", HttpStatusCode.Forbidden)]
    [InlineData("wrong-domain", HttpStatusCode.Forbidden)]
    [InlineData("wrong-tenant", HttpStatusCode.Forbidden)]
    [InlineData("wrong-scope", HttpStatusCode.Forbidden)]
    [InlineData("wrong-caller", HttpStatusCode.Unauthorized)]
    [InlineData("wrong-audience", HttpStatusCode.Unauthorized)]
    public async Task ReadChecksWorkloadAndProofBeforeActorAsync(string scenario, HttpStatusCode expected)
    {
        using RSA key = RSA.Create(2048);
        await using WebApplication app = await StartGatewayAsync(key);
        using HttpClient client = app.GetTestClient();
        ArgumentNullException.ThrowIfNull(scenario);
        var envelope = ArrangeNativeStream("memories-cases");
        var read = new StreamReadRequest(Tenant, scenario == "wrong-domain" ? "memories-extra" : envelope.Domain,
            envelope.AggregateId) { RequireNativeProof = true };
        string? proof = null;
        if (scenario is not ("missing" or "bound-jwt-only"))
        {
            using RSA? foreignKey = scenario is "wrong-key" or "bound-jwt-invalid-proof" ? RSA.Create(2048) : null;
            DateTimeOffset issued = scenario switch
            {
                "bound-jwt-expired-proof" => DateTimeOffset.UtcNow.AddMinutes(-1),
                "future-proof" => DateTimeOffset.UtcNow.AddMinutes(1),
                _ => DateTimeOffset.UtcNow,
            };
            proof = scenario == "bound-jwt-malformed-proof" ? "malformed"
                : BoundStreamReadProof.Issue(read, scenario == "wrong-proof-caller" ? "other" : Caller,
                    Convert.ToBase64String((foreignKey ?? key).ExportPkcs8PrivateKey()), issued);
        }

        if (scenario == "wrong-aggregate") read = read with { AggregateId = "entry-2" };
        if (scenario == "changed-domain") read = read with { Domain = "memories-tenants" };
        if (scenario == "wrong-tenant") read = read with { Tenant = "tenant-b" };
        if (scenario == "wrong-tenant-header") client.DefaultRequestHeaders.Add("X-Hexalith-Tenant", "tenant-b");
        if (scenario == "wrong-scope") client.DefaultRequestHeaders.Add("X-Hexalith-Scope", "tenant-b");
        using var response = await PostAsync(client, ReadPath, read, proof, scenario);
        response.StatusCode.ShouldBe(expected);
        if (expected == HttpStatusCode.OK)
        {
            var page = await response.Content.ReadFromJsonAsync<StreamReadPage>(TestContext.Current.CancellationToken);
            page.ShouldNotBeNull().Metadata.NativeProof.ShouldNotBeNull();
            page.Events.Single().Payload.ShouldBe(envelope.Payload);
            page.Events.Single().NativeEventDigest.ShouldBe(SourceProofCodec.ComputeEventHash(envelope));
        }
        else
        {
            _proxies.ReceivedCalls().ShouldBeEmpty();
        }
    }

    /// <summary>A configuration fault denies both JWT-only and correctly signed requests.</summary>
    [Theory]
    [InlineData("RequireProof", null)]
    [InlineData("RequireProof", "false")]
    [InlineData("RequireProof", "invalid")]
    [InlineData("PublicKeys", null)]
    [InlineData("PublicKeys", "not-base64")]
    [InlineData("PublicKeys", "AQID")]
    [InlineData("PublicKeys", "trailing-data")]
    [InlineData("AllowedDomains", null)]
    [InlineData("AllowedDomains", Domains + ",other")]
    public async Task InvalidEnrollmentDeniesBoundReadsBeforeActorAsync(string setting, string? value)
    {
        using RSA key = RSA.Create(2048);
        await using WebApplication app = await StartGatewayAsync(key);
        app.Configuration[$"Authentication:BoundStreamRead:{setting}:memories"] = value == "trailing-data"
            ? Convert.ToBase64String([.. key.ExportSubjectPublicKeyInfo(), (byte)0]) : value;
        using HttpClient client = app.GetTestClient();
        var read = new StreamReadRequest(Tenant, "memories-cases", "entry-1") { RequireNativeProof = true };
        string signed = BoundStreamReadProof.Issue(read, Caller, Convert.ToBase64String(key.ExportPkcs8PrivateKey()), DateTimeOffset.UtcNow);
        foreach (string? proof in new string?[] { null, signed })
        {
            using var response = await PostAsync(client, ReadPath, read, proof, "bound-jwt");
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            _proxies.ReceivedCalls().ShouldBeEmpty();
        }
    }

    /// <summary>The stream allowlist cannot authorize a command outside its own allowlist.</summary>
    [Fact]
    public async Task CommandStillRequiresItsOwnDomainBeforeDispatchAsync()
    {
        using RSA key = RSA.Create(2048);
        await using WebApplication app = await StartGatewayAsync(key);
        app.Configuration["Authentication:BoundCommand:AllowedDomains:memories"] = "memories-tenants";
        using HttpClient client = app.GetTestClient();
        var command = Command("memories-cases");
        string proof = BoundWorkloadCommandProof.Issue(command, Caller, Convert.ToBase64String(key.ExportPkcs8PrivateKey()), DateTimeOffset.UtcNow);
        using var response = await PostAsync(client, CommandPath, command, proof);
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        _mediator.ReceivedCalls().ShouldBeEmpty();
    }

    private EventEnvelope ArrangeNativeStream(string domain)
    {
        var envelope = new EventEnvelope(MessageId, "entry-1", "Probe", Tenant, domain, 1, 1, DateTimeOffset.UtcNow,
            "correlation-1", "cause-1", "actor-1", "v1", "ProbeAccepted", 1, "json", "{}"u8.ToArray(), null);
        var proof = SourceProofCodec.Extend(SourceProofCodec.CreateSeed(envelope.Identity, MessageId), envelope);
        var inspection = new SourceProofInspection(SourceProofInspectionStatus.Available, true, 1, false, proof);
        var actor = Substitute.For<IAggregateActor>();
        actor.ReadNativeSourceBatchAsync(0, null, 101, 2_097_152, false)
            .Returns(new SourceNativeReadBatch(inspection, null, new SourceEventRange([envelope], JsonSerializer.SerializeToUtf8Bytes(new[] { envelope }).Length)));
        actor.InspectSourceProofAsync().Returns(inspection);
        _proxies.CreateActorProxy<IAggregateActor>(Arg.Is<ActorId>(id => id.GetId() == envelope.Identity.ActorId),
            "AggregateActor", Arg.Any<ActorProxyOptions?>()).Returns(actor);
        return envelope;
    }

    private static BoundWorkloadCommandRequest Command(string domain) => new(
        new SubmitCommandRequest(MessageId, Tenant, domain, "entry-1", "ProbeCommand", JsonSerializer.SerializeToElement(new { ok = true })),
        "actor-1");

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string path, object body, string? proof, string scenario = "")
    {
        bool read = path == ReadPath;
        using var request = new HttpRequestMessage(scenario == "wrong-verb" ? HttpMethod.Get : HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        if (scenario != "missing-channel") request.Headers.Add(DaprAppChannelToken.HeaderName, "test-channel");
        if (scenario != "missing-assertion")
        {
            string caller = scenario switch
            {
                "wrong-caller" => "other",
                _ when scenario.StartsWith("memories-", StringComparison.Ordinal) => scenario,
                _ => Caller,
            };
            Dictionary<string, string>? bindings = null;
            if (scenario.StartsWith("bound-jwt", StringComparison.Ordinal))
            {
                bindings = new(StringComparer.Ordinal)
                {
                    [EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] =
                        scenario == "bound-jwt-conflicting-tenant" ? "tenant-b" : Tenant,
                };
                if (scenario == "bound-jwt-additional")
                    bindings[EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType] = "actor-2";
                if (scenario != "bound-jwt-partial")
                    bindings[EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType] =
                        scenario == "bound-jwt-conflicting-domain" ? "memories-tenants" : "memories-cases";
            }

            string operation = read && scenario != "wrong-operation"
                ? EventStoreWorkloadOperations.GatewayStreamRead : EventStoreWorkloadOperations.GatewayCommandSubmit;
            request.Headers.Add(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName,
                WorkloadAssertionTestTokens.Create(scenario == "wrong-audience" ? "other" : "eventstore", caller, [operation], bindings: bindings));
        }
        if (proof is not null) request.Headers.Add(read ? BoundStreamReadProof.HeaderName : BoundWorkloadCommandProof.HeaderName, proof);
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<WebApplication> StartGatewayAsync(RSA key)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Configuration[DaprAppChannelToken.ConfigurationKey] = "test-channel";
        builder.Configuration["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256";
        builder.Configuration["Authentication:BoundStreamRead:PublicKeys:memories"] = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        builder.Configuration["Authentication:BoundStreamRead:RequireProof:memories"] = "true";
        builder.Configuration["Authentication:BoundStreamRead:AllowedDomains:memories"] = Domains;
        builder.Configuration["Authentication:BoundCommand:AllowedDomains:memories"] = Domains;
        const string scheme = DaprInternalAuthenticationOptions.SchemeName;
        builder.Services.AddAuthentication(scheme).AddEventStoreWorkloadScheme(scheme, "Authentication:DaprInternal",
            (options, _) => { options.Audience = "eventstore"; options.AllowedCallers = [Caller]; });
        builder.Services.AddEventStoreWorkloadPolicies(scheme,
            [EventStoreWorkloadOperations.GatewayStreamRead, EventStoreWorkloadOperations.GatewayCommandSubmit]);
        builder.Services.AddControllers().AddApplicationPart(typeof(StreamsController).Assembly);
        builder.Services.AddSingleton(_proxies);
        builder.Services.AddSingleton(_mediator);
        builder.Services.AddSingleton<ExtensionMetadataSanitizer>();
        builder.Services.AddSingleton<Hexalith.EventStore.Authorization.ITenantValidator, FakeTenantValidator>();
        builder.Services.AddSingleton<IRbacValidator, FakeRbacValidator>();
        WebApplication app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }
}
