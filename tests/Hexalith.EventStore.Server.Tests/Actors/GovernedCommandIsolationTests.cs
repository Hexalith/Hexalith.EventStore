using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Pipeline;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.Governed;
using Hexalith.EventStore.Server.Pipeline.Commands;

using Hexalith.EventStore.ServiceDefaults;
using Hexalith.EventStore.ServiceDefaults.Tests;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using NSubstitute;
using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Actors;

/// <summary>Exercises the closed ingress and owner boundaries without enabling ordinary execution.</summary>
public sealed class GovernedCommandIsolationTests
{
    [Fact]
    public void BoundProofRejectsEveryChangedCoordinateAndCrossActionUse()
    {
        using var keys = RSA.Create(2048);
        var request = Request();
        string privateKey = Convert.ToBase64String(keys.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(keys.ExportSubjectPublicKeyInfo());
        DateTimeOffset issuedAt = DateTimeOffset.UtcNow;
        string proof = BoundGovernedCommandProof.Issue(request, "workload", privateKey, issuedAt, lookup: true);

        BoundGovernedCommandProof.Verify(request, proof, "workload", publicKey, issuedAt, lookup: true).ShouldBeTrue();
        BoundGovernedCommandProof.Verify(request, proof, "other-origin", publicKey, issuedAt, lookup: true).ShouldBeFalse();
        BoundGovernedCommandProof.Verify(request, proof, "workload", publicKey, issuedAt.AddSeconds(31), lookup: true).ShouldBeFalse();
        BoundGovernedCommandProof.Verify(request, proof, "workload", publicKey, issuedAt, lookup: false).ShouldBeFalse();

        GovernedCommandRequest[] different =
        [
            request with { Command = request.Command with { Tenant = "elsewhere" } },
            request with { Command = request.Command with { Domain = "elsewhere" } },
            request with { Command = request.Command with { AggregateId = "elsewhere" } },
            request with { Command = request.Command with { CommandType = "Other" } },
            request with { Command = request.Command with { Payload = JsonSerializer.SerializeToElement(new { delta = 2 }) } },
            request with { Command = request.Command with { CorrelationId = "different" } },
            request with { PrincipalId = "different" },
            request with { PrincipalType = "service" },
            request with { Contract = "contract-v2" },
            request with { OperationKey = "other-op" },
            request with { ExpectedRevision = 1 },
            request with { Evidence = JsonSerializer.SerializeToElement(new { evidence = "different" }) },
        ];
        foreach (var altered in different)
            BoundGovernedCommandProof.Verify(altered, proof, "workload", publicKey, issuedAt, lookup: true).ShouldBeFalse();
    }

    [Fact]
    public async Task ConfiguredDomainRefusesBeforeEvenAReplacementHandler()
    {
        var monitor = Substitute.For<IOptionsMonitor<OwnerCommandRefusalOptions>>();
        monitor.CurrentValue.Returns(new OwnerCommandRefusalOptions());
        var gate = new OwnerCommandRefusalBehavior(monitor, new GovernedCommandDomains(["governed"]));
        var request = new SubmitCommand("message", "tenant", "Governed", "aggregate", "Operation",
            "{}"u8.ToArray(), "correlation", "principal");
        bool ran = false;
        Task<SubmitCommandResult> Next(CancellationToken token)
        {
            ran = true;
            return Task.FromResult(new SubmitCommandResult("correlation"));
        }

        await Should.ThrowAsync<OwnerCommandRefusedException>(() => gate.Handle(request, Next, TestContext.Current.CancellationToken));
        ran.ShouldBeFalse();
        await gate.Handle(request with { Domain = "ordinary" }, Next, TestContext.Current.CancellationToken);
        ran.ShouldBeTrue();
    }

    [Fact]
    public async Task UnqualifiedContractDoesNotReadOrCommitThroughDapr()
    {
        var client = Substitute.For<DaprClient>();
        var authority = Substitute.For<IGovernedCommandAuthority>();
        var owner = new GovernedCommandOwner(client, authority, [], TimeProvider.System, new GovernedCommandDomains(["governed"]));
        var request = Request();
        foreach (bool lookup in new[] { false, true })
        {
            var result = await owner.ExecuteAsync(new(request, "workload"), lookup,
                static () => true, TestContext.Current.CancellationToken);
            result.Status.ShouldBe(GovernedCommandStatus.Refused);
            result.Receipt.ShouldBeNull();
        }
        client.ReceivedCalls().ShouldBeEmpty();
        authority.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task UnknownGovernedSubmitIsNotAutomaticallyRetriedByTheOwnedTransport()
    {
        int attempts = 0;
        var services = new ServiceCollection();
        services.AddHttpClient("governed-probe", client => client.BaseAddress = new Uri("http://gateway.invalid/"))
            .ConfigurePrimaryHttpMessageHandler(() => new BoundedInvocationResilienceCapture((_, _) =>
            {
                Interlocked.Increment(ref attempts);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                {
                    Content = JsonContent.Create(new GovernedCommandResponse(GovernedCommandStatus.Unknown)),
                });
            }))
            .AddEventStoreBoundedInvocationResilience();
        using var provider = services.BuildServiceProvider();
        using var transport = provider.GetRequiredService<IHttpClientFactory>().CreateClient("governed-probe");
        var assertions = Substitute.For<IEventStoreGatewayWorkloadAssertionSource>();
        assertions.IssueAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ValueTask.FromResult<string?>("fixture-assertion"));
        var client = new EventStoreGatewayClient(transport, Options.Create(new EventStoreGatewayClientOptions()), assertions);
        (await client.SendGovernedCommandAsync(Request(), "fixture-proof", cancellationToken: TestContext.Current.CancellationToken))
            .Status.ShouldBe(GovernedCommandStatus.Unknown);
        attempts.ShouldBe(1);
    }

    private static GovernedCommandRequest Request()
        => new(new("message", "tenant", "governed", "aggregate", "Operation", JsonSerializer.SerializeToElement(new { delta = 1 }),
                "correlation"),
            "principal", "human", "contract-v1", "operation", 0, JsonSerializer.SerializeToElement(new { evidence = "proof" }));
}
