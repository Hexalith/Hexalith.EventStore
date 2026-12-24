namespace Hexalith.EventStore.Authorization;

/// <summary>Sanitized observations for one request in the approved sequence.</summary>
/// <param name="Run">Opaque host run reference.</param>
/// <param name="Start">Isolated start number.</param>
/// <param name="Case">One-based index in the fixed case list.</param>
/// <param name="Decision">Verified decision.</param>
/// <param name="MetadataReads">Ownership lookups.</param>
/// <param name="PayloadReads">Command archive reads.</param>
/// <param name="StatusReads">Status fetches.</param>
/// <param name="StreamMetadataReads">Requested stream metadata calls, excluding independent snapshots.</param>
/// <param name="StreamReads">Requested stream range calls.</param>
/// <param name="Dispatches">Command actor invocations.</param>
/// <param name="Appends">Committed sequence increments over all isolated addresses.</param>
/// <param name="HeadsEqual">Per-address equality in host selection order.</param>
public sealed record RestrictedGatewayEffects(Guid Run, int Start, int Case, RestrictedGatewayCase Decision,
    int MetadataReads, int PayloadReads, int StatusReads, int StreamMetadataReads, int StreamReads,
    int Dispatches, long Appends, IReadOnlyList<bool> HeadsEqual);
