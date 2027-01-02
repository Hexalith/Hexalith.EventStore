using System.Text;

namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>Options controlling atomic bounded private intent, delegation provenance, confirmation, and expected aggregate stream version guards during admission.</summary>
public sealed record DurableTaskGuardedAdmissionOptions
{
    /// <summary>Gets the optional bounded private workflow intent persisted atomically with the task admission.</summary>
    public DurableTaskPrivateIntent? PrivateIntent { get; init; }

    /// <summary>Gets the optional bounded, opaque, non-bearer delegation provenance persisted atomically with the task admission.</summary>
    public DurableTaskDelegationProvenance? DelegationProvenance { get; init; }

    /// <summary>Gets the optional aggregate stream head version that must match atomically when admitting a new task.</summary>
    /// <remarks>When specified, new admission requires a <see cref="Client.Projections.ReadModelBatchStoreProfile.TransactionQualified"/> store and never falls back to a non-atomic write. Authorized retries for an already-admitted idempotency key bypass this check and return the original task.</remarks>
    public DurableTaskExpectedStreamVersion? ExpectedStreamVersion { get; init; }

    /// <summary>Gets the optional opaque confirmation token when the admission authority requires interactive confirmation.</summary>
    public string? ConfirmationToken { get; init; }

    /// <summary>Gets the optional combined UTF-8 byte ceiling across <see cref="PrivateIntent"/> and <see cref="DelegationProvenance"/>.</summary>
    public int? MaxCombinedPrivateBytes { get; init; }

    /// <summary>Validates all configured admission options before any storage access without disclosing private values.</summary>
    public void Validate()
    {
        PrivateIntent?.Validate();
        DelegationProvenance?.Validate();
        ExpectedStreamVersion?.Validate();

        if (MaxCombinedPrivateBytes is { } combinedLimit)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(combinedLimit);
            int totalBytes = (PrivateIntent is null ? 0 : Encoding.UTF8.GetByteCount(PrivateIntent.Payload))
                + (DelegationProvenance is null ? 0 : Encoding.UTF8.GetByteCount(DelegationProvenance.Payload));
            if (totalBytes > combinedLimit)
            {
                throw new ArgumentException(
                    $"The combined Durable Task private intent and delegation provenance exceed the maximum permitted size of {combinedLimit} UTF-8 bytes.",
                    nameof(MaxCombinedPrivateBytes));
            }
        }
    }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("HasPrivateIntent = ");
        builder.Append(PrivateIntent is not null);
        builder.Append(", HasDelegationProvenance = ");
        builder.Append(DelegationProvenance is not null);
        builder.Append(", ExpectedStreamVersion = ");
        builder.Append(ExpectedStreamVersion);
        builder.Append(", HasConfirmationToken = ");
        builder.Append(!string.IsNullOrEmpty(ConfirmationToken));
        builder.Append(", MaxCombinedPrivateBytes = ");
        builder.Append(MaxCombinedPrivateBytes);
        return true;
    }
}
