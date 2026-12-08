namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

/// <summary>
/// xUnit collection definition for sharing the Dapr test fixture across integration tests.
/// All tests decorated with [Collection("DaprTestContainer")] share the same Dapr sidecar process
/// and run sequentially within this collection, while independent collections can run in parallel.
/// </summary>
[CollectionDefinition("DaprTestContainer")]
public sealed class DaprTestContainerCollection : ICollectionFixture<DaprTestContainerFixture>;
