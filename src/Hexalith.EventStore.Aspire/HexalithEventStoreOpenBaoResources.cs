using Aspire.Hosting.ApplicationModel;

namespace Hexalith.EventStore.Aspire;

/// <summary>
/// Holds the Aspire resource builders for the local non-production OpenBao secret store.
/// </summary>
public sealed class HexalithEventStoreOpenBaoResources : IDisposable
{
    private readonly string? _tempTokenDirectory;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="HexalithEventStoreOpenBaoResources"/> class.
    /// </summary>
    /// <param name="openBao">The pinned non-production OpenBao container resource builder.</param>
    /// <param name="devRootToken">The secret Aspire parameter holding the per-run dev root token.</param>
    /// <param name="address">The local HTTP address expression for OpenBao.</param>
    /// <param name="httpPort">The host HTTP port exposed by OpenBao.</param>
    /// <param name="tokenFilePath">The protected temporary file containing the per-run dev token for <c>vaultTokenMountPath</c>.</param>
    /// <param name="tempTokenDirectory">The private temporary directory owning <paramref name="tokenFilePath"/>.</param>
    public HexalithEventStoreOpenBaoResources(
        IResourceBuilder<ContainerResource> openBao,
        IResourceBuilder<ParameterResource> devRootToken,
        ReferenceExpression address,
        int httpPort,
        string tokenFilePath,
        string? tempTokenDirectory)
    {
        OpenBao = openBao ?? throw new ArgumentNullException(nameof(openBao));
        DevRootToken = devRootToken ?? throw new ArgumentNullException(nameof(devRootToken));
        Address = address ?? throw new ArgumentNullException(nameof(address));
        HttpPort = httpPort;
        TokenFilePath = tokenFilePath ?? throw new ArgumentNullException(nameof(tokenFilePath));
        _tempTokenDirectory = tempTokenDirectory;
    }

    /// <summary>Gets the pinned non-production OpenBao container resource builder.</summary>
    public IResourceBuilder<ContainerResource> OpenBao { get; }

    /// <summary>Gets the secret Aspire parameter holding the per-run non-production dev root token.</summary>
    public IResourceBuilder<ParameterResource> DevRootToken { get; }

    /// <summary>Gets the reference expression resolving the local OpenBao HTTP address.</summary>
    public ReferenceExpression Address { get; }

    /// <summary>Gets the host HTTP port exposed by the local OpenBao container.</summary>
    public int HttpPort { get; }

    /// <summary>Gets the protected temporary file path holding the per-run dev token for DAPR <c>vaultTokenMountPath</c>.</summary>
    public string TokenFilePath { get; }

    /// <summary>Gets the explicit non-production environment label.</summary>
    public string ModeLabel { get; } = HexalithEventStoreOpenBaoOptions.NonProductionModeLabel;

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (!string.IsNullOrWhiteSpace(_tempTokenDirectory))
        {
            try
            {
                if (Directory.Exists(_tempTokenDirectory))
                {
                    Directory.Delete(_tempTokenDirectory, recursive: true);
                }
            }
            catch (IOException)
            {
                // Best-effort cleanup of temp token file.
            }
        }
    }
}
