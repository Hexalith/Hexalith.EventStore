namespace Hexalith.EventStore.Contracts.Security;

/// <summary>Immutable installed protected-operation catalogue, independent of admission-provider availability.</summary>
public static class IdentityOperationCatalog
{
    /// <summary>Recognizes the installed authoritative identity contracts before any protected lookup.</summary>
    public static bool RequiresAdmission(string operation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operation);
        return ShortName(operation) is "ProvisionAgentParty" or "EstablishHumanActorBinding" or "RebindHumanActorBinding"
            or "RevokeHumanActorBinding" or "ResolvePartyIdentity" or "ResolveHumanActorBindingAt"
            or "VerifyPartyCaller" or "ResolvePredefinedApprover";
    }

    /// <summary>Uses the same discriminator spelling at the gateway and at internal dispatch boundaries.</summary>
    internal static ReadOnlySpan<char> ShortName(string operation)
    {
        ReadOnlySpan<char> name = operation.AsSpan();
        int comma = name.IndexOf(',');
        name = (comma < 0 ? name : name[..comma]).Trim().Trim("\"'").Trim();
        return name[(name.LastIndexOf('.') + 1)..];
    }
}
