using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.Contracts.Projections;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

internal sealed class LiveRegistryCreationEvidenceAdapter : IRegistryChildCreationEvidenceAdapter
{
    public RegistryChildCreation? ReadCommand(ReadOnlyMemory<byte> commandPayload)
    {
        using JsonDocument document = JsonDocument.Parse(commandPayload);
        JsonElement element = document.RootElement;
        RegistryChildCreation? coordinates = element.GetProperty("coordinates").Deserialize<RegistryChildCreation>();
        string computed = Digest(element.GetProperty("childPayload").GetString()!);
        return coordinates?.ReservedPayloadDigest == computed ? coordinates : null;
    }

    public RegistryChildCreation? ReadAuthorization(ProjectionEventDto authorization)
        => JsonSerializer.Deserialize<RegistryChildCreation>(authorization.Payload);

    public (RegistryChildCreation Creation, long AuthorizationSequence)? FoldCreating(IReadOnlyList<ProjectionEventDto> history, string child)
    {
        (RegistryChildCreation Creation, long AuthorizationSequence)? creating = null;
        foreach (ProjectionEventDto item in history)
        {
            RegistryChildCreation fields = ReadAuthorization(item)
                ?? throw new JsonException("Missing Registry test coordinates.");
            if (!string.Equals(fields.Child, child, StringComparison.Ordinal))
            {
                continue;
            }

            creating = item.EventTypeName switch
            {
                "ChildCreateAuthorized" => (fields, item.SequenceNumber),
                "EdgeReserved" or "EdgeReleased" or "EdgeAttached" => null,
                _ => throw new JsonException("Unsupported Registry fixture event."),
            };
        }

        return creating;
    }

    internal static string Digest(string childPayload)
        => EffectIdentityCodec.RenderDigest(SHA256.HashData(Encoding.UTF8.GetBytes(childPayload)));
}
