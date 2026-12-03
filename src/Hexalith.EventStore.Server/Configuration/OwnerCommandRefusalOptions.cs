using System.Text.RegularExpressions;

namespace Hexalith.EventStore.Server.Configuration;

/// <summary>Holds the owner host's startup-only command refusal configuration.</summary>
internal sealed partial class OwnerCommandRefusalOptions
{
    /// <summary>Gets the configuration section that owns these rules.</summary>
    public const string SectionName = "EventStore:OwnerCommandRefusals";

    /// <summary>Gets the refusal code for each exact canonical domain name.</summary>
    public Dictionary<string, string> Domains { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Checks that configured domains and public codes are bounded tokens.</summary>
    public bool IsValid() => Domains.All(static rule =>
        DomainPattern().IsMatch(rule.Key) && rule.Value is not null && CodePattern().IsMatch(rule.Value));

    [GeneratedRegex(@"\A[a-z0-9](?:[a-z0-9-]{0,62}[a-z0-9])?\z")]
    private static partial Regex DomainPattern();

    [GeneratedRegex(@"\A[a-z][a-z0-9_]{0,63}\z")]
    private static partial Regex CodePattern();
}
