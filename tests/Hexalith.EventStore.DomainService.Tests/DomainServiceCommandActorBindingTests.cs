using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Client.Handlers;
using Hexalith.EventStore.Client.Streams;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.DomainService.Tests.Fixtures;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests;

/// <summary>
/// Story 5.5 (QS-1): domain-service command administrator context restoration requires authenticated actor binding
/// before any administrator membership lookup runs, including for unenrolled domains where complete-source admission
/// is optional, while preserving authenticated direct and delegated commands.
/// </summary>
public sealed class DomainServiceCommandActorBindingTests : DomainServiceTrustBoundaryTestBase
{
    /// <summary>
    /// On an unenrolled domain, an unbound workload assertion (no <c>eventstore:bound-actor</c> and no verified
    /// complete command source) never invokes the administrator verifier and never restores <c>actor:globalAdmin</c>.
    /// </summary>
    /// <param name="verifierBehavior">Whether the registered verifier would allow or throw if invoked.</param>
    [Theory]
    [InlineData("allow")]
    [InlineData("throw")]
    public async Task UnenrolledProcess_UnboundAssertion_NeverInvokesVerifierOrRestoresAdminContext(string verifierBehavior)
    {
        var processor = new CapturingWidgetProcessor();
        var verifierCalls = new ConcurrentQueue<DomainServiceAdministratorClaim>();
        var logs = new CapturingLoggerProvider();
        await using WebApplication app = await StartAsync(
            processor: processor,
            logs: logs,
            configureServices: services =>
                _ = services.AddSingleton<IDomainServiceAdministratorVerifier>(new DelegateVerifier(claim =>
                {
                    verifierCalls.Enqueue(claim);
                    if (verifierBehavior == "throw")
                    {
                        throw new InvalidOperationException("Verifier must not be called for unbound assertions.");
                    }

                    return true;
                })));

        using HttpRequestMessage request = ProcessRequest(
            Assertion([EventStoreWorkloadOperations.DomainServiceProcess]),
            adminFlag: true);

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        verifierCalls.ShouldBeEmpty();
        CommandEnvelope command = processor.Commands.ShouldHaveSingleItem();
        command.Extensions.ShouldNotBeNull();
        command.Extensions.ContainsKey(DomainServiceAdministratorAssertions.GlobalAdminExtensionKey).ShouldBeFalse();
        command.Extensions["keep"].ShouldBe("me");
        var removal = logs.Entries.Where(static entry => entry.EventId.Id == 5521).ShouldHaveSingleItem();
        removal.Level.ShouldBe(LogLevel.Warning);
        removal.Message.ShouldContain("SecurityEvent=WireAdminAssertionRemoved", Case.Sensitive);
    }

    /// <summary>
    /// Mismatched signed actor, tenant, or domain bindings fail closed with HTTP 403 before administrator membership
    /// lookup or domain processing runs, regardless of whether <c>actor:globalAdmin</c> is asserted.
    /// </summary>
    /// <param name="scenario">The mismatched binding shape.</param>
    /// <param name="adminFlag">Whether the wire administrator flag is present.</param>
    [Theory]
    [InlineData("mismatched-actor", true)]
    [InlineData("mismatched-actor", false)]
    [InlineData("case-mismatched-actor", true)]
    [InlineData("mismatched-tenant", true)]
    [InlineData("wildcard-tenant", true)]
    [InlineData("non-canonical-tenant", true)]
    [InlineData("reserved-tenant-for-public", true)]
    [InlineData("mismatched-domain", true)]
    public async Task UnenrolledProcess_MismatchedSignedBinding_FailsClosedBeforeVerifierAndProcessor(string scenario, bool adminFlag)
    {
        var processor = new CapturingWidgetProcessor();
        var verifierCalls = new ConcurrentQueue<DomainServiceAdministratorClaim>();
        var logs = new CapturingLoggerProvider();
        await using WebApplication app = await StartAsync(
            processor: processor,
            logs: logs,
            configureServices: services =>
                _ = services.AddSingleton<IDomainServiceAdministratorVerifier>(new DelegateVerifier(claim =>
                {
                    verifierCalls.Enqueue(claim);
                    return true;
                })));

        var bindings = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] = "tenant-a",
            [EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType] = "widget",
            [EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType] = "acting-user",
        };
        switch (scenario)
        {
            case "mismatched-actor":
                bindings[EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType] = "other-user";
                break;
            case "case-mismatched-actor":
                bindings[EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType] = "ACTING-USER";
                break;
            case "mismatched-tenant":
                bindings[EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] = "tenant-b";
                break;
            case "wildcard-tenant":
                bindings[EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] = "*";
                break;
            case "non-canonical-tenant":
                bindings[EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] = "Tenant-A";
                break;
            case "reserved-tenant-for-public":
                bindings[EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] = TenantCanonicalizer.ReservedStorageTenant;
                break;
            case "mismatched-domain":
                bindings[EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType] = "gadget";
                break;
        }

        using HttpRequestMessage request = ProcessRequest(
            Assertion([EventStoreWorkloadOperations.DomainServiceProcess], extraClaims: bindings),
            adminFlag: adminFlag);

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, scenario);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBeEmpty();
        verifierCalls.ShouldBeEmpty();
        processor.Commands.ShouldBeEmpty();
        string denial = logs.Messages.Where(static message => message.Contains(
            "Reason=" + WorkloadAuthenticationReasons.BindingMismatch,
            StringComparison.Ordinal)).ShouldHaveSingleItem();
        denial.ShouldContain("StatusCode=403", Case.Sensitive);
        denial.ShouldContain("Path=/process", Case.Sensitive);
        denial.ShouldContain("CorrelationId=story-5-5-domain", Case.Sensitive);
    }

    /// <summary>
    /// Blank or duplicate signed actor bindings are rejected before reaching the endpoint, administrator verifier, or
    /// domain processor.
    /// </summary>
    /// <param name="scenario">The malformed binding shape.</param>
    [Theory]
    [InlineData("blank-actor")]
    [InlineData("duplicate-actor-identical")]
    [InlineData("duplicate-actor-conflicting")]
    public async Task UnenrolledProcess_MalformedOrDuplicateSignedActorBinding_IsRejectedBeforeVerifierAndProcessor(string scenario)
    {
        var processor = new CapturingWidgetProcessor();
        var verifierCalls = new ConcurrentQueue<DomainServiceAdministratorClaim>();
        await using WebApplication app = await StartAsync(
            processor: processor,
            configureServices: services =>
                _ = services.AddSingleton<IDomainServiceAdministratorVerifier>(new DelegateVerifier(claim =>
                {
                    verifierCalls.Enqueue(claim);
                    return true;
                })));

        object actorClaim = scenario switch
        {
            "blank-actor" => "   ",
            "duplicate-actor-identical" => new[] { "acting-user", "acting-user" },
            "duplicate-actor-conflicting" => new[] { "acting-user", "other-user" },
            _ => throw new ArgumentOutOfRangeException(nameof(scenario)),
        };

        using HttpRequestMessage request = ProcessRequest(
            Assertion(
                [EventStoreWorkloadOperations.DomainServiceProcess],
                extraClaims: new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    [EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType] = actorClaim,
                }),
            adminFlag: true);

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, scenario);
        verifierCalls.ShouldBeEmpty();
        processor.Commands.ShouldBeEmpty();
    }

    /// <summary>
    /// Authenticated direct and delegated commands carrying a matching signed actor binding (including platform
    /// <c>system</c> tenant commands) invoke the administrator verifier and restore <c>actor:globalAdmin</c>.
    /// </summary>
    /// <param name="delegated">Whether the command carries authenticated gateway delegation metadata.</param>
    /// <param name="tenantId">The target tenant identifier.</param>
    [Theory]
    [InlineData(false, "tenant-a")]
    [InlineData(true, "tenant-a")]
    [InlineData(true, "system")]
    public async Task UnenrolledProcess_AuthenticatedDirectAndDelegatedCommands_RestoreAdminContext(bool delegated, string tenantId)
    {
        var processor = new CapturingWidgetProcessor();
        var verifierCalls = new ConcurrentQueue<DomainServiceAdministratorClaim>();
        await using WebApplication app = await StartAsync(
            processor: processor,
            configureServices: services =>
                _ = services.AddSingleton<IDomainServiceAdministratorVerifier>(new DelegateVerifier(claim =>
                {
                    verifierCalls.Enqueue(claim);
                    return string.Equals(claim.UserId, "admin-user", StringComparison.Ordinal);
                })));

        var extensions = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["keep"] = "me",
            [DomainServiceAdministratorAssertions.GlobalAdminExtensionKey] = "true",
        };
        if (delegated)
        {
            extensions[EventStoreGatewayVerifiedOrigin.ExtensionKey] = "tenants";
            extensions[EventStoreGatewayVerifiedOrigin.ActorExtensionKey] = "admin-user";
        }

        CommandEnvelope envelope = CreateCommand(tenantId, "widget", "admin-user", extensions);
        Dictionary<string, object> bindings = CommandActorAuthorityBinding.Bind(envelope)
            .ToDictionary(static pair => pair.Key, static pair => (object)pair.Value, StringComparer.Ordinal);
        using HttpRequestMessage request = CreateProcessRequest(
            new DomainServiceRequest(envelope, CurrentState: null),
            Assertion([EventStoreWorkloadOperations.DomainServiceProcess], extraClaims: bindings));

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        DomainServiceAdministratorClaim claim = verifierCalls.ShouldHaveSingleItem();
        claim.TenantId.ShouldBe(tenantId);
        claim.Domain.ShouldBe("widget");
        claim.UserId.ShouldBe("admin-user");
        CommandEnvelope dispatched = processor.Commands.ShouldHaveSingleItem();
        dispatched.Extensions.ShouldNotBeNull();
        dispatched.Extensions[DomainServiceAdministratorAssertions.GlobalAdminExtensionKey].ShouldBe("true");
        dispatched.Extensions["keep"].ShouldBe("me");
        if (delegated)
        {
            dispatched.Extensions[EventStoreGatewayVerifiedOrigin.ExtensionKey].ShouldBe("tenants");
            dispatched.Extensions[EventStoreGatewayVerifiedOrigin.ActorExtensionKey].ShouldBe("admin-user");
        }
    }

    /// <summary>
    /// Workload-originated commands with missing, mismatched, orphaned, blank, or duplicate delegation metadata never
    /// invoke the administrator verifier and never restore <c>actor:globalAdmin</c>, even when signed
    /// <c>eventstore:bound-actor</c> matches <see cref="CommandEnvelope.UserId"/>.
    /// </summary>
    /// <param name="scenario">The invalid delegation-extension scenario.</param>
    [Theory]
    [InlineData("origin-without-actor")]
    [InlineData("actor-without-origin")]
    [InlineData("mismatched-verified-actor")]
    [InlineData("blank-verified-origin")]
    [InlineData("blank-verified-actor")]
    [InlineData("duplicate-case-variant-verified-actor")]
    [InlineData("duplicate-case-variant-verified-origin")]
    public async Task UnenrolledProcess_TamperedOrNonDelegatedWorkloadExtensions_NeverInvokeVerifierOrRestoreAdminContext(string scenario)
    {
        var processor = new CapturingWidgetProcessor();
        var verifierCalls = new ConcurrentQueue<DomainServiceAdministratorClaim>();
        await using WebApplication app = await StartAsync(
            processor: processor,
            configureServices: services =>
                _ = services.AddSingleton<IDomainServiceAdministratorVerifier>(new DelegateVerifier(claim =>
                {
                    verifierCalls.Enqueue(claim);
                    return true;
                })));

        var extensions = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [DomainServiceAdministratorAssertions.GlobalAdminExtensionKey] = "true",
        };
        switch (scenario)
        {
            case "origin-without-actor":
                extensions[EventStoreGatewayVerifiedOrigin.ExtensionKey] = "timesheets";
                break;
            case "actor-without-origin":
                extensions[EventStoreGatewayVerifiedOrigin.ActorExtensionKey] = "admin-user";
                break;
            case "mismatched-verified-actor":
                extensions[EventStoreGatewayVerifiedOrigin.ExtensionKey] = "tenants";
                extensions[EventStoreGatewayVerifiedOrigin.ActorExtensionKey] = "other-user";
                break;
            case "blank-verified-origin":
                extensions[EventStoreGatewayVerifiedOrigin.ExtensionKey] = "   ";
                extensions[EventStoreGatewayVerifiedOrigin.ActorExtensionKey] = "admin-user";
                break;
            case "blank-verified-actor":
                extensions[EventStoreGatewayVerifiedOrigin.ExtensionKey] = "tenants";
                extensions[EventStoreGatewayVerifiedOrigin.ActorExtensionKey] = "   ";
                break;
            case "duplicate-case-variant-verified-actor":
                extensions[EventStoreGatewayVerifiedOrigin.ExtensionKey] = "tenants";
                extensions[EventStoreGatewayVerifiedOrigin.ActorExtensionKey] = "admin-user";
                extensions["EventStore:Verified-Actor"] = "other-user";
                break;
            case "duplicate-case-variant-verified-origin":
                extensions[EventStoreGatewayVerifiedOrigin.ExtensionKey] = "tenants";
                extensions["EventStore:Verified-Origin"] = "other-workload";
                extensions[EventStoreGatewayVerifiedOrigin.ActorExtensionKey] = "admin-user";
                break;
        }

        CommandEnvelope envelope = CreateCommand("tenant-a", "widget", "admin-user", extensions);
        Dictionary<string, object> bindings = CommandActorAuthorityBinding.Bind(envelope)
            .ToDictionary(static pair => pair.Key, static pair => (object)pair.Value, StringComparer.Ordinal);
        using HttpRequestMessage request = CreateProcessRequest(
            new DomainServiceRequest(envelope, CurrentState: null),
            Assertion([EventStoreWorkloadOperations.DomainServiceProcess], extraClaims: bindings));

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, scenario);
        verifierCalls.ShouldBeEmpty();
        CommandEnvelope dispatched = processor.Commands.ShouldHaveSingleItem();
        (dispatched.Extensions?.ContainsKey(DomainServiceAdministratorAssertions.GlobalAdminExtensionKey) ?? false).ShouldBeFalse();
    }

    /// <summary>
    /// Enrolled complete-source domains restore administrator context for verified direct and delegated commands, and
    /// deny tampered actors before calling the administrator verifier or processor.
    /// </summary>
    /// <param name="scenario">The complete-source command scenario.</param>
    [Theory]
    [InlineData("valid-direct")]
    [InlineData("valid-delegated")]
    [InlineData("tampered-actor")]
    public async Task EnrolledCompleteSourceProcess_VerifiesSignedSourceBeforeMembershipLookup(string scenario)
    {
        var processor = new CapturingWidgetProcessor();
        var verifierCalls = new ConcurrentQueue<DomainServiceAdministratorClaim>();
        await using WebApplication app = await StartAsync(
            processor: processor,
            configureServices: services =>
            {
                _ = services.AddEventStoreCompleteCommandSourceVerification(Caller, ["widget"]);
                _ = services.AddSingleton<IDomainServiceAdministratorVerifier>(new DelegateVerifier(claim =>
                {
                    verifierCalls.Enqueue(claim);
                    return true;
                }));
            });

        var extensions = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["keep"] = "me",
            [DomainServiceAdministratorAssertions.GlobalAdminExtensionKey] = "true",
        };
        if (scenario == "valid-delegated")
        {
            extensions[EventStoreGatewayVerifiedOrigin.ExtensionKey] = "tenants";
            extensions[EventStoreGatewayVerifiedOrigin.ActorExtensionKey] = "admin-user";
        }

        CommandEnvelope envelope = CreateCommand("tenant-a", "widget", "admin-user", extensions);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        NativeSourceProof proof = NativeSourceProofCodec.CreateSeed(envelope.AggregateIdentity, UniqueIdHelper.GenerateSortableUniqueStringId());
        var completeSource = new CompleteCommandSource(
            envelope.AggregateIdentity,
            "epoch-1",
            now.AddSeconds(-5),
            now.AddMinutes(2),
            proof,
            []);
        var signedRequest = new DomainServiceRequest(envelope, new DomainServiceCurrentState(null, [], 0, 0))
        {
            CompleteSource = completeSource,
        };
        Dictionary<string, object> bindings = CommandSourceAuthorityBinding.Bind(signedRequest)
            .ToDictionary(static pair => pair.Key, static pair => (object)pair.Value, StringComparer.Ordinal);
        DomainServiceRequest wireRequest = scenario == "tampered-actor"
            ? signedRequest with { Command = signedRequest.Command with { UserId = "spoofed-admin" } }
            : signedRequest;

        using HttpRequestMessage request = CreateProcessRequest(
            wireRequest,
            Assertion([EventStoreWorkloadOperations.DomainServiceProcess], extraClaims: bindings));

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        if (scenario == "tampered-actor")
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            verifierCalls.ShouldBeEmpty();
            processor.Commands.ShouldBeEmpty();
            return;
        }

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        verifierCalls.ShouldHaveSingleItem().UserId.ShouldBe("admin-user");
        CommandEnvelope dispatched = processor.Commands.ShouldHaveSingleItem();
        dispatched.Extensions.ShouldNotBeNull();
        dispatched.Extensions[DomainServiceAdministratorAssertions.GlobalAdminExtensionKey].ShouldBe("true");
    }

    /// <summary>
    /// Pre-admission <c>POST /process/authorize</c> applies the same actor-binding gate before administrator
    /// membership lookups and admission stages.
    /// </summary>
    /// <param name="scenario">The authorization route scenario.</param>
    [Theory]
    [InlineData("unbound")]
    [InlineData("mismatched")]
    [InlineData("bound")]
    public async Task ProcessAuthorize_EnforcesActorBindingBeforeMembershipLookupAndAdmission(string scenario)
    {
        var verifierCalls = new ConcurrentQueue<DomainServiceAdministratorClaim>();
        var stageObservedAdmin = new ConcurrentQueue<bool>();
        IDomainServiceAdmissionStage stage = Substitute.For<IDomainServiceAdmissionStage>();
        _ = stage.Name.Returns("actor-binding-probe");
        _ = stage.EvaluateAsync(Arg.Any<DomainServiceAdmissionContext>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                CommandEnvelope observed = call.Arg<DomainServiceAdmissionContext>().Command;
                bool hasAdmin = observed.Extensions?.TryGetValue(DomainServiceAdministratorAssertions.GlobalAdminExtensionKey, out string? value) == true
                    && value == "true";
                stageObservedAdmin.Enqueue(hasAdmin);
                return Task.FromResult(DomainServiceAdmissionResult.Accepted());
            });
        await using WebApplication app = await StartAsync(
            configureServices: services =>
            {
                _ = services.AddSingleton(stage);
                _ = services.AddSingleton<IDomainServiceAdministratorVerifier>(new DelegateVerifier(claim =>
                {
                    verifierCalls.Enqueue(claim);
                    return true;
                }));
            });

        CommandEnvelope envelope = CreateCommand(
            "tenant-a",
            "widget",
            "admin-user",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [DomainServiceAdministratorAssertions.GlobalAdminExtensionKey] = "true",
            });
        Dictionary<string, object>? bindings = scenario switch
        {
            "unbound" => null,
            "mismatched" => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                [EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType] = "other-user",
            },
            "bound" => CommandActorAuthorityBinding.Bind(envelope)
                .ToDictionary(static pair => pair.Key, static pair => (object)pair.Value, StringComparer.Ordinal),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario)),
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, CommandPreAdmissionAuthorizationContract.Route)
        {
            Content = JsonContent.Create(new DomainServiceRequest(envelope, CurrentState: null), options: JsonSerializerOptions.Web),
        };
        AddInternalHeaders(request, Assertion([EventStoreWorkloadOperations.DomainServiceProcess], extraClaims: bindings), [ChannelToken]);

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        if (scenario == "mismatched")
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            response.Headers.TryGetValues(CommandPreAdmissionAuthorizationContract.DenialHeaderName, out IEnumerable<string>? denialValues).ShouldBeTrue();
            denialValues!.ShouldBe([CommandPreAdmissionAuthorizationContract.DenialHeaderValue]);
            verifierCalls.ShouldBeEmpty();
            stageObservedAdmin.ShouldBeEmpty();
            return;
        }

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        if (scenario == "unbound")
        {
            verifierCalls.ShouldBeEmpty();
            stageObservedAdmin.ShouldHaveSingleItem().ShouldBeFalse();
        }
        else
        {
            verifierCalls.ShouldHaveSingleItem().UserId.ShouldBe("admin-user");
            stageObservedAdmin.ShouldHaveSingleItem().ShouldBeTrue();
        }
    }

    /// <summary>
    /// Direct calls to <see cref="DomainServiceAdministratorAssertions.RebuildAsync(IServiceProvider, DomainServiceRequest, CancellationToken)"/>
    /// fail closed without calling verifiers when HTTP context, workload authentication, process operation, actor
    /// binding, or complete-source proof is absent, malformed, or forged.
    /// </summary>
    /// <param name="scenario">The untrusted principal or request state.</param>
    [Theory]
    [InlineData("no-http-context")]
    [InlineData("unauthenticated-identity")]
    [InlineData("wrong-scheme")]
    [InlineData("missing-workload-claim")]
    [InlineData("missing-operation")]
    [InlineData("missing-bound-actor")]
    [InlineData("blank-bound-actor")]
    [InlineData("duplicate-bound-actor-split-identities")]
    [InlineData("unverified-complete-source")]
    public async Task DirectRebuildAsync_UnverifiedActorContext_FailsClosedWithoutCallingVerifier(string scenario)
    {
        var verifierCalls = new ConcurrentQueue<DomainServiceAdministratorClaim>();
        CommandEnvelope envelope = CreateCommand(
            "tenant-a",
            "widget",
            "admin-user",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [DomainServiceAdministratorAssertions.GlobalAdminExtensionKey] = "true",
            });
        DomainServiceRequest request = new(envelope, CurrentState: null);
        var services = new ServiceCollection();
        _ = services.AddSingleton<IDomainServiceAdministratorVerifier>(new DelegateVerifier(claim =>
        {
            verifierCalls.Enqueue(claim);
            return true;
        }));

        if (scenario != "no-http-context")
        {
            ClaimsPrincipal principal = scenario switch
            {
                "unauthenticated-identity" => new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, Caller),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceProcess),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, "admin-user"),
                ])),
                "wrong-scheme" => new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, Caller),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceProcess),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, "admin-user"),
                ], EventStoreWorkloadAuthenticationDefaults.SidecarChannelScheme)),
                "missing-workload-claim" => new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceProcess),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, "admin-user"),
                ], EventStoreWorkloadAuthenticationDefaults.WorkloadScheme)),
                "missing-operation" => new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, Caller),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceQuery),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, "admin-user"),
                ], EventStoreWorkloadAuthenticationDefaults.WorkloadScheme)),
                "missing-bound-actor" => new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, Caller),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceProcess),
                ], EventStoreWorkloadAuthenticationDefaults.WorkloadScheme)),
                "blank-bound-actor" => new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, Caller),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceProcess),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, "   "),
                ], EventStoreWorkloadAuthenticationDefaults.WorkloadScheme)),
                "duplicate-bound-actor-split-identities" => new ClaimsPrincipal(
                [
                    new ClaimsIdentity(
                    [
                        new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, Caller),
                        new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceProcess),
                        new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, "admin-user"),
                    ], EventStoreWorkloadAuthenticationDefaults.WorkloadScheme),
                    new ClaimsIdentity(
                    [
                        new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, "admin-user"),
                    ], "OtherScheme"),
                ]),
                "unverified-complete-source" => new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, Caller),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceProcess),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, "admin-user"),
                ], EventStoreWorkloadAuthenticationDefaults.WorkloadScheme)),
                _ => throw new ArgumentOutOfRangeException(nameof(scenario)),
            };

            if (scenario == "unverified-complete-source")
            {
                DateTimeOffset now = DateTimeOffset.UtcNow;
                NativeSourceProof proof = NativeSourceProofCodec.CreateSeed(envelope.AggregateIdentity, UniqueIdHelper.GenerateSortableUniqueStringId());
                request = request with
                {
                    CompleteSource = new CompleteCommandSource(
                        envelope.AggregateIdentity,
                        "epoch-1",
                        now.AddSeconds(-5),
                        now.AddMinutes(2),
                        proof,
                        []),
                };
            }

            _ = services.AddSingleton<IHttpContextAccessor>(new HttpContextAccessor
            {
                HttpContext = new DefaultHttpContext { User = principal },
            });
        }

        await using ServiceProvider provider = services.BuildServiceProvider();
        DomainServiceRequest rebuilt = await DomainServiceAdministratorAssertions.RebuildAsync(
            provider,
            request,
            TestContext.Current.CancellationToken);

        verifierCalls.ShouldBeEmpty();
        (rebuilt.Command.Extensions?.ContainsKey(DomainServiceAdministratorAssertions.GlobalAdminExtensionKey) ?? false).ShouldBeFalse();
    }

    private static CommandEnvelope CreateCommand(
        string tenantId,
        string domain,
        string userId,
        Dictionary<string, string>? extensions)
        => new(
            MessageId: UniqueIdHelper.GenerateSortableUniqueStringId(),
            TenantId: tenantId,
            Domain: domain,
            AggregateId: "widget-1",
            CommandType: nameof(CreateWidget),
            Payload: JsonSerializer.SerializeToUtf8Bytes(new CreateWidget()),
            CorrelationId: "corr-qs1",
            CausationId: null,
            UserId: userId,
            Extensions: extensions);

    private static HttpRequestMessage CreateProcessRequest(DomainServiceRequest body, string assertion)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/process")
        {
            Content = JsonContent.Create(body, options: JsonSerializerOptions.Web),
        };
        AddInternalHeaders(request, assertion, [ChannelToken]);
        return request;
    }
}
