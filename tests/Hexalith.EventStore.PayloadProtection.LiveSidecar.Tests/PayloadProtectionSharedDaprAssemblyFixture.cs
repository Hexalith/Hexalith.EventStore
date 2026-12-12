[assembly: AssemblyFixture(typeof(Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests.PayloadProtectionSharedDaprAssemblyFixture))]

namespace Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests;

/// <summary>
/// Ensures single teardown of the lazily initialized assembly-shared PF-02 PostgreSQL and Dapr runtime
/// without booting any containers when only non-lifecycle lanes execute.
/// </summary>
public sealed class PayloadProtectionSharedDaprAssemblyFixture : IAsyncLifetime
{
    /// <inheritdoc/>
    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => PayloadProtectionSharedDaprRuntime.DisposeSharedAsync();
}
