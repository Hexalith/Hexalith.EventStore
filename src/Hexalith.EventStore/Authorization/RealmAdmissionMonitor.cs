namespace Hexalith.EventStore.Authorization;

/// <summary>Trusted host adapter for a verified realm snapshot and its contiguous admin-event feed.</summary>
/// <remarks>The source must verify the realm identity and supply source observation times.
/// Signal loss of authority by ending or faulting the stream immediately.</remarks>
public interface IRealmAdmissionSource
{
    /// <summary>Opens a live subscription starting immediately after the returned snapshot cursor.</summary>
    Task<RealmAdmissionSnapshot> OpenAsync(string issuer, CancellationToken cancellationToken);
}

/// <summary>Memberships observed at the cursor with a gap-free continuation for this issuer.</summary>
public sealed record RealmAdmissionSnapshot(string Issuer, long Position, DateTimeOffset Observed,
    IReadOnlyList<(string Actor, string Group)> Memberships, IAsyncEnumerable<RealmAdmissionChange> Changes);

/// <summary>One verified mutation, or a caught-up heartbeat with null actor, null group and granted false.</summary>
public sealed record RealmAdmissionChange(long Position, DateTimeOffset Observed, string? Actor, string? Group, bool Granted);

/// <summary>Revokes local grants on disconnect, cancellation, invalid source data or observer failure.</summary>
internal sealed class RealmAdmissionMonitor(RealmAdmission admission, RealmAdmissionProjection projection,
    ILogger<RealmAdmissionMonitor> logger, IRealmAdmissionSource? source = null) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (admission.Issuer is not { } issuer || source is null) return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ObserveAsync(source, issuer, projection, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception)
            {
                // Source failures may carry sensitive upstream diagnostics. Never forward them to logs.
                logger.LogWarning("Realm admission source unavailable. All grants invalidated.");
            }
            await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken).ConfigureAwait(false);
        }
    }

    /// <summary>Consumes a single subscription. Every new connection requires a fresh snapshot.</summary>
    internal static async Task ObserveAsync(IRealmAdmissionSource source, string issuer,
        RealmAdmissionProjection projection, CancellationToken token)
    {
        projection.Invalidate();
        try
        {
            var snapshot = await source.OpenAsync(issuer, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (snapshot.Issuer != issuer || snapshot.Changes is null)
                throw new InvalidOperationException("Invalid realm admission source.");
            projection.Rebuild(snapshot.Position, snapshot.Observed, snapshot.Memberships);
            await foreach (var update in snapshot.Changes.WithCancellation(token).ConfigureAwait(false))
            {
                token.ThrowIfCancellationRequested();
                projection.Apply(update.Position, update.Observed, update.Actor, update.Group, update.Granted);
            }
        }
        finally
        {
            projection.Invalidate();
        }
    }
}
