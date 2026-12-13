using System.Text.RegularExpressions;

using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Server.Projections;

/// <summary>
/// Validates <see cref="SharedProjectionSourceCaptureOptions"/> at startup so misconfigured domain
/// entries cannot silently disable the mandatory shared-projection source write fence.
/// </summary>
public sealed partial class SharedProjectionSourceCaptureOptionsValidator
    : IValidateOptions<SharedProjectionSourceCaptureOptions>
{
    /// <inheritdoc/>
    public ValidateOptionsResult Validate(string? name, SharedProjectionSourceCaptureOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.EnabledDomains is null)
        {
            return ValidateOptionsResult.Fail(
                $"{SharedProjectionSourceCaptureOptions.SectionName}:{nameof(SharedProjectionSourceCaptureOptions.EnabledDomains)} must not be null.");
        }

        List<string>? failures = null;
        HashSet<string>? seen = null;

        for (int i = 0; i < options.EnabledDomains.Length; i++)
        {
            string? domain = options.EnabledDomains[i];
            if (string.IsNullOrWhiteSpace(domain))
            {
                failures ??= [];
                failures.Add(
                    $"{SharedProjectionSourceCaptureOptions.SectionName}:{nameof(SharedProjectionSourceCaptureOptions.EnabledDomains)}[{i}] must not be null, empty, or whitespace.");
                continue;
            }

            if (!CanonicalDomainPattern().IsMatch(domain))
            {
                failures ??= [];
                failures.Add(
                    $"{SharedProjectionSourceCaptureOptions.SectionName}:{nameof(SharedProjectionSourceCaptureOptions.EnabledDomains)}[{i}] ('{domain}') must be a canonical lowercase domain name matching ^[a-z0-9]([a-z0-9-]*[a-z0-9])?$ (1-64 characters, no leading/trailing whitespace or uppercase characters).");
                continue;
            }

            seen ??= new HashSet<string>(StringComparer.Ordinal);
            if (!seen.Add(domain))
            {
                failures ??= [];
                failures.Add(
                    $"{SharedProjectionSourceCaptureOptions.SectionName}:{nameof(SharedProjectionSourceCaptureOptions.EnabledDomains)}[{i}] ('{domain}') is a duplicate domain entry.");
            }
        }

        return failures is { Count: > 0 }
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }

    [GeneratedRegex(@"\A[a-z0-9](?:[a-z0-9-]{0,62}[a-z0-9])?\z")]
    private static partial Regex CanonicalDomainPattern();
}
