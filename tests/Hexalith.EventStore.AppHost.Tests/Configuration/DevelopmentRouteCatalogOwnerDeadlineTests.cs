using System.Diagnostics;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;

using Hexalith.EventStore.Aspire;

namespace Hexalith.EventStore.AppHost.Tests.Configuration;

/// <summary>Verifies finite preparation deadlines terminate running child builds in parallel with other preparation tests.</summary>
public sealed class DevelopmentRouteCatalogOwnerDeadlineTests
{
    /// <summary>A finite deadline terminates an already executing ordinary build and retains its bounded diagnostics.</summary>
    [Fact(Timeout = 60000)]
    public async Task RunningSelectedBuildIsTerminatedAtItsDeadlineAsync()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        string root = Directory.CreateTempSubdirectory("catalog-selected-deadline-").FullName;
        string output = Path.Combine(root, "selected-output") + Path.DirectorySeparatorChar;
        string path = Path.Combine(root, "Deadline.csproj");
        string marker = Path.Combine(root, "running.pid");
        string? retained = null;
        try
        {
            // Pre-restore the empty project so the timed build reaches ObserveRunningBuild immediately.
            await File.WriteAllTextAsync(path, """
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup><TargetFramework>net11.0</TargetFramework><GenerateRuntimeConfigurationFiles>true</GenerateRuntimeConfigurationFiles></PropertyGroup>
                </Project>
                """, cancellationToken);
            var restoreStart = new ProcessStartInfo("dotnet")
            {
                WorkingDirectory = root,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            restoreStart.ArgumentList.Add("restore");
            restoreStart.ArgumentList.Add(path);
            restoreStart.ArgumentList.Add("--disable-build-servers");
            restoreStart.ArgumentList.Add("-m:1");
            restoreStart.ArgumentList.Add("-nodeReuse:false");
            foreach (var variable in new SelectedOwnerProjectMetadata(path, root, output).BuildEnvironment)
            {
                restoreStart.Environment[variable.Key] = variable.Value;
            }

            using (var restore = Process.Start(restoreStart)!)
            {
                Task<string> stdout = restore.StandardOutput.ReadToEndAsync(cancellationToken);
                Task<string> stderr = restore.StandardError.ReadToEndAsync(cancellationToken);
                await restore.WaitForExitAsync(cancellationToken);
                restore.ExitCode.ShouldBe(0, await stdout + await stderr);
            }

            string execTask = OperatingSystem.IsWindows()
                ? """<Exec Command="powershell -NoProfile -Command &quot;$PID | Set-Content -LiteralPath '$(MSBuildProjectDirectory)\running.pid.tmp'; Move-Item -LiteralPath '$(MSBuildProjectDirectory)\running.pid.tmp' -Destination '$(MSBuildProjectDirectory)\running.pid'; Start-Sleep -Seconds 30&quot;" />"""
                : """<Exec Command="sh -c 'echo $$ &gt; &quot;$(MSBuildProjectDirectory)/running.pid.tmp&quot; &amp;&amp; mv &quot;$(MSBuildProjectDirectory)/running.pid.tmp&quot; &quot;$(MSBuildProjectDirectory)/running.pid&quot; &amp;&amp; exec sleep 30'" />""";
            await File.WriteAllTextAsync(path, $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup><TargetFramework>net11.0</TargetFramework><GenerateRuntimeConfigurationFiles>true</GenerateRuntimeConfigurationFiles></PropertyGroup>
                  <Target Name="ObserveRunningBuild" BeforeTargets="PrepareForBuild">
                    {execTask}
                  </Target>
                </Project>
                """, cancellationToken);
            var builder = DistributedApplication.CreateBuilder(new DistributedApplicationOptions { DisableDashboard = true });
            builder.Environment.EnvironmentName = "Development";
#pragma warning disable ASPIREPROJECTS001
            var selected = builder.AddResource(new ProjectResource("deadline-child"))
                .WithAnnotation(new SelectedOwnerProjectMetadata(path, root, output))
                .WithProjectDefaults(new ProjectResourceOptions { ExcludeLaunchProfile = true });
#pragma warning restore ASPIREPROJECTS001
            Task<DevelopmentRouteCatalogPreparedOwner> preparation = selected.PrepareEventStoreDevelopmentOwnerAsync(
                TimeSpan.FromSeconds(6),
                cancellationToken);
            using var markerDeadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            markerDeadline.CancelAfter(TimeSpan.FromSeconds(5.5));
            while (!File.Exists(marker))
            {
                await Task.Delay(25, markerDeadline.Token);
            }

            int pid = int.Parse(
                (await File.ReadAllTextAsync(marker, cancellationToken)).Trim(),
                System.Globalization.CultureInfo.InvariantCulture);
            using var running = Process.GetProcessById(pid);
            HasStopped(running).ShouldBeFalse();

            var refusal = await Should.ThrowAsync<InvalidOperationException>(() => preparation);
            retained = refusal.Message.Split("private diagnostics: ", StringSplitOptions.None)[1];
            refusal.ToString().ShouldContain("canceled");
            File.Exists(Path.Combine(retained, "preparation.json")).ShouldBeFalse();
            new FileInfo(Path.Combine(retained, "build.stdout.log")).Length.ShouldBeLessThanOrEqualTo(8 * 1024 * 1024);
            // The build wait covers the root process. Give its signaled descendant time to stop.
            var exitWait = Stopwatch.StartNew();
            while (!HasStopped(running) && exitWait.Elapsed < TimeSpan.FromSeconds(5))
            {
                await Task.Delay(25, cancellationToken);
            }

            HasStopped(running).ShouldBeTrue("the selected build deadline should terminate the observed descendant");
        }
        finally
        {
            if (retained is not null && Directory.Exists(retained))
            {
                Directory.Delete(retained, recursive: true);
            }

            Directory.Delete(root, recursive: true);
        }
    }

    private static bool HasStopped(Process process)
    {
        bool exited = process.HasExited;
        if (exited || !OperatingSystem.IsLinux())
        {
            return exited;
        }

        try
        {
            // On Linux, HasExited can remain false for a terminated descendant until it is reaped.
            string stat = File.ReadAllText($"/proc/{process.Id}/stat");
            int closeParen = stat.LastIndexOf(')');
            return closeParen >= 0 && closeParen + 2 < stat.Length && stat[closeParen + 2] is 'Z' or 'X';
        }
        // The process may be reaped between HasExited and the /proc read; keep polling if not yet marked exited.
        catch (IOException)
        {
            return process.HasExited;
        }
    }
}
