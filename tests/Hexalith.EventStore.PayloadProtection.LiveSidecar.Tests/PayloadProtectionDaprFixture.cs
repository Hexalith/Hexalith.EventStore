// Effective authority: eb45653553efe53ba83e6dd6c9796b47dfb6fb0bba0628ff95f6bc1b96b054c9; base PF-02/section 10; amendment section 7.
using System.Diagnostics;

namespace Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests;

/// <summary>
/// Provides a per-class unqualified Dapr-backed state primitive backed by the lazily initialized
/// assembly-shared PostgreSQL container and Dapr sidecar runtime.
/// </summary>
public sealed class PayloadProtectionDaprFixture : IAsyncLifetime
{
    /// <summary>The digest-pinned PostgreSQL container image used by PF-02 live fixtures.</summary>
    internal const string PostgresImage = "postgres@sha256:a02db8cac496f15b094798a38254f14d6e00741f709360e5e00bb6668ea31636";

    /// <summary>Gets the exact Dapr-backed state primitive, initially unqualified.</summary>
    internal DaprPayloadProtectionStateStore Store { get; private set; } = null!;

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
        => Store = await PayloadProtectionSharedDaprRuntime.AcquireStoreAsync().ConfigureAwait(false);

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>Attempts every independent owned cleanup before reporting a bounded failure without private exception details.</summary>
    internal static async ValueTask CleanupAsync(IReadOnlyList<Func<ValueTask>> cleanups)
    {
        var failed = new List<int>();
        for (int index = 0; index < cleanups.Count; index++)
        {
            try
            {
                await cleanups[index]().ConfigureAwait(false);
            }
            catch
            {
                failed.Add(index);
            }
        }

        if (failed.Count > 0)
        {
            throw new InvalidOperationException($"Isolated PF-02 cleanup failed at steps {string.Join(",", failed)}.");
        }
    }

    /// <summary>Starts a child process with redirected output streams for isolated PF-02 runtime management.</summary>
    /// <param name="command">The executable name or path to start.</param>
    /// <param name="arguments">The argument vector passed to the child process.</param>
    /// <param name="postgresPassword">Optional ephemeral PostgreSQL password injected via <c>POSTGRES_PASSWORD</c>.</param>
    /// <returns>The started child <see cref="Process"/> instance.</returns>
    internal static Process Start(string command, string[] arguments, string? postgresPassword = null)
    {
        var start = new ProcessStartInfo(command) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        if (postgresPassword is not null)
        {
            start.Environment["POSTGRES_PASSWORD"] = postgresPassword;
        }

        return Process.Start(start) ?? throw new InvalidOperationException("A required isolated PF-02 process could not start.");
    }
}
