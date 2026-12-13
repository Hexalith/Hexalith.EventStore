using Hexalith.EventStore.Client.Reminders;

namespace Hexalith.EventStore.DomainService.Tests.Fixtures;

/// <summary>
/// Shared toggle for <see cref="ThrowingReminderTargetCatalog"/> constructor failure injection.
/// </summary>
/// <param name="inner">The catalog implementation used when construction succeeds.</param>
internal sealed class ThrowingReminderTargetCatalogGate(IReminderTargetCatalog inner)
{
    private int _failuresRemaining;

    /// <summary>Gets the inner catalog used once construction succeeds.</summary>
    public IReminderTargetCatalog Inner { get; } = inner ?? throw new ArgumentNullException(nameof(inner));

    /// <summary>Gets or sets the number of upcoming constructions that will throw.</summary>
    public int FailuresRemaining
    {
        get => Volatile.Read(ref _failuresRemaining);
        set => Volatile.Write(ref _failuresRemaining, value);
    }

    /// <summary>Consumes one pending constructor failure, if any.</summary>
    /// <returns><see langword="true"/> when the caller should throw.</returns>
    public bool ShouldThrow()
    {
        while (true)
        {
            int current = Volatile.Read(ref _failuresRemaining);
            if (current <= 0)
            {
                return false;
            }

            if (Interlocked.CompareExchange(ref _failuresRemaining, current - 1, current) == current)
            {
                return true;
            }
        }
    }
}
