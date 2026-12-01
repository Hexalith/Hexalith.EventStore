namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

/// <summary>
/// xUnit collection binding the disposable PostgreSQL + Dapr <c>state.postgresql</c> v1 Path C1 fixture.
/// </summary>
[CollectionDefinition("PathC1PostgresqlLive")]
public sealed class PathC1PostgresqlLiveCollection : ICollectionFixture<PathC1PostgresqlLiveFixture>
{
}
