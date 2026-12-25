using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text.Json;

using Hexalith.EventStore.Aspire;
using Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

using Shouldly;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Actors;

/// <summary>Runs production HTTP actor admission against owned Redis/Dapr processes, including process replacement.</summary>
[Trait("Category", "LiveSidecar")]
public sealed class ActorCallbackAdmissionProcessTests
{
    /// <summary>Gets the optional destination for retaining the complete owned qualification evidence.</summary>
    public const string EvidenceDirectoryVariable = "HEXALITH_ACTOR_ADMISSION_EVIDENCE_DIRECTORY";

    [Fact]
    public async Task ProductionCallbacksRemainIsolatedAndReplayExactlyAfterProcessReplacementAsync()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "tools", "qualify-internal-actor-admission.py")))
            root = root.Parent;
        string repository = root?.FullName ?? throw new DirectoryNotFoundException("Cannot locate the owned actor admission runner.");
        string evidence = Environment.GetEnvironmentVariable(EvidenceDirectoryVariable)
            ?? Path.Combine(Path.GetTempPath(), "actor-admission-evidence-" + Guid.NewGuid().ToString("N"));
        var start = new ProcessStartInfo("python3")
        {
            WorkingDirectory = repository,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        // The qualification hosts sign with HS256. Keep this setting local to the child process
        // and preserve the exact runner bytes recorded by the versioned Dapr profiles.
        start.Environment["Authentication__JwtBearer__AllowedAlgorithms__0"] = "HS256";
        start.ArgumentList.Add("-B");
        string? selected = Environment.GetEnvironmentVariable("EVENTSTORE_DAPR_RUNTIME_PROFILE");
        DevelopmentRouteCatalogRuntimeProfile? selectedProfile = null;
        if (string.IsNullOrEmpty(selected))
        {
            start.ArgumentList.Add(Path.Combine(repository, "tools", "qualify-internal-actor-admission.py"));
        }
        else if (string.Equals(selected, DevelopmentRouteCatalogRuntimeProfile.Dapr1191.Name, StringComparison.Ordinal))
        {
            selectedProfile = DevelopmentRouteCatalogRuntimeProfile.Dapr1191;
            start.ArgumentList.Add(Path.Combine(repository, "tools", "qualify-internal-actor-admission.py"));
            start.ArgumentList.Add("--profile");
            start.ArgumentList.Add(Environment.GetEnvironmentVariable("EVENTSTORE_DAPR_QUALIFICATION_PROFILE")
                ?? throw new InvalidOperationException("Selected actor admission requires an explicit profile."));
            start.ArgumentList.Add("--exclusive-worker");
            start.ArgumentList.Add(Environment.GetEnvironmentVariable("QUALIFICATION_EXCLUSIVE_WORKER")
                ?? throw new InvalidOperationException("Selected actor admission requires its own worker allocation."));
        }
        else if (string.Equals(selected, DevelopmentRouteCatalogRuntimeProfile.Dapr1193.Name, StringComparison.Ordinal))
        {
            selectedProfile = DevelopmentRouteCatalogRuntimeProfile.Dapr1193;
            string daprdPath = DaprTestContainerFixture.ResolveDaprdPath();
            string runtimeLock = Path.Combine(repository, "deploy", "dapr", "qualification", "runtime-lock-1.19.3.json");
            start.ArgumentList.Add(Path.Combine(repository, "tools", "run-actor-admission-runtime.py"));
            start.ArgumentList.Add("--runtime-lock");
            start.ArgumentList.Add(runtimeLock);
            start.ArgumentList.Add("--daprd");
            start.ArgumentList.Add(daprdPath);
        }
        else
        {
            throw new InvalidOperationException($"Unsupported EVENTSTORE_DAPR_RUNTIME_PROFILE '{selected}' for actor callback admission.");
        }
        start.ArgumentList.Add("--evidence");
        start.ArgumentList.Add(evidence);
        string? configuration = typeof(ActorCallbackAdmissionProcessTests).Assembly
            .GetCustomAttribute<AssemblyConfigurationAttribute>()?.Configuration;
        if (configuration is not ("Debug" or "Release"))
        {
            throw new InvalidOperationException("The owned qualification requires a Debug or Release test assembly.");
        }

        start.ArgumentList.Add("--configuration");
        start.ArgumentList.Add(configuration);
        start.ArgumentList.Add("--owner-pid");
        start.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
        using Process process = Process.Start(start) ?? throw new InvalidOperationException("Cannot launch the owned process qualification.");
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        using CancellationTokenSource bound = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        bound.CancelAfter(TimeSpan.FromMinutes(10));
        try
        {
            await process.WaitForExitAsync(bound.Token);
        }
        finally
        {
            if (!process.HasExited)
            {
                // SIGTERM lets the Python runner finish independent, bounded resource cleanup. Killing
                // the process tree would bypass container cleanup. Its owner monitor also covers test-host exit.
                var stop = new ProcessStartInfo("kill") { UseShellExecute = false };
                stop.ArgumentList.Add("-TERM");
                stop.ArgumentList.Add(process.Id.ToString(CultureInfo.InvariantCulture));
                using Process signal = Process.Start(stop) ?? throw new InvalidOperationException("Cannot signal qualification cleanup.");
                await signal.WaitForExitAsync(CancellationToken.None);
                await process.WaitForExitAsync(CancellationToken.None);
            }
        }

        string diagnostics = $"Evidence: {evidence}{Environment.NewLine}{await output}{Environment.NewLine}{await error}";
        process.ExitCode.ShouldBe(0, diagnostics);
        using JsonDocument result = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(evidence, "result.json"), CancellationToken.None));
        result.RootElement.GetProperty("qualification_passed").GetBoolean().ShouldBeTrue(diagnostics);
        result.RootElement.GetProperty("cleanup_passed").GetBoolean().ShouldBeTrue(diagnostics);
        result.RootElement.GetProperty("passed").GetBoolean().ShouldBeTrue(diagnostics);
        if (selectedProfile is not null)
        {
            using JsonDocument identities = JsonDocument.Parse(await File.ReadAllBytesAsync(Path.Combine(evidence, "selected-identities.json"), CancellationToken.None));
            identities.RootElement.GetProperty("runtimeVersion").GetString().ShouldBe(selectedProfile.Version);
            identities.RootElement.GetProperty("runtimeSha256").GetString().ShouldBe(selectedProfile.RuntimeSha256);
            identities.RootElement.GetProperty("controlPlane").GetProperty("placement").GetProperty("image").GetString()
                .ShouldBe(selectedProfile.PlacementImage);
            identities.RootElement.GetProperty("controlPlane").GetProperty("scheduler").GetProperty("image").GetString()
                .ShouldBe(selectedProfile.SchedulerImage);
            using JsonDocument observations = JsonDocument.Parse(await File.ReadAllBytesAsync(Path.Combine(evidence, "runtime-observations.json"), CancellationToken.None));
            JsonElement[] runs = observations.RootElement.EnumerateArray().ToArray();
            runs.Length.ShouldBeGreaterThan(2);
            runs.ShouldAllBe(row => row.GetProperty("runtimeVersion").GetString() == selectedProfile.Version
                && row.GetProperty("binarySha256").GetString() == selectedProfile.RuntimeSha256);
        }

    }
}
