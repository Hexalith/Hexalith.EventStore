[assembly: AssemblyFixture(typeof(Hexalith.EventStore.Contracts.Tests.Packaging.CorrectiveOciMsBuildServerAssemblyFixture))]

namespace Hexalith.EventStore.Contracts.Tests.Packaging;

/// <summary>
/// Shuts down the provenance MSBuild server once at assembly teardown after all sibling
/// test classes have completed, performing no work if the server was never started.
/// </summary>
public sealed class CorrectiveOciMsBuildServerAssemblyFixture : IAsyncLifetime
{
    private static int _serverStarted;

    /// <summary>
    /// Records that at least one provenance evaluation opted into the MSBuild server.
    /// </summary>
    internal static void MarkServerStarted() => _ = Interlocked.Exchange(ref _serverStarted, 1);

    /// <inheritdoc/>
    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _serverStarted, 0) == 0)
        {
            return;
        }

        await CorrectiveOciProvenanceReleaseTests.ShutdownMsBuildServerAsync().ConfigureAwait(false);
    }
}
