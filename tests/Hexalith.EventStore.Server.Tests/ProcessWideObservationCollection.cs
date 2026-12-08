namespace Hexalith.EventStore.Server.Tests;

/// <summary>Serializes tests that observe process-wide MeterListener, unfiltered ActivityListener, or total GC allocation counters.</summary>
[CollectionDefinition("ProcessWideObservation", DisableParallelization = true)]
public sealed class ProcessWideObservationCollection;
