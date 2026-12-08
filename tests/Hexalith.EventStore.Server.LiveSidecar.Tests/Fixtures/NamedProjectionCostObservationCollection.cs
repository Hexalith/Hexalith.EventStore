namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

/// <summary>
/// Serializes live-sidecar tests that assert exact process-wide <c>MeterListener</c> counts
/// on <c>eventstore.projection.delivery.cost</c> so concurrent collections cannot contribute
/// unrelated counter measurements.
/// </summary>
[CollectionDefinition("NamedProjectionCostObservation", DisableParallelization = true)]
public sealed class NamedProjectionCostObservationCollection : ICollectionFixture<DaprTestContainerFixture>;
