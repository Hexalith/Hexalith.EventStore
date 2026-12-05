using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Server.Configuration;

/// <summary>
/// Validates projection change notifier configuration.
/// </summary>
public sealed class ValidateProjectionChangeNotifierOptions : IValidateOptions<ProjectionChangeNotifierOptions>
{
    /// <summary>Gets the startup and runtime migration message for the retired transport.</summary>
    internal const string PubSubRetiredMessage = "Dapr projection notification PubSub is no longer supported. Set EventStore:ProjectionChanges:Transport=Direct and remove the stale projection-changed subscription resources.";

    /// <summary>Initializes the options validator.</summary>
    /// <param name="provenanceIssuer">A former notification provenance issuer, retained for compatibility.</param>
    public ValidateProjectionChangeNotifierOptions(IWorkloadAssertionIssuer? provenanceIssuer = null) => _ = provenanceIssuer;

    /// <inheritdoc/>
    public ValidateOptionsResult Validate(string? name, ProjectionChangeNotifierOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.Transport == ProjectionChangeTransport.PubSub)
        {
            return ValidateOptionsResult.Fail(PubSubRetiredMessage);
        }

        if (string.IsNullOrWhiteSpace(options.PubSubName))
        {
            return ValidateOptionsResult.Fail("Projection change pub/sub component name must not be empty.");
        }

        if (!Enum.IsDefined(typeof(ProjectionChangeTransport), options.Transport))
        {
            return ValidateOptionsResult.Fail("Projection change transport must be a defined value.");
        }

        if (options.MaxDetailMetadataEntries is < 1 or > ProjectionChangedMetadataLimits.MaximumEntries)
        {
            return ValidateOptionsResult.Fail("Projection change MaxDetailMetadataEntries must be between 1 and 16.");
        }

        if (options.MaxDetailMetadataBytes is < ProjectionChangedMetadataLimits.MinimumSerializedUtf8Bytes
            or > ProjectionChangedMetadataLimits.MaximumSerializedUtf8Bytes)
            {
            return ValidateOptionsResult.Fail("Projection change MaxDetailMetadataBytes must be between 2 and 2048 serialized UTF-8 bytes.");
        }

        if (string.IsNullOrWhiteSpace(options.ProvenanceAudience))
        {
            return ValidateOptionsResult.Fail("Projection change ProvenanceAudience must not be empty.");
        }

        return ValidateOptionsResult.Success;
    }
}
