namespace Hexalith.EventStore.Admin.Abstractions.Models.Storage;

/// <summary>
/// Per-family outcome summary produced by a storage index rebuild run.
/// </summary>
/// <param name="FamilyName">The logical storage index family name.</param>
/// <param name="Status">The rebuild status for this family.</param>
/// <param name="TenantsRebuilt">Number of tenant scopes durably written in the versioned namespace.</param>
/// <param name="GlobalRebuilt">Whether the disjoint global scope key was durably written.</param>
/// <param name="RepopulationGuidance">Operator guidance when the family or a tenant scope has no authoritative source and must be repopulated.</param>
public sealed record StorageIndexFamilyRebuildReport(
    string FamilyName,
    StorageIndexFamilyStatus Status,
    int TenantsRebuilt,
    bool GlobalRebuilt,
    string? RepopulationGuidance);
