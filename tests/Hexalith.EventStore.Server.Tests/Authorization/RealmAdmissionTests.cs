using System.Security.Claims;
using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;

using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Configuration;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Server.Streams;
using Hexalith.EventStore.Server.Tests.Actors;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.ServiceDefaults.Routing;
using Hexalith.EventStore.Validation;

using Hexalith.EventStore.Server.Pipeline;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Authorization;

public sealed class RealmAdmissionTests
{
    private const string Target = "run-check1";
    private const string Group = "hexalith-synthetic-admission";
    private const string Issuer = "https://example.test/realms/hexalith-staging";
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch.AddDays(1);
    private readonly TimeProvider _clock = Substitute.For<TimeProvider>();
    private readonly IActorProxyFactory _actors = Substitute.For<IActorProxyFactory>();
    private readonly IAggregateActor _actor = Substitute.For<IAggregateActor>();
    private readonly RealmAdmissionProjection _projection;

    public RealmAdmissionTests()
    {
        _clock.GetUtcNow().Returns(Now);
        _projection = new(_clock);
        _projection.Rebuild(10, Now, [("a", Group), ("b", Group), ("human", "hexalith-admission")]);
        _actors.CreateActorProxy<IAggregateActor>(Arg.Is<ActorId>(id => id.GetId() == "system:tenants:" + Target),
            "AggregateActor", Arg.Any<ActorProxyOptions?>()).Returns(_actor);
    }

    [Theory]
    [InlineData("""{"sub":"a","eventstore:synthetic":["true"]}""")]
    [InlineData("""{"sub":"a","eventstore:synthetic":true}""")]
    [InlineData("""{"sub":"a","eventstore:synthetic":"true","eventstore:synthetic":"true"}""")]
    public async Task RawSyntheticClaimRequiresOneString(string payload)
    {
        var context = await Hexalith.EventStore.Tests.Shared.HumanClaimsFixtures.ValidateShapeAsync(payload);
        context.Result?.Failure.ShouldNotBeNull();
    }

    [Fact]
    public void OrdinaryAdmissionUsesCurrentDistinctGroups()
    {
        var policy = Policy();
        policy.Admitted(User("human", synthetic: false)).ShouldBeTrue();
        policy.Admitted(User("a", synthetic: false)).ShouldBeFalse();
        policy.Admitted(User("human")).ShouldBeFalse();
        policy.Admitted(User("a")).ShouldBeTrue();
        policy.Admitted(User("a", permission: false)).ShouldBeFalse();
        policy.Admitted(new ClaimsPrincipal(new ClaimsIdentity(User("a").Claims, "custom"))).ShouldBeFalse();
        policy.IsFixed("fixed").ShouldBeTrue();
        policy.IsFixed(Target).ShouldBeFalse();
        _projection.Apply(11, Now, "human", "hexalith-admission", false);
        policy.Admitted(User("human", synthetic: false)).ShouldBeFalse();
    }

    [Theory]
    [InlineData("true")]
    [InlineData("false")]
    public void ProductionRejectsAnyLifecycleClause(string clause)
        => Should.Throw<InvalidOperationException>(() => Policy(clause, "Production"));

    [Theory]
    [InlineData("false", "Staging")]
    [InlineData(null, "Staging")]
    [InlineData(null, "Production")]
    public async Task DisabledOrProductionGatewayRejectsMarkedCreateBeforeDispatch(string? clause, string environment)
    {
        var policy = Policy(clause, environment);
        var mediator = Substitute.For<IRequestDispatcher>();
        using var services = new ServiceCollection().AddSingleton(policy).AddSingleton(_actors).BuildServiceProvider();
        var controller = new CommandsController(mediator, new ExtensionMetadataSanitizer(Options.Create(new ExtensionMetadataOptions())),
            NullLogger<CommandsController>.Instance, catalogAuthority: Substitute.For<IRouteCatalogAuthority>())
        {
            ControllerContext = new() { HttpContext = new DefaultHttpContext { RequestServices = services, User = User("a") } },
        };
        (await controller.Submit(Create(), TestContext.Current.CancellationToken)).ShouldBeOfType<ForbidResult>();
        mediator.ReceivedCalls().ShouldBeEmpty();
        _actor.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public void InvalidConfigurationCannotEnableUndeclaredFlowOrReassignFixedTenant()
    {
        Should.Throw<InvalidOperationException>(() => Policy(null, "Production", "platform.stagingTenantLifecycle", null));
        Should.Throw<InvalidOperationException>(() => Policy(null, "Production", "platform.stagingTenantLifecycle:enabled", "true"));
        Should.Throw<InvalidOperationException>(() => Policy(key: "Flow", value: "other"));
        Should.Throw<InvalidOperationException>(() => Policy(key: "Operations", value: "create-run-tenant,get-tenant"));
        Should.Throw<InvalidOperationException>(() => Policy(key: "syntheticTenantId", value: Target));
        Should.Throw<InvalidOperationException>(() => Policy(key: "MaximumAgeSeconds", value: "0"));
        Should.Throw<InvalidOperationException>(() => Policy(key: "Issuer", value: "https://example.test/realms/production"));
    }

    [Fact]
    public async Task FlagsClaimsTargetsAndOperationsCannotSupplyAuthority()
    {
        var policy = Policy();
        var request = Create();
        foreach (var principal in new[] {
            User("unknown"), User("human", false), User("a", false, extra: new("eventstore:synthetic", "true")),
            User("a", extra: new("eventstore:synthetic", "true")), User("a", extra: new("act", "worker")),
            User("a", extra: new("eventstore:tenant", Target)), User("a", extra: new("sub", "b")),
            User("a", extra: new("client_id", "worker")), User("a", extra: new("eventstore:workload", "worker")),
            User("a", extra: new("eventstore:permission", "tenants:create")), User("a", permission: false),
            User("a", marker: new("eventstore:synthetic", "true", ClaimValueTypes.Boolean)),
            User("a", marker: new("eventstore:synthetic", "false")), User("a", marker: new("other", "true")) })
            (await policy.AdmitCommandAsync(principal, request, _actors, TestContext.Current.CancellationToken)).ShouldBeNull();

        foreach (var command in new[] {
            request with { Tenant = "fixed" }, request with { AggregateId = "run-other" },
            request with { CommandType = "create-tenant" }, request with { CommandType = "create-synthetic-tenant" },
            request with { Extensions = new() { [RunTenantAdmission.Origin] = "synthetic-service" } },
            request with { Payload = JsonSerializer.SerializeToElement(new { tenantId = Target }) },
            request with { Payload = JsonSerializer.SerializeToElement(new { tenantId = Target, isSynthetic = false }) },
            request with { Payload = JsonSerializer.SerializeToElement(new { tenantId = "run-other", isSynthetic = true }) },
            request with { Payload = JsonSerializer.Deserialize<JsonElement>("""{"tenantId":"run-check1","isSynthetic":true,"IsSynthetic":true}""") } })
            (await policy.AdmitCommandAsync(User("a"), command, _actors, TestContext.Current.CancellationToken)).ShouldBeNull();
        _actor.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task CreationAndCleanupRequireTheOriginalCurrentActorAndExactNativeHistory()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        var policy = Policy();
        string grant = (await policy.AdmitCommandAsync(User("a"), Create(), _actors, token)).ShouldNotBeNull();
        var queued = new CommandEnvelope("create", "system", "tenants", Target, "create-run-tenant", [], "correlation", null,
            "a", new() { [RunTenantAdmission.Origin] = "synthetic-service", [RunTenantAdmission.Grant] = grant });
        policy.IsCurrent(queued).ShouldBeTrue();
        _actor.GetStreamMetadataAsync().Returns(new AggregateStreamMetadata(true, 2));
        (await policy.AdmitCommandAsync(User("a"), Create(), _actors, token)).ShouldBeNull();

        var read = new SubmitQueryRequest(Target, "tenants", Target, "get-tenant");
        var cleanup = Create() with { CommandType = "disable-run-tenant", Payload = JsonSerializer.SerializeToElement(new { tenantId = Target }) };
        SourceNativeReadBatch batch = History();
        _actor.ReadNativeSourceBatchAsync(1, 2, 2, 262144, false).Returns(_ => Task.FromResult(batch));
        (await policy.AdmitReadAsync(User("a"), read, _actors, token)).ShouldBeTrue();
        (await policy.AdmitReadAsync(User("b"), read, _actors, token)).ShouldBeFalse();
        (await policy.AdmitReadAsync(User("a"), read with { EntityId = "other" }, _actors, token)).ShouldBeFalse();
        (await policy.AdmitReadAsync(User("a"), read with { QueryType = "get-tenant-users" }, _actors, token)).ShouldBeFalse();
        (await policy.AdmitCommandAsync(User("b"), cleanup, _actors, token)).ShouldBeNull();
        (await policy.AdmitCommandAsync(User("a"), cleanup, _actors, token)).ShouldBe(grant);
        (await policy.AdmitCommandAsync(User("a"), cleanup with { Payload = Create().Payload }, _actors, token)).ShouldBeNull();
        foreach (var invalid in new[] {
            batch with { Range = null }, batch with { Before = batch.Before with { CurrentSequence = 4 } },
            batch with { Before = batch.Before with { Proof = null } }, History(origin: "other"), History(reader: "b"), History(tamper: true) })
        {
            batch = invalid;
            (await policy.AdmitReadAsync(User("a"), read, _actors, token)).ShouldBeFalse();
            (await policy.AdmitCommandAsync(User("a"), cleanup, _actors, token)).ShouldBeNull();
        }

        batch = History();
        _projection.Apply(11, Now, "a", Group, false);
        policy.IsCurrent(queued).ShouldBeFalse();
        (await policy.AdmitReadAsync(User("a"), read, _actors, token)).ShouldBeFalse();
        (await policy.AdmitCommandAsync(User("a"), cleanup, _actors, token)).ShouldBeNull();
        _projection.Apply(12, Now, "a", Group, true);
        policy.IsCurrent(queued).ShouldBeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ActorDeniesUnenrolledSourceAndDiscardsAnAppendRevokedDuringProcessing(bool enrolled)
    {
        var policy = Policy();
        string grant = (await policy.AdmitCommandAsync(User("a"), Create(), _actors, TestContext.Current.CancellationToken)).ShouldNotBeNull();
        var command = new CommandEnvelope("create", "system", "tenants", Target, "create-run-tenant",
            JsonSerializer.SerializeToUtf8Bytes(Create().Payload), "correlation", null, "a",
            new() { [RunTenantAdmission.Origin] = RunTenantAdmission.Client, [RunTenantAdmission.Grant] = grant });
        var authority = Substitute.For<ICompleteCommandSourceAuthority>();
        authority.Requires(command.AggregateIdentity).Returns(enrolled);
        authority.AuthorizeAsync(command.AggregateIdentity, Arg.Any<CancellationToken>())
            .Returns(new CompleteCommandSourceAuthorization(command.AggregateIdentity, "epoch", Now.AddMinutes(1)));
        using var services = new ServiceCollection().AddSingleton(authority).AddSingleton<IRunTenantAdmission>(policy).BuildServiceProvider();
        var state = new FaultInjectingActorStateManager();
        var context = AggregateActorTestHelper.CreateActor(stateManager: state, serviceProvider: services,
            actorId: command.AggregateIdentity.ActorId, timeProvider: new Microsoft.Extensions.Time.Testing.FakeTimeProvider(Now));
        bool invoked = false;
        context.Invoker.InvokeCompleteSourceAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object>(), Arg.Any<CompleteCommandSource>(),
            Arg.Any<string?>(), Arg.Any<TrustedEffectOrigin?>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            invoked = true;
            _projection.Apply(11, Now, "a", Group, false);
            return Hexalith.EventStore.Contracts.Results.DomainResult.Success([new AggregateActorTestHelper.TestEvent()]);
        });
        if (enrolled)
        {
            (await context.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeFalse();
            state.CommittedState[command.AggregateIdentity.MetadataKey].ShouldBeOfType<AggregateMetadata>().CurrentSequence.ShouldBe(0);
        }
        else
        {
            await Should.ThrowAsync<UnauthorizedAccessException>(() => context.Actor.ProcessCommandAsync(command));
        }
        invoked.ShouldBe(enrolled);
        state.CommittedSnapshots.SelectMany(s => s.Values).OfType<EventEnvelope>().ShouldBeEmpty();
        context.EventPublisher.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task ObserverRequiresMatchingRealmAndRevokesOnDisconnect()
    {
        var policy = Policy();
        var source = Substitute.For<IRealmAdmissionSource>();
        var token = TestContext.Current.CancellationToken;
        async IAsyncEnumerable<RealmAdmissionChange> Changes()
        {
            policy.Admitted(User("a")).ShouldBeTrue();
            yield return new(11, Now, "a", Group, false);
            await Task.Yield();
            policy.Admitted(User("a")).ShouldBeFalse();
            policy.Admitted(User("b")).ShouldBeTrue();
        }

        var snapshot = new RealmAdmissionSnapshot(Issuer, 10, Now, [("a", Group), ("b", Group)], Changes());
        source.OpenAsync(Issuer, token).Returns(snapshot with { Issuer = "https://other.test" }, snapshot);
        await Should.ThrowAsync<InvalidOperationException>(() => RealmAdmissionMonitor.ObserveAsync(source, Issuer, _projection, token));
        policy.Admitted(User("a")).ShouldBeFalse();
        await RealmAdmissionMonitor.ObserveAsync(source, Issuer, _projection, token);
        policy.Admitted(User("b")).ShouldBeFalse();
    }

    [Fact]
    public void StaleUnavailableGappedAndRestoredStateRequiresLiveAuthority()
    {
        var policy = Policy();
        _clock.GetUtcNow().Returns(Now.AddSeconds(5));
        policy.Admitted(User("a")).ShouldBeFalse();
        _projection.Apply(11, Now.AddSeconds(5), null, null, false);
        policy.Admitted(User("a")).ShouldBeTrue();
        Should.Throw<InvalidOperationException>(() => _projection.Apply(13, Now.AddSeconds(5), "a", Group, false));
        policy.Admitted(User("a")).ShouldBeFalse();
        Should.Throw<InvalidOperationException>(() => _projection.Rebuild(11, Now.AddSeconds(5), [("a", Group)]));
        _projection.Rebuild(13, Now.AddSeconds(5), [("b", Group)]);
        policy.Admitted(User("a")).ShouldBeFalse();
        policy.Admitted(User("b")).ShouldBeTrue();
        _clock.GetUtcNow().Returns(Now.AddSeconds(6));
        _projection.Invalidate();
        Should.Throw<InvalidOperationException>(() => _projection.Rebuild(13, Now.AddSeconds(5), [("b", Group)]));
        policy.Admitted(User("b")).ShouldBeFalse();
        Should.Throw<InvalidOperationException>(() => _projection.Rebuild(10, Now, [("a", Group)]));
        policy.Admitted(User("a")).ShouldBeFalse();
    }

    private RealmAdmission Policy(string? clause = "true", string environment = "Staging", string? key = null, string? value = null)
    {
        var host = Substitute.For<IHostEnvironment>();
        host.EnvironmentName.Returns(environment);
        var settings = new Dictionary<string, string?>
        {
            ["Issuer"] = Issuer, ["syntheticTenantId"] = "fixed", ["MaximumAgeSeconds"] = "5",
            ["platform.realmContractVersion"] = "hexalith.realm-contract.v1",
            ["Flow"] = "tenant-run-lifecycle", ["Surface"] = "tenant-api", ["RunId"] = "check1",
            ["Operations"] = "create-run-tenant,get-tenant,disable-run-tenant",
        };
        if (clause is not null) settings["platform.stagingTenantLifecycle"] = clause;
        if (key is not null) settings[key] = value;
        return new(new ConfigurationBuilder().AddInMemoryCollection(settings.ToDictionary(
            x => "EventStore:RealmAdmission:" + x.Key, x => x.Value)).Build(), host, _projection);
    }

    private static ClaimsPrincipal User(string actor, bool synthetic = true, Claim? extra = null, bool permission = true, Claim? marker = null)
    {
        var identity = new ClaimsIdentity([new Claim("sub", actor), new Claim("iss", Issuer), new Claim("aud", "hexalith-eventstore"),
            new Claim("eventstore:tenant", "fixed"), new Claim("azp", synthetic ? "synthetic-service" : "human-ui"),
            new Claim("eventstore:surface", synthetic ? "service" : "ui")], "Bearer");
        if (synthetic) identity.AddClaim(marker ?? new("eventstore:synthetic", "true"));
        if (extra is not null && extra.Type != "sub") identity.AddClaim(extra);
        if (permission) identity.AddClaims([new("eventstore:permission", "tenants:create-run"),
            new("eventstore:permission", "tenants:cleanup-run"), new("eventstore:permission", "get-tenant")]);
        var principal = new ClaimsPrincipal(identity);
        var context = new TokenValidatedContext(new DefaultHttpContext(),
            new AuthenticationScheme("Bearer", "Bearer", typeof(JwtBearerHandler)), new JwtBearerOptions())
        {
            Principal = principal,
            SecurityToken = new JsonWebToken(new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor { Subject = identity })),
        };
        HumanClaimsNormalization.OnHumanTokenValidatedAsync(context).GetAwaiter().GetResult();
        // The JWT reader rejects arrays for sub. Also test a second subject added by a claims transformer.
        if (extra?.Type == "sub") identity.AddClaim(extra);
        return principal;
    }

    private static SubmitCommandRequest Create() => new("01ARZ3NDEKTSV4RRFFQ69G5FAV", "platform:tenants", "tenants",
        Target, "create-run-tenant", JsonSerializer.SerializeToElement(new { tenantId = Target, isSynthetic = true }));

    private static SourceNativeReadBatch History(string origin = "synthetic-service", string reader = "a", bool tamper = false)
    {
        var identity = new AggregateIdentity("system", "tenants", Target);
        var first = new EventEnvelope("creation", Target, "TenantAggregate", "system", "tenants", 1, 1, Now,
            "correlation", "cause", "a", "v1", "Hexalith.Tenants.Contracts.Events.TenantCreated", 1, "json", "{}"u8.ToArray(),
            new Dictionary<string, string> { [RunTenantAdmission.Origin] = origin });
        var second = first with { SequenceNumber = 2, MessageId = "reader", UserId = reader,
            EventTypeName = "Hexalith.Tenants.Contracts.Events.UserAddedToTenant", Extensions = null };
        var seed = SourceProofCodec.CreateSeed(identity, "01ARZ3NDEKTSV4RRFFQ69G5FAV");
        var proof = SourceProofCodec.Extend(SourceProofCodec.Extend(seed, first), second);
        if (tamper) first = first with { MessageId = "changed" };
        return new(new(SourceProofInspectionStatus.Available, true, 2, false, proof), null, new([first, second], 512));
    }
}
