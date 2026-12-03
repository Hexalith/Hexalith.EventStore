using System.Text.Json;

using Dapr.Client;

namespace Hexalith.EventStore.Server.Governed;

/// <summary>Conditional tenant-partition writes against the separately qualified PostgreSQL state component.</summary>
internal sealed class DaprGovernedCommandStore(DaprClient client)
{
    internal async Task<bool> IsQualifiedAsync(GovernedCommandInstallation target, CancellationToken token)
    {
        DaprMetadata metadata = await client.GetMetadataAsync(token).ConfigureAwait(false);
        return metadata.Id == target.SidecarAppId
            && metadata.Extended.TryGetValue("daprRuntimeVersion", out string? version)
            && version == target.DaprRuntimeVersion
            && metadata.Components.Count(component => component.Name == target.Component
                && component.Type == "state.postgresql" && component.Version == "v1"
                && component.Capabilities.Contains("ETAG", StringComparer.OrdinalIgnoreCase)
                && component.Capabilities.Contains("TRANSACTIONAL", StringComparer.OrdinalIgnoreCase)) == 1;
    }

    internal async Task<GovernedStoreValue<T>> ReadAsync<T>(GovernedCommandInstallation target, string key,
        CancellationToken token) where T : class
    {
        (T? value, string? etag) = await client.GetStateAndETagAsync<T>(target.Component, Address(target, key),
            ConsistencyMode.Strong, Metadata(target), token).ConfigureAwait(false);
        if ((value is null) != string.IsNullOrEmpty(etag))
            throw new InvalidOperationException("The governed provider returned an unfenced value.");
        return new(value, etag);
    }

    internal Task CommitAsync(GovernedCommandInstallation target, IReadOnlyList<StateTransactionRequest> operations,
        CancellationToken token)
        => client.ExecuteStateTransactionAsync(target.Component, operations, Metadata(target), token);

    internal static StateTransactionRequest Write<T>(GovernedCommandInstallation target, string key, T value, string? etag)
        => new(Address(target, key), JsonSerializer.SerializeToUtf8Bytes(value, JsonSerializerOptions.Web),
            StateOperationType.Upsert, etag, Metadata(target), Options());

    internal static StateTransactionRequest Delete(GovernedCommandInstallation target, string key, string etag)
        => new(Address(target, key), [], StateOperationType.Delete, etag, Metadata(target), Options());

    private static StateOptions Options() => new()
    {
        Concurrency = ConcurrencyMode.FirstWrite,
        Consistency = ConsistencyMode.Strong,
    };

    internal static string Address(GovernedCommandInstallation target, string key)
        => "governed-command-v1/" + GovernedRecordCodec.Digest(new[] { target.Tenant, target.InstallationId, key });

    private static Dictionary<string, string> Metadata(GovernedCommandInstallation target)
        => new() { ["partitionKey"] = target.Tenant };
}
