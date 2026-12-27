using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Admin.Server.Configuration;

/// <summary>
/// Validates <see cref="AdminServerOptions"/> at startup to fail fast on misconfiguration.
/// </summary>
public sealed class AdminServerOptionsValidator : IValidateOptions<AdminServerOptions> {
    /// <inheritdoc/>
    public ValidateOptionsResult Validate(string? name, AdminServerOptions options) {
        ArgumentNullException.ThrowIfNull(options);

        List<string>? failures = null;

        if (string.IsNullOrWhiteSpace(options.StateStoreName)) {
            (failures ??= []).Add($"{nameof(options.StateStoreName)} must not be empty.");
        }

        if (string.IsNullOrWhiteSpace(options.EventStoreAppId)) {
            (failures ??= []).Add($"{nameof(options.EventStoreAppId)} must not be empty.");
        }

        if (string.IsNullOrWhiteSpace(options.OperationsAppId)) {
            (failures ??= []).Add($"{nameof(options.OperationsAppId)} must not be empty.");
        }

        if (string.IsNullOrWhiteSpace(options.TenantServiceAppId)) {
            (failures ??= []).Add($"{nameof(options.TenantServiceAppId)} must not be empty.");
        }

        if (options.MaxTimelineEvents <= 0) {
            (failures ??= []).Add($"{nameof(options.MaxTimelineEvents)} must be greater than zero.");
        }

        if (options.ServiceInvocationTimeoutSeconds <= 0) {
            (failures ??= []).Add($"{nameof(options.ServiceInvocationTimeoutSeconds)} must be greater than zero.");
        }

        if (options.MaxHealthHistoryEntriesPerQuery <= 0) {
            (failures ??= []).Add($"{nameof(options.MaxHealthHistoryEntriesPerQuery)} must be greater than zero.");
        }

        if (options.MaxBlameEvents <= 0) {
            (failures ??= []).Add($"{nameof(options.MaxBlameEvents)} must be greater than zero.");
        }

        if (options.MaxBlameFields <= 0) {
            (failures ??= []).Add($"{nameof(options.MaxBlameFields)} must be greater than zero.");
        }

        if (options.MaxBisectSteps <= 0) {
            (failures ??= []).Add($"{nameof(options.MaxBisectSteps)} must be greater than zero.");
        }

        if (options.MaxBisectFields <= 0) {
            (failures ??= []).Add($"{nameof(options.MaxBisectFields)} must be greater than zero.");
        }

        if (options.AuditPersistenceTimeoutSeconds is < 1 or > 30) {
            (failures ??= []).Add($"{nameof(options.AuditPersistenceTimeoutSeconds)} must be between 1 and 30.");
        }

        if (options.AuditExecutionLeaseSeconds is < 5 or > 300) {
            (failures ??= []).Add($"{nameof(options.AuditExecutionLeaseSeconds)} must be between 5 and 300.");
        }

        if (options.AuditRetentionDays is < 30 or > 3_650) {
            (failures ??= []).Add($"{nameof(options.AuditRetentionDays)} must be between 30 and 3650.");
        }

        if (options.AuditReconciliationIntervalSeconds is < 5 or > 3_600) {
            (failures ??= []).Add($"{nameof(options.AuditReconciliationIntervalSeconds)} must be between 5 and 3600.");
        }

        if (options.AuditReconciliationMinAgeSeconds < 0) {
            (failures ??= []).Add($"{nameof(options.AuditReconciliationMinAgeSeconds)} must be non-negative.");
        }

        if (options.MaxAuditPageSize is <= 0 or > 500) {
            (failures ??= []).Add($"{nameof(options.MaxAuditPageSize)} must be between 1 and 500.");
        }

        if (options.MaxAuditExportRecords is <= 0 or > 2_000) {
            (failures ??= []).Add($"{nameof(options.MaxAuditExportRecords)} must be between 1 and 2000.");
        }

        return failures is null
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
