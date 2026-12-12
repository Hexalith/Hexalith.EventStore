using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Server.Configuration;

/// <summary>
/// Validates <see cref="CommandPreAdmissionAuthorizationOptions"/> at startup.
/// </summary>
public sealed class ValidateCommandPreAdmissionAuthorizationOptions : IValidateOptions<CommandPreAdmissionAuthorizationOptions>
{
    /// <inheritdoc/>
    public ValidateOptionsResult Validate(string? name, CommandPreAdmissionAuthorizationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.TimeoutSeconds is <= 0 or > 120)
        {
            return ValidateOptionsResult.Fail(
                $"{CommandPreAdmissionAuthorizationOptions.SectionName}:TimeoutSeconds must be between 1 and 120.");
        }

        if (options.RequiredDomains is null)
        {
            return ValidateOptionsResult.Fail(
                $"{CommandPreAdmissionAuthorizationOptions.SectionName}:RequiredDomains must not be null.");
        }

        if (options.RequiredDomains.Any(static domain => string.IsNullOrWhiteSpace(domain)))
        {
            return ValidateOptionsResult.Fail(
                $"{CommandPreAdmissionAuthorizationOptions.SectionName}:RequiredDomains must not contain empty or whitespace entries.");
        }

        return ValidateOptionsResult.Success;
    }
}
