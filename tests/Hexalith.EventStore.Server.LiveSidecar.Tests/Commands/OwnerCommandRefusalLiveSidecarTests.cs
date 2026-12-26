extern alias eventstore;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Client;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;
using Hexalith.EventStore.Server.Pipeline;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.Server.Projections;
using Hexalith.EventStore.Testing.Builders;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

using NSubstitute;
using Shouldly;
using StackExchange.Redis;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Commands;

/// <summary>Proves the authenticated gateway refusal against persisted Dapr actor and generic state.</summary>
[Collection("DaprTestContainer")]
[Trait("Category", "LiveSidecar")]
public sealed class OwnerCommandRefusalLiveSidecarTests(DaprTestContainerFixture fixture)
{
    private const string RefusalCode = "canonical_execution_unavailable";

    /// <summary>Verifies repeatable refusal on a fresh and a populated stream, with and without a protected key.</summary>
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public async Task GatewayRefusalDoesNotChangeOwnerState(bool existingStream, bool useIdempotencyKey, bool replaceHandler)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        var identity = new AggregateIdentity("tenant-a", "counter", $"refusal-{Guid.NewGuid():N}");
        string? idempotencyKey = useIdempotencyKey ? $"key-{Guid.NewGuid():N}" : null;
        CommandEnvelope seed = new CommandEnvelopeBuilder()
            .WithTenantId(identity.TenantId).WithDomain(identity.Domain).WithAggregateId(identity.AggregateId)
            .WithCommandType("IncrementCounter").Build();
        var proxyFactory = new ActorProxyFactory(new ActorProxyOptions { HttpEndpoint = fixture.DaprHttpEndpoint });
        IAggregateActor actor = proxyFactory.CreateActorProxy<IAggregateActor>(new ActorId(identity.ActorId), fixture.AggregateActorTypeName);
        string? admissionActorId = null;
        if (existingStream)
        {
            fixture.SetupCounterDomain();
            CommandProcessingResult seeded;
            if (idempotencyKey is null)
            {
                seeded = await actor.ProcessCommandAsync(seed);
            }
            else
            {
                // Establish a real protected terminal outcome before enabling the gateway rule.
                // Reuse the key below so a gate installed after admission would return a replay.
                using var scope = new LiveAdmissionCatalogScope(identity.TenantId);
                var coordinator = fixture.Services.GetRequiredService<IIdempotencyAdmissionCoordinator>();
                var command = new SubmitCommand(seed.MessageId, identity.TenantId, identity.Domain,
                    identity.AggregateId, seed.CommandType, "{}"u8.ToArray(), seed.CorrelationId!, "owner-refusal-caller",
                    IdempotencyKey: idempotencyKey);
                IdempotencyAdmissionSession session = (await coordinator.AdmitAsync(command, token)).ShouldNotBeNull();
                session.Decision.ShouldBe(IdempotencyAdmissionDecision.Execute);
                admissionActorId = session.ActorId;
                var execution = command with
                {
                    MessageId = session.ExecutionMessageId.ShouldNotBeNull(),
                    CorrelationId = session.ExecutionCorrelationId.ShouldNotBeNull(),
                    IdempotencyKey = null,
                };
                await coordinator.BeginAsync(session, execution, token);
                var router = fixture.Services.GetRequiredService<ICommandRouter>();
                seeded = await router.RouteFencedCommandAsync(execution, session.ExecutionContext.ShouldNotBeNull(), token);
                await coordinator.CompleteAsync(session, execution, seeded, token);
                seed = seed with { MessageId = execution.MessageId };
            }

            seeded.Accepted.ShouldBeTrue();
            seeded.EventCount.ShouldBe(1);
        }

        var projection = Substitute.For<IProjectionUpdateOrchestrator>();
        var handler = Substitute.For<IRequestHandler<SubmitCommand, SubmitCommandResult>>();
        await using var entryPoint = new WebApplicationFactory<eventstore::Program>();
        string signingKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        await using WebApplicationFactory<eventstore::Program> gateway = entryPoint.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Authentication:JwtBearer:Issuer"] = "owner-refusal-test",
                    ["Authentication:JwtBearer:Audience"] = "owner-refusal-gateway",
                    ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256",
                    ["Authentication:JwtBearer:SigningKey"] = signingKey,
                    ["Authentication:JwtBearer:AllowInsecureSymmetricKey"] = "true",
                    ["EventStore:OwnerCommandRefusals:Domains:counter"] = RefusalCode,
                    ["EventStore:Projections:WorkersEnabled"] = "false",
                    ["EventStore:IdempotencyAdmission:Enabled"] = "true",
                    ["EventStore:IdempotencyAdmission:ActiveDigestKeyVersion"] = "live-v1",
                    ["EventStore:IdempotencyAdmission:DigestKeySource"] = "Configuration",
                    ["EventStore:IdempotencyAdmission:DigestKeys:live-v1"] =
                        "MDEyMzQ1Njc4OWFiY2RlZjAxMjM0NTY3ODlhYmNkZWY=",
                }));
            builder.ConfigureTestServices(services =>
            {
                services.AddLiveAdmissionCatalog(new(fixture.AppId, "gateway", fixture.AppId,
                    fixture.AppId, fixture.AppId, [identity.TenantId], "live-v1", []));
                services.Replace(ServiceDescriptor.Singleton(fixture.Services.GetRequiredService<DaprClient>()));
                services.Replace(ServiceDescriptor.Singleton<IActorProxyFactory>(proxyFactory));
                services.Replace(ServiceDescriptor.Transient<IProjectionUpdateOrchestrator>(_ => projection));
                services.AddSingleton<IIdempotencyIntentAdapter, LiveIncrementCounterIdempotencyIntentAdapter>();
                if (replaceHandler)
                    services.Replace(ServiceDescriptor.Singleton(handler));
            });
        });
        using HttpClient http = gateway.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
            {
                Issuer = "owner-refusal-test",
                Audience = "owner-refusal-gateway",
                Expires = DateTime.UtcNow.AddMinutes(5),
                Claims = new Dictionary<string, object>
                {
                    ["sub"] = "owner-refusal-caller",
                    ["eventstore:tenant"] = identity.TenantId,
                    ["eventstore:domain"] = identity.Domain,
                    ["eventstore:permission"] = "command:submit",
                    ["eventstore:surface"] = "ui",
                },
                SigningCredentials = new SigningCredentials(
                    new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)), SecurityAlgorithms.HmacSha256),
            }));
        var sdk = new EventStoreGatewayClient(http, Options.Create(new EventStoreGatewayClientOptions()));
        string messageId = $"message-{Guid.NewGuid():N}";
        string correlationId = $"correlation-{Guid.NewGuid():N}";
        var request = new SubmitCommandRequest(messageId, identity.TenantId, identity.Domain, identity.AggregateId,
            "IncrementCounter", JsonSerializer.SerializeToElement(new { }), correlationId,
            IdempotencyKey: idempotencyKey);

        using var redis = await ConnectionMultiplexer.ConnectAsync(DaprTestContainerFixture.RedisEndpoint);
        var database = redis.GetDatabase();
        var activationOutbox = gateway.Services.GetRequiredService<IProjectionActivationOutbox>();
        string ownerPrefix = $"{fixture.AppId}||{fixture.AggregateActorTypeName}||{identity.ActorId}||";
        string metadataKey = ownerPrefix + identity.MetadataKey;
        string eventKey = ownerPrefix + identity.EventStreamKeyPrefix + "1";
        string receiptKey = ownerPrefix + IdempotencyChecker.GetRecordKey(seed.MessageId);
        List<string> stateKeys =
        [
            metadataKey,
            eventKey,
            ownerPrefix + identity.EventStreamKeyPrefix + "2",
            receiptKey,
            ownerPrefix + IdempotencyChecker.GetRecordKey(messageId),
            $"{fixture.AppId}||{CommandStatusConstants.BuildKey(identity.TenantId, messageId)}",
            $"{fixture.AppId}||{CommandArchiveConstants.BuildKey(identity.TenantId, messageId)}",
            $"{fixture.AppId}||{CommandCorrelationIndexConstants.BuildKey(identity.TenantId, correlationId)}",
        ];
        string? admissionKey = null;
        if (idempotencyKey is not null)
        {
            using var scope = new LiveAdmissionCatalogScope(identity.TenantId);
            var intent = new SubmitCommand(messageId, identity.TenantId, identity.Domain, identity.AggregateId,
                seed.CommandType, "{}"u8.ToArray(), correlationId, "owner-refusal-caller", IdempotencyKey: idempotencyKey);
            var registry = fixture.Services.GetRequiredService<IIdempotencyIntentAdapterRegistry>();
            var protector = fixture.Services.GetRequiredService<IdempotencyKeyProtector>();
            var descriptor = await registry.ResolveAsync(intent, token);
            var protectedIdentity = (await protector.ProtectAsync(identity.TenantId, idempotencyKey, descriptor, token)).Active;
            if (admissionActorId is not null)
                protectedIdentity.ActorId.ShouldBe(admissionActorId);
            var alias = new IdempotencyAdmissionDirectoryAlias(
                protectedIdentity.DigestKeyVersion, protectedIdentity.ActorId, protectedIdentity.KeyDigest);
            admissionKey = $"{fixture.AppId}||{IdempotencyAdmissionActor.ActorTypeName}||{protectedIdentity.ActorId}||{IdempotencyAdmissionActor.StateName}";
            stateKeys.Add(admissionKey);
            stateKeys.Add($"{fixture.AppId}||{IdempotencyAdmissionDirectoryActor.ActorTypeName}||{identity.TenantId}||{IdempotencyAdmissionDirectoryActor.BuildStateName(alias)}");
            stateKeys.Add($"{fixture.AppId}||{IdempotencyTenantLifecycleActor.ActorTypeName}||{identity.TenantId}||{IdempotencyTenantLifecycleActor.StateName}");
        }
        string[] before = await SnapshotAsync();
        if (existingStream)
        {
            using var metadata = JsonDocument.Parse((string)(await database.HashGetAsync(metadataKey, "data"))!);
            metadata.RootElement.GetProperty("currentSequence").GetInt64().ShouldBe(1);
            metadata.RootElement.GetProperty("stateRevision").GetInt64().ShouldBeGreaterThan(0);
            (await database.KeyExistsAsync(eventKey)).ShouldBeTrue();
            using var receipt = JsonDocument.Parse((string)(await database.HashGetAsync(receiptKey, "data"))!);
            receipt.RootElement.GetProperty("accepted").GetBoolean().ShouldBeTrue();
            receipt.RootElement.GetProperty("disposition").GetInt32().ShouldBe((int)IdempotencyRecordDisposition.Terminal);
            if (admissionKey is not null)
            {
                string admission = (string)(await database.HashGetAsync(admissionKey, "data"))!;
                admission.ShouldContain("\"replayResult\"");
                admission.ShouldContain(seed.MessageId);
            }
        }
        else
        {
            before.ShouldNotContain(item => item.StartsWith(ownerPrefix, StringComparison.Ordinal));
            if (admissionKey is not null)
                (await database.KeyExistsAsync(admissionKey)).ShouldBeFalse();
        }
        ProjectionActivationWorkItem? activation = await activationOutbox.GetAsync(identity, token);
        activation.ShouldBeNull();

        int published = fixture.EventPublisher.GetEventsForTopic(identity.PubSubTopic).Count;
        int invocations = fixture.DomainServiceInvoker.Invocations.Count(command => command.AggregateId == identity.AggregateId);

        // The SDK exposes the same typed result as raw HTTP. Submit the same body twice,
        // including the same idempotency key (when present) and exact message identity.
        EventStoreGatewayException refusal = await Should.ThrowAsync<EventStoreGatewayException>(
            () => sdk.SubmitCommandAsync(request, token));
        refusal.StatusCode.ShouldBe(503, refusal.Message);
        refusal.Type.ShouldBe("https://hexalith.io/problems/owner-command-refused");
        refusal.Code.ShouldBe(RefusalCode);
        refusal.ReasonCode.ShouldBe(RefusalCode);
        refusal.Retryable.ShouldBe(false);
        refusal.ClientAction.ShouldBe("none");
        refusal.RetryAfter.ShouldBeNull();
        (await SnapshotAsync()).ShouldBe(before);
        (await activationOutbox.GetAsync(identity, token)).ShouldBeNull();

        using HttpResponseMessage repeated = await http.PostAsJsonAsync("/api/v1/commands/submit", request, token);
        repeated.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        repeated.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        repeated.Headers.RetryAfter.ShouldBeNull();
        repeated.Headers.Location.ShouldBeNull();
        JsonElement problem = await repeated.Content.ReadFromJsonAsync<JsonElement>(token);
        problem.GetProperty("type").GetString().ShouldBe(refusal.Type);
        problem.GetProperty("code").GetString().ShouldBe(refusal.Code);
        problem.GetProperty("retryable").GetBoolean().ShouldBeFalse();
        problem.GetProperty("clientAction").GetString().ShouldBe(refusal.ClientAction);
        (await SnapshotAsync()).ShouldBe(before);
        (await activationOutbox.GetAsync(identity, token)).ShouldBeNull();

        // No domain processing, publication, projection scheduling or synchronous projection work.
        fixture.DomainServiceInvoker.Invocations.Count(command => command.AggregateId == identity.AggregateId).ShouldBe(invocations);
        fixture.EventPublisher.GetEventsForTopic(identity.PubSubTopic).Count.ShouldBe(published);
        projection.ReceivedCalls().ShouldBeEmpty();
        handler.ReceivedCalls().ShouldBeEmpty();
        EventEnvelope[] stream = await actor.GetEventsAsync(0);
        stream.Length.ShouldBe(existingStream ? 1 : 0);
        if (existingStream)
            stream[0].CausationId.ShouldBe(seed.MessageId);

        async Task<string[]> SnapshotAsync()
        {
            HashEntry[][] rows = await Task.WhenAll(stateKeys.Select(key => database.HashGetAllAsync(key)));
            return [.. rows.SelectMany((fields, index) => fields.Select(field =>
                $"{stateKeys[index]}\t{field.Name}\t{field.Value}")).Order(StringComparer.Ordinal)];
        }
    }
}
