using Hexalith.EventStore.ServiceDefaults.Authentication;

namespace Hexalith.EventStore.Server.Configuration;

/// <summary>
/// Configures gateway pre-admission domain authorization executed before durable idempotency
/// admission, key consumption, or disposition disclosure.
/// </summary>
public sealed record CommandPreAdmissionAuthorizationOptions
{
    /// <summary>
    /// Gets the configuration section name for pre-admission authorization options.
    /// </summary>
    public const string SectionName = "EventStore:CommandPreAdmissionAuthorization";

    /// <summary>
    /// Gets a value indicating whether every domain requires pre-admission authorization.
    /// </summary>
    public bool RequireForAllDomains { get; init; }

    /// <summary>
    /// Gets the set of domains that require pre-admission authorization before idempotency admission.
    /// Defaults to enforcing <c>folders</c> fail-closed.
    /// </summary>
    public HashSet<string> RequiredDomains { get; init; } = new([HumanAuthorityReceiptCodec.Audience], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the maximum timeout in seconds for a single pre-admission authorization call.
    /// </summary>
    public int TimeoutSeconds { get; init; } = 10;

    /// <summary>
    /// Determines whether the specified domain requires pre-admission authorization.
    /// </summary>
    /// <param name="domain">The command domain identifier.</param>
    /// <returns><see langword="true"/> when pre-admission authorization must run before admission; otherwise <see langword="false"/>.</returns>
    public bool IsRequired(string? domain)
        => RequireForAllDomains
            || (!string.IsNullOrWhiteSpace(domain) && RequiredDomains.Contains(domain));
}
