namespace Hexalith.EventStore.IntegrationTests.Fixtures;

/// <summary>Gives the Direct proof its own catalog and state so another test cannot supply its SignalR hint.</summary>
[CollectionDefinition("AspireDirectProjectionProofTests", DisableParallelization = true)]
public sealed class AspireDirectProjectionProofTestCollection : ICollectionFixture<AspirePubSubProofTestFixture>;
