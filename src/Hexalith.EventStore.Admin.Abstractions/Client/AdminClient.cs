namespace Hexalith.EventStore.Admin.Abstractions.Client;

/// <summary>Shared Admin HTTP boundary. The host owns the configured HTTP client.</summary>
public sealed class AdminClient
{
    /// <summary>Creates the typed facets for a host-configured HTTP client.</summary>
    public AdminClient(HttpClient client)
    {
        ArgumentNullException.ThrowIfNull(client);
        Transport = new(client);
        Audit = new(Transport);
        Backlog = new(Transport);
        Backups = new(Transport);
        Commands = new(Transport);
        Consistency = new(Transport);
        Health = new(Transport);
        Projections = new(Transport);
        Recovery = new(Transport);
        Storage = new(Transport);
        Streams = new(Transport);
        Tenants = new(Transport);
        Topology = new(Transport);
        Types = new(Transport);
    }

    /// <summary>Provides the legacy CLI adapter with the same bounded transport.</summary>
    internal AdminTransport Transport { get; }

    /// <summary>Gets the Audit operations.</summary>
    public AdminAuditClient Audit { get; }

    /// <summary>Gets the Backlog operations.</summary>
    public AdminBacklogClient Backlog { get; }

    /// <summary>Gets the Backups operations.</summary>
    public AdminBackupsClient Backups { get; }

    /// <summary>Gets the Commands operations.</summary>
    public AdminCommandsClient Commands { get; }

    /// <summary>Gets the Consistency operations.</summary>
    public AdminConsistencyClient Consistency { get; }

    /// <summary>Gets the Health operations.</summary>
    public AdminHealthClient Health { get; }

    /// <summary>Gets the Projections operations.</summary>
    public AdminProjectionsClient Projections { get; }

    /// <summary>Gets the Recovery operations.</summary>
    public AdminRecoveryClient Recovery { get; }

    /// <summary>Gets the Storage operations.</summary>
    public AdminStorageClient Storage { get; }

    /// <summary>Gets the Streams operations.</summary>
    public AdminStreamsClient Streams { get; }

    /// <summary>Gets the Tenants operations.</summary>
    public AdminTenantsClient Tenants { get; }

    /// <summary>Gets the Topology operations.</summary>
    public AdminTopologyClient Topology { get; }

    /// <summary>Gets the Types operations.</summary>
    public AdminTypesClient Types { get; }
    /// <summary>Gets the dashboard settings disposition. No server route exists.</summary>
    public Deferred.DeferredCapabilityEntry Settings { get; } = Deferred.DeferredCapabilityCatalog.GetRequired(Deferred.DeferredCapabilityCatalog.DashboardSettings);
}
