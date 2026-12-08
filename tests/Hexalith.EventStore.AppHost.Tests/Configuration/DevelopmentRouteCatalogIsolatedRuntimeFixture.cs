namespace Hexalith.EventStore.AppHost.Tests.Configuration;

/// <summary>Builds one isolated-runtime owner and one inherited-PATH owner once for env-mutating runtime tests.</summary>
public sealed class DevelopmentRouteCatalogIsolatedRuntimeFixture : IAsyncLifetime
{
    private string? _isolatedRuntimeRoot;

    internal DevelopmentRouteCatalogPreparedRuntimeOwner IsolatedRuntimeOwner { get; private set; } = null!;

    internal DevelopmentRouteCatalogPreparedRuntimeOwner StandardEnvOwner { get; private set; } = null!;

    internal string IsolatedRuntimePath => IsolatedRuntimeOwner.IsolatedRuntime!;

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        using var mapping = IsolatedSourceMappingEnvironment.Enter();
        string? previousPath = Environment.GetEnvironmentVariable("PATH");
        string? previousHost = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
        try
        {
            _isolatedRuntimeRoot = Directory.CreateTempSubdirectory("catalog-isolated-runtime-base-").FullName;
            string isolatedRuntime = Path.Combine(_isolatedRuntimeRoot, "runtime");
            DevelopmentRouteCatalogRuntimeSnapshotFixture.CopyRuntimeInstallationFast(isolatedRuntime);
            Environment.SetEnvironmentVariable("PATH", isolatedRuntime + Path.PathSeparator + previousPath);
            Environment.SetEnvironmentVariable(
                "DOTNET_HOST_PATH",
                Path.Combine(isolatedRuntime, OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"));
            IsolatedRuntimeOwner = await DevelopmentRouteCatalogRuntimeSnapshotFixture.CreatePreparedOwnerAsync(
                shadowProbeBcl: false,
                disableRuntimeConfigDev: false,
                isolatedRuntime: isolatedRuntime,
                CancellationToken.None).ConfigureAwait(false);

            Environment.SetEnvironmentVariable("PATH", previousPath);
            Environment.SetEnvironmentVariable("DOTNET_HOST_PATH", previousHost);
            StandardEnvOwner = await DevelopmentRouteCatalogRuntimeSnapshotFixture.CreatePreparedOwnerAsync(
                shadowProbeBcl: false,
                disableRuntimeConfigDev: false,
                isolatedRuntime: null,
                CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", previousPath);
            Environment.SetEnvironmentVariable("DOTNET_HOST_PATH", previousHost);
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (IsolatedRuntimeOwner is not null)
        {
            await IsolatedRuntimeOwner.DisposeAsync().ConfigureAwait(false);
        }

        if (StandardEnvOwner is not null)
        {
            await StandardEnvOwner.DisposeAsync().ConfigureAwait(false);
        }

        if (_isolatedRuntimeRoot is not null && Directory.Exists(_isolatedRuntimeRoot))
        {
            Directory.Delete(_isolatedRuntimeRoot, recursive: true);
        }
    }
}
