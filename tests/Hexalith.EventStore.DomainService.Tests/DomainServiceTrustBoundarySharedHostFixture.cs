using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;

namespace Hexalith.EventStore.DomainService.Tests;

/// <summary>
/// Shares one immutable default <c>TestServer</c> host across read-only trust-boundary
/// theories in <see cref="DomainServiceTrustBoundaryTests"/> instead of starting ~48 identical hosts serially.
/// </summary>
public sealed class DomainServiceTrustBoundarySharedHostFixture : IAsyncLifetime
{
    private WebApplication? _app;

    internal DomainServiceTrustBoundaryTestBase.CapturingWidgetProcessor Processor { get; } = new();

    internal DomainServiceTrustBoundaryTestBase.CapturingLoggerProvider Logs { get; } = new();

    internal HttpClient Client { get; private set; } = null!;

    internal void Reset()
    {
        Processor.Clear();
        Logs.Clear();
    }

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        _app = await DomainServiceTrustBoundaryTestBase.StartAsync(
            processor: Processor,
            logs: Logs,
            cancellationToken: CancellationToken.None).ConfigureAwait(false);
        Client = _app.GetTestClient();
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        Client?.Dispose();
        if (_app is not null)
        {
            await _app.DisposeAsync().ConfigureAwait(false);
        }
    }
}
