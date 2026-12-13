using Hexalith.EventStore.Client.Processes;
using Hexalith.EventStore.Client.Reminders;

namespace Hexalith.EventStore.DomainService.Tests.Fixtures;

/// <summary>
/// Test catalog whose constructor can fail on demand to exercise DI activation failure containment.
/// </summary>
internal sealed class ThrowingReminderTargetCatalog : IReminderTargetCatalog
{
    private readonly IReminderTargetCatalog _inner;

    /// <summary>
    /// Initializes a new instance of the <see cref="ThrowingReminderTargetCatalog"/> class.
    /// </summary>
    /// <param name="gate">Controls whether construction throws and supplies the inner catalog when healthy.</param>
    public ThrowingReminderTargetCatalog(ThrowingReminderTargetCatalogGate gate)
    {
        ArgumentNullException.ThrowIfNull(gate);
        if (gate.ShouldThrow())
        {
            throw new InvalidOperationException("Synthetic catalog constructor secret.");
        }

        _inner = gate.Inner;
    }

    /// <inheritdoc/>
    public Task<ProcessSourcePage> ListAsync(string? afterKey, int maxCount, CancellationToken cancellationToken = default)
        => _inner.ListAsync(afterKey, maxCount, cancellationToken);
}
