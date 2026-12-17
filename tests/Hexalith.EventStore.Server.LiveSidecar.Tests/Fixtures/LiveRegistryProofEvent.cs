using Hexalith.EventStore.Contracts.Events;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

internal sealed record LiveRegistryProofEvent(string EventTypeName, byte[] PayloadBytes) : ISerializedEventPayload
{
    public string SerializationFormat => "json";
}
