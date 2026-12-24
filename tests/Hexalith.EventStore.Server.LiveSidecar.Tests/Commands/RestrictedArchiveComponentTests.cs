using Dapr.Client;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

using Microsoft.Extensions.Logging.Abstractions;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Commands;

/// <summary>Explicit, separately authorized qualification against a run-owned Dapr state component.</summary>
[Trait("Category", "LiveSidecar")]
public sealed class RestrictedArchiveComponentTests
{
    /// <summary>Requires immediate strong reads, atomic transaction outcomes, replacement and actual provider expiry.</summary>
    [Fact(Explicit = true)]
    public async Task RestrictedArchiveTransactionAndExpiry()
    {
        try
        {
            using var fixture = await RestrictedArchiveComponentFixture.OpenAsync(TestContext.Current.CancellationToken);
            await ProbeAsync(fixture);
        }
        catch (Exception)
        {
            throw new InvalidOperationException("Restricted archive component qualification withheld.");
        }
    }

    private static async Task ProbeAsync(RestrictedArchiveComponentFixture fixture)
    {
        var client = fixture.Client;
        var token = fixture.Token;
        var archive = new DaprCommandArchiveStore(client, fixture.Options, NullLogger<DaprCommandArchiveStore>.Instance);
        var status = new DaprCommandStatusStore(client, fixture.Options, NullLogger<DaprCommandStatusStore>.Instance);
        string id = "component-" + Guid.NewGuid().ToString("N");
        const string tenant = "archive-probe";
        var command = new ArchivedCommand(tenant, "orders", "first", "Place", "{}"u8.ToArray(), null,
            DateTimeOffset.UtcNow, id, id) { StatusEnrollment = Guid.NewGuid() };
        string key = CommandArchiveConstants.BuildKey(tenant, id);
        var cancelled = CommandStatusOwnership.Create(command, tenant, id, DateTimeOffset.MaxValue, Guid.NewGuid())!;
        using var stop = new CancellationTokenSource();
        stop.Cancel();
        try
        {
            await archive.WriteOwnedCommandAsync(command, cancelled.ArchiveId, stop.Token);
            throw new InvalidOperationException();
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        Require(await archive.ReadStatusOwnershipAsync(tenant, id, token) is null && await PayloadAbsentAsync(cancelled));

        string inflightId = "component-" + Guid.NewGuid().ToString("N");
        var upload = command with { MessageId = inflightId, CorrelationId = inflightId };
        var uploading = CommandStatusOwnership.Create(upload, tenant, inflightId, DateTimeOffset.MaxValue, Guid.NewGuid())!;
        using var inflightTransport = new InterruptedArchiveTransport(inFlight: true);
        using var inflightClient = fixture.CreateClient(inflightTransport);
        var inflight = new DaprCommandArchiveStore(inflightClient, fixture.Options, NullLogger<DaprCommandArchiveStore>.Instance);
        bool cancelledDuringUpload = false;
        try { await inflight.WriteOwnedCommandAsync(upload, uploading.ArchiveId, token); }
        catch (Exception) when (inflightTransport.Interrupted && !token.IsCancellationRequested) { cancelledDuringUpload = true; }
        Require(cancelledDuringUpload);
        await VerifyUploadAsync();

        var interrupted = CommandStatusOwnership.Create(command, tenant, id, DateTimeOffset.MaxValue, Guid.NewGuid())!;
        using var transport = new InterruptedArchiveTransport();
        using var disconnected = fixture.CreateClient(transport);
        var uncertain = new DaprCommandArchiveStore(disconnected, fixture.Options, NullLogger<DaprCommandArchiveStore>.Instance);
        bool lost = false;
        try { await uncertain.WriteOwnedCommandAsync(command, interrupted.ArchiveId, token); }
        catch (Exception) when (transport.Interrupted) { lost = true; }
        Require(lost);
        var first = await archive.ReadStatusOwnershipAsync(tenant, id, token);
        Require(transport.Interrupted && first?.Version == interrupted.Version && !await PayloadAbsentAsync(interrupted));

        var current = (await archive.WriteOwnedCommandAsync(command, Guid.NewGuid(), token))!;
        Require(current != first && await archive.ReadStatusOwnershipAsync(tenant, id, token) == current);
        Require((await archive.ReadOwnedCommandAsync(current, token))?.Payload.SequenceEqual(command.Payload) == true);
        Require((await archive.ReadCommandAsync(tenant, id, token))?.StatusEnrollment == command.StatusEnrollment);
        string address = CommandStatusOwnership.StatusAddress(id, current.Version);
        var completed = new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "first", 1,
            null, null, null, id, id) { Domain = "orders" };
        await status.WriteStatusAsync(tenant, address, completed, token);
        Require((await status.ObserveOwnedStatusAsync(current, token)).Record == completed);

        // Replace between lookup and fetch. Keep another receipt alive to test actual expiry.
        using var replacementTransport = new InterruptedArchiveTransport();
        using var replacementClient = fixture.CreateClient(replacementTransport);
        var replacement = new DaprCommandArchiveStore(replacementClient, fixture.Options, NullLogger<DaprCommandArchiveStore>.Instance);
        lost = false;
        try { await replacement.WriteCommandAsync(tenant, id, command with { StatusEnrollment = null, Payload = [1] }, token); }
        catch (Exception) when (replacementTransport.Interrupted) { lost = true; }
        Require(lost);
        await status.WriteStatusAsync(tenant, id, completed with { EventCount = 99 }, token);
        Require(await archive.ReadStatusOwnershipAsync(tenant, id, token) is null);
        Require((await archive.ReadCommandAsync(tenant, id, token))?.Payload is [1]);
        Require((await status.ObserveOwnedStatusAsync(current, token)).Record == completed);
        Require(!await current.IsCurrentAsync(archive, token));
        Require((await archive.ReadOwnedCommandAsync(current, token))?.Payload.SequenceEqual(command.Payload) == true);
        var unavailable = new DaprCommandStatusStore(disconnected, fixture.Options, NullLogger<DaprCommandStatusStore>.Instance);
        Require((await unavailable.ObserveOwnedStatusAsync(current, token)).Outcome == CommandStatusObservationOutcome.ReadFailed);
        var last = (await archive.WriteOwnedCommandAsync(command, Guid.NewGuid(), token))!;
        Require(await archive.ReadStatusOwnershipAsync(tenant, id, token) == last && !await PayloadAbsentAsync(last));

        await VerifyUploadAsync();
        await Task.Delay(TimeSpan.FromSeconds((double)fixture.Options.Value.TtlSeconds + 2), token);
        Require(await archive.ReadStatusOwnershipAsync(tenant, id, token) is null);
        Require(await archive.ReadStatusOwnershipAsync(tenant, inflightId, token) is null && await PayloadAbsentAsync(uploading));
        Require(await PayloadAbsentAsync(interrupted) && await PayloadAbsentAsync(current) && await PayloadAbsentAsync(last));
        Require(await client.GetStateAsync<ArchivedCommand>("statestore", key, ConsistencyMode.Strong, cancellationToken: token) is null);
        Require(await client.GetStateAsync<CommandStatusRecord>("statestore", CommandStatusConstants.BuildKey(tenant, address),
            ConsistencyMode.Strong, cancellationToken: token) is null);

        async Task VerifyUploadAsync()
        {
            var owner = await archive.ReadStatusOwnershipAsync(tenant, inflightId, token);
            var payload = await client.GetStateAsync<ArchivedCommand>("statestore", DaprCommandArchiveStore.VersionKey(uploading),
                ConsistencyMode.Strong, cancellationToken: token);
            Require(owner is null ? payload is null
                : owner.Version == uploading.Version && payload?.MessageId == inflightId && payload.Payload.SequenceEqual(upload.Payload));
        }

        async Task<bool> PayloadAbsentAsync(CommandStatusOwnership owner)
            => await client.GetStateAsync<ArchivedCommand>("statestore", DaprCommandArchiveStore.VersionKey(owner),
                ConsistencyMode.Strong, cancellationToken: token) is null;
    }

    private static void Require(bool observed)
    {
        if (!observed) throw new InvalidOperationException();
    }
}
