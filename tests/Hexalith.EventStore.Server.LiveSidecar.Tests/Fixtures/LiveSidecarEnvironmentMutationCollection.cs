namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

/// <summary>
/// Serializes tests that mutate process-wide environment variables so they never race with
/// parallel live-sidecar collections.
/// </summary>
[CollectionDefinition("LiveSidecarEnvironmentMutation", DisableParallelization = true)]
public sealed class LiveSidecarEnvironmentMutationCollection;
