namespace Hexalith.EventStore.Admin.Abstractions.Client;

/// <summary>Classifies transport, query and business outcomes independently of the payload.</summary>
public enum AdminOutcome
{
    /// <summary>Unexpected response.</summary>
    Unknown,
    /// <summary>A query returned data.</summary>
    Read,
    /// <summary>Admitted for processing.</summary>
    Accepted,
    /// <summary>Awaiting authoritative evidence.</summary>
    EvidencePending,
    /// <summary>Durable audit evidence confirms success.</summary>
    Succeeded,
    /// <summary>Terminal non-success.</summary>
    Failed,
    /// <summary>Invalid request.</summary>
    Validation,
    /// <summary>Authentication or authorization failed.</summary>
    Denied,
    /// <summary>No matching resource.</summary>
    NotFound,
    /// <summary>Conflicting state.</summary>
    Conflict,
    /// <summary>Unavailable in this release.</summary>
    Deferred,
    /// <summary>Request rate exceeded.</summary>
    Throttled,
    /// <summary>Caller cancelled the request.</summary>
    Cancelled,
    /// <summary>Request deadline elapsed.</summary>
    Timeout,
    /// <summary>Service unreachable or unhealthy.</summary>
    Unavailable,
    /// <summary>Invalid response body.</summary>
    Malformed,
}
