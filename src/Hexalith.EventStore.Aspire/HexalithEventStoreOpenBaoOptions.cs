namespace Hexalith.EventStore.Aspire;

/// <summary>
/// Configures the local non-production OpenBao container provisioned by Hexalith EventStore AppHosts.
/// </summary>
public sealed class HexalithEventStoreOpenBaoOptions
{
    /// <summary>Gets the default Aspire resource name for the local OpenBao container.</summary>
    public const string DefaultResourceName = "openbao-server";

    /// <summary>Gets the default configuration key that disables local OpenBao provisioning when set to <c>false</c>.</summary>
    public const string DefaultEnableOpenBaoConfigurationKey = "EnableOpenBao";

    /// <summary>Gets the default configuration key for overriding the local OpenBao HTTP host port.</summary>
    public const string DefaultHttpPortConfigurationKey = "OpenBaoHttpPort";

    /// <summary>Gets the pinned official OpenBao container image registry.</summary>
    public const string DefaultImageRegistry = "quay.io";

    /// <summary>Gets the pinned official OpenBao container image repository.</summary>
    public const string DefaultImageName = "openbao/openbao";

    /// <summary>Gets the pinned advisory-patched OpenBao server version tag (meets &gt;= 2.7.2 floor).</summary>
    public const string DefaultImageTag = "2.7.3";

    /// <summary>Gets the immutable multi-arch OCI index SHA-256 digest for <c>quay.io/openbao/openbao:2.7.3</c>.</summary>
    public const string DefaultImageSha256 = "ba4b133eb9586630024e71a617e66f37f29cc3534cdd46a6233e098ceded8dc9";

    /// <summary>Gets the canonical non-production mode label applied to local OpenBao dev containers.</summary>
    public const string NonProductionModeLabel = "non-production-development";

    /// <summary>Gets the default HTTP port for local OpenBao.</summary>
    public const int DefaultHttpPort = 8200;

    /// <summary>Gets or sets the Aspire resource name for the OpenBao container.</summary>
    public string ResourceName { get; set; } = DefaultResourceName;

    /// <summary>Gets or sets the configuration key that disables OpenBao when set to <c>false</c>.</summary>
    public string EnableOpenBaoConfigurationKey { get; set; } = DefaultEnableOpenBaoConfigurationKey;

    /// <summary>Gets or sets the configuration key overriding the local OpenBao HTTP port.</summary>
    public string HttpPortConfigurationKey { get; set; } = DefaultHttpPortConfigurationKey;

    /// <summary>Gets or sets the container image registry.</summary>
    public string ImageRegistry { get; set; } = DefaultImageRegistry;

    /// <summary>Gets or sets the container image repository.</summary>
    public string ImageName { get; set; } = DefaultImageName;

    /// <summary>Gets or sets the pinned container image tag.</summary>
    public string ImageTag { get; set; } = DefaultImageTag;

    /// <summary>Gets or sets the pinned immutable OCI index SHA-256 digest (64 lowercase hex characters).</summary>
    public string ImageSha256 { get; set; } = DefaultImageSha256;

    /// <summary>Gets or sets the host HTTP port exposed by the local OpenBao container.</summary>
    public int HttpPort { get; set; } = DefaultHttpPort;
}
