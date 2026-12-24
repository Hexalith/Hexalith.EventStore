namespace Hexalith.EventStore.Server.Tests.Queries;

/// <summary>
/// Runs real socket timeout checks without competing with other collections for timer
/// and HTTP continuations. The Dapr client uses wall-clock time for these requests.
/// </summary>
[CollectionDefinition("DaprProxyTimeouts", DisableParallelization = true)]
public sealed class DaprProxyTimeoutCollection;
