namespace Hexalith.EventStore.Authentication;

/// <summary>
/// Evaluates domain-bound owner-query allowlist entries configured under
/// <c>Authentication:BoundOwnerQuery:AllowedQueries:{caller}</c>.
/// </summary>
internal static class BoundOwnerQueryAllowlist
{
    /// <summary>The configuration key prefix for caller-scoped owner-query allowlists.</summary>
    internal const string ConfigurationKeyPrefix = "Authentication:BoundOwnerQuery:AllowedQueries:";

    /// <summary>The required delimiter separating domain and query type in each allowlist entry.</summary>
    internal const char Delimiter = ':';

    private const int MaxDomainLength = 64;
    private const int MaxQueryTypeLength = 300;

    /// <summary>
    /// Formats a canonical domain-bound owner-query allowlist entry.
    /// </summary>
    /// <param name="domain">The canonical lowercase domain identifier.</param>
    /// <param name="queryType">The exact query type identifier.</param>
    /// <returns>The formatted <c>{domain}:{queryType}</c> allowlist entry.</returns>
    internal static string FormatEntry(string domain, string queryType)
    {
        if (!IsValidDomain(domain))
        {
            throw new ArgumentException("Domain must be a canonical lowercase domain identifier.", nameof(domain));
        }

        if (!IsValidQueryType(queryType))
        {
            throw new ArgumentException("Query type must be a non-empty identifier without colons, commas, wildcards, or whitespace.", nameof(queryType));
        }

        return $"{domain}{Delimiter}{queryType}";
    }

    /// <summary>
    /// Determines whether the configured caller allowlist explicitly authorizes the exact
    /// <paramref name="domain"/> and <paramref name="queryType"/> pair.
    /// </summary>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="caller">The authenticated workload caller identifier.</param>
    /// <param name="domain">The requested query domain.</param>
    /// <param name="queryType">The requested query type.</param>
    /// <returns>
    /// <see langword="true"/> only when the caller's allowlist is well-formed and contains the exact
    /// domain and query type pair; otherwise <see langword="false"/>.
    /// </returns>
    internal static bool IsAllowed(IConfiguration? configuration, string? caller, string? domain, string? queryType)
        => !string.IsNullOrWhiteSpace(caller)
            && IsAllowed(configuration?[$"{ConfigurationKeyPrefix}{caller}"], domain, queryType);

    /// <summary>
    /// Determines whether a raw comma-separated allowlist value explicitly authorizes the exact
    /// <paramref name="domain"/> and <paramref name="queryType"/> pair.
    /// Fails closed when any entry is unbound (missing domain), empty, or malformed.
    /// </summary>
    /// <param name="configuredValue">The raw comma-separated allowlist value.</param>
    /// <param name="domain">The requested query domain.</param>
    /// <param name="queryType">The requested query type.</param>
    /// <returns>
    /// <see langword="true"/> only when every entry is well-formed and at least one entry matches both
    /// <paramref name="domain"/> and <paramref name="queryType"/> exactly; otherwise <see langword="false"/>.
    /// </returns>
    internal static bool IsAllowed(string? configuredValue, string? domain, string? queryType)
    {
        if (string.IsNullOrWhiteSpace(configuredValue)
            || !IsValidDomain(domain)
            || !IsValidQueryType(queryType))
        {
            return false;
        }

        bool matched = false;
        foreach (string rawEntry in configuredValue.Split(','))
        {
            string entry = rawEntry.Trim();
            if (!TryParseEntry(entry, out string entryDomain, out string entryQueryType))
            {
                return false;
            }

            if (string.Equals(entryDomain, domain, StringComparison.Ordinal)
                && string.Equals(entryQueryType, queryType, StringComparison.Ordinal))
            {
                matched = true;
            }
        }

        return matched;
    }

    private static bool TryParseEntry(string entry, out string domain, out string queryType)
    {
        domain = string.Empty;
        queryType = string.Empty;

        int separatorIndex = entry.IndexOf(Delimiter, StringComparison.Ordinal);
        if (separatorIndex <= 0
            || separatorIndex == entry.Length - 1
            || entry.IndexOf(Delimiter, separatorIndex + 1) >= 0)
        {
            return false;
        }

        string candidateDomain = entry[..separatorIndex];
        string candidateQueryType = entry[(separatorIndex + 1)..];
        if (!IsValidDomain(candidateDomain) || !IsValidQueryType(candidateQueryType))
        {
            return false;
        }

        domain = candidateDomain;
        queryType = candidateQueryType;
        return true;
    }

    private static bool IsValidDomain(string? value)
    {
        if (value is null or { Length: < 1 or > MaxDomainLength }
            || !IsLowerAsciiAlphanumeric(value[0])
            || !IsLowerAsciiAlphanumeric(value[^1]))
        {
            return false;
        }

        foreach (char character in value)
        {
            if (!IsLowerAsciiAlphanumeric(character) && character != '-')
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsValidQueryType(string? value)
    {
        if (value is null or { Length: < 1 or > MaxQueryTypeLength })
        {
            return false;
        }

        foreach (char character in value)
        {
            if (character is <= ' ' or >= (char)0x7F or Delimiter or ',' or '*')
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsLowerAsciiAlphanumeric(char value)
        => value is (>= 'a' and <= 'z') or (>= '0' and <= '9');
}
