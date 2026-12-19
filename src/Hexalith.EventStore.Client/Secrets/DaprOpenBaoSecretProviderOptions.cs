using Hexalith.EventStore.Contracts.Secrets;

namespace Hexalith.EventStore.Client.Secrets;

/// <summary>
/// Configures the EventStore-owned DAPR OpenBao secret provider.
/// </summary>
public sealed class DaprOpenBaoSecretProviderOptions
{
    /// <summary>Gets or sets the canonical DAPR secret-store component name (must remain <c>openbao</c>).</summary>
    public string StoreName { get; set; } = SecretMapDescriptor.CanonicalOpenBaoStoreName;

    /// <summary>
    /// Gets or sets the bounded minimum interval between readiness rechecks after a failed refresh.
    /// Defaults to 5 seconds.
    /// </summary>
    public TimeSpan FailedRefreshRecheckInterval { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Gets the list of runtime-required secret descriptors validated by readiness health checks.
    /// </summary>
    public IList<SecretMapDescriptor> RequiredSecrets { get; } = [];
}
