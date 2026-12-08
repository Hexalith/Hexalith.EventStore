namespace Hexalith.EventStore.Client.Tests.Routing;

/// <summary>Builds <c>tools/routing-catalog.cs</c> once per test class for reuse across CLI invocations.</summary>
public sealed class DevelopmentRouteCatalogToolFixture : IAsyncLifetime
{
    internal string ToolPath { get; private set; } = null!;

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
        => ToolPath = await DevelopmentRouteCatalogBuilderTests.BuildToolOnceAsync().ConfigureAwait(false);

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
