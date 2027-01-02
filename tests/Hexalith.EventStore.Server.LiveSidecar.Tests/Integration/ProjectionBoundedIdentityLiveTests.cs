using System.Diagnostics;
using System.Text.Json.Nodes;
using Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;
using Shouldly;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Integration;

/// <summary>Qualifies complete original owners across durable staging and promoted checkpoint handoff process replacement.</summary>
[Trait("Category", "LiveSidecar")]
public sealed class ProjectionBoundedIdentityLiveTests(DaprStateSidecarFixture fixture)
    : IClassFixture<DaprStateSidecarFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task FocusedProcessReplacementExercisesPartialStageAndOwnerHandoff(bool bufferedOwner)
        => RunProcessReplacementAsync(fixture, 129, bufferedOwner, inheritOwner: false);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task FocusedInheritedOwnerReplayAfterProcessReplacement(bool bufferedOwner)
        => RunProcessReplacementAsync(fixture, 129, bufferedOwner, inheritOwner: true);

    [Fact(Explicit = true)]
    [Trait("Lane", "LiveScale")]
    public Task OmittedOriginalOwnerReplaysAfterProcessReplacementWithTenThousandEvents()
        => RunProcessReplacementAsync(fixture, 10_001, bufferedOwner: true, inheritOwner: true);

    [Theory(Explicit = true)]
    [Trait("Lane", "LiveScale")]
    [InlineData(10_001, false, Traits = ["DispatcherOwner", "streamed"])]
    [InlineData(10_001, true, Traits = ["DispatcherOwner", "buffered"])]
    public Task ProductionDispatcherResumesStagingAndPromotedHandoffAcrossDistinctProcesses(int count, bool bufferedOwner)
        => RunProcessReplacementAsync(fixture, count, bufferedOwner, inheritOwner: false);

    internal static async Task RunProcessReplacementAsync(DaprStateSidecarFixture fixture, int count, bool bufferedOwner, bool inheritOwner)
    {
        fixture.ThrowIfHostStopped();
        string tenant = "bounded-" + Guid.NewGuid().ToString("N");
        string directory = Path.Combine(Environment.GetEnvironmentVariable("BOUNDED_IDENTITY_EVIDENCE_DIR")
            ?? Path.GetTempPath(), "bounded-identity-" + tenant);
        Directory.CreateDirectory(directory);
        var pids = new List<int>();
        foreach (string phase in inheritOwner ? new[] { "stage", "promote", "resume", "inherited" } : new[] { "stage", "promote", "resume" })
        {
            string prefix = Path.Combine(directory, (bufferedOwner ? "buffered-" : "streamed-") + count + "-" + phase);
            var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            start.ArgumentList.Add(typeof(ProjectionBoundedIdentityProcessWorkerTests).Assembly.Location);
            start.ArgumentList.Add("-class");
            start.ArgumentList.Add(typeof(ProjectionBoundedIdentityProcessWorkerTests).FullName!);
            start.ArgumentList.Add("-explicit");
            start.ArgumentList.Add("only");
            start.Environment["BOUNDED_IDENTITY_PHASE"] = phase;
            start.Environment["BOUNDED_IDENTITY_BUFFERED"] = bufferedOwner ? "true" : "false";
            start.Environment["BOUNDED_IDENTITY_INHERIT_OWNER"] = inheritOwner ? "true" : "false";
            start.Environment["BOUNDED_IDENTITY_TENANT"] = tenant;
            start.Environment["BOUNDED_IDENTITY_ENDPOINT"] = fixture.DaprGrpcEndpoint;
            start.Environment["BOUNDED_IDENTITY_COUNT"] = count.ToString(System.Globalization.CultureInfo.InvariantCulture);
            start.Environment["BOUNDED_IDENTITY_EVIDENCE"] = prefix + ".json";
            var elapsed = Stopwatch.StartNew();
            using var process = Process.Start(start).ShouldNotBeNull();
            pids.Add(process.Id);
            Task<string> stdout = process.StandardOutput.ReadToEndAsync(), stderr = process.StandardError.ReadToEndAsync();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(20));
            try { await process.WaitForExitAsync(timeout.Token); }
            catch (OperationCanceledException)
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(CancellationToken.None);
                throw;
            }
            elapsed.Stop();
            string output = await stdout + "\n" + await stderr;
            await File.WriteAllTextAsync(prefix + ".log", output, TestContext.Current.CancellationToken);
            process.ExitCode.ShouldBe(phase == (inheritOwner ? "inherited" : "resume") ? 0 : 73, output);
            var proof = JsonNode.Parse(await File.ReadAllTextAsync(prefix + ".json", TestContext.Current.CancellationToken))!;
            proof["pid"]!.GetValue<int>().ShouldBe(process.Id);
            var observed = proof["observations"]!.AsObject();
            if (phase == "stage")
            {
                observed["phase"]!.GetValue<string>().ShouldBe("AfterInstallOperation");
                observed["ordinal"]!.GetValue<int>().ShouldBe(0);
                observed["preparedMarkerObserved"]!.GetValue<bool>().ShouldBeTrue();
                observed["participantInstalled"]!.GetValue<bool>().ShouldBeTrue();
                observed["stageReturned"]!.GetValue<bool>().ShouldBeFalse();
                observed["stageSealed"]!.GetValue<bool>().ShouldBeFalse();
                observed["completedStagePages"]!.GetValue<int>().ShouldBe(0);
            }
            else if (phase != "inherited")
            {
                observed["firstOwnerSeeded"]!.GetValue<bool>().ShouldBeTrue();
                observed["secondOwnerCheckpointAbsent"]!.GetValue<bool>().ShouldBeTrue();
                observed["handoffFenceHeld"]!.GetValue<bool>().ShouldBeTrue();
                observed[phase == "promote" ? "secondOwnerEpochInstalled" : "partialHandoffRecovered"]!.GetValue<bool>().ShouldBeTrue();
            }
            if (inheritOwner && (phase is "resume" or "inherited"))
            {
                observed["originalOwnerOmitted"]!.GetValue<bool>().ShouldBeTrue();
                observed["retainedProofEpoch"]!.GetValue<long>().ShouldBeLessThan(observed["selectedGeneration"]!.GetValue<long>());
                string checkpoint = observed["inheritedCheckpointSha256"]!.GetValue<string>();
                string checkpointFile = Path.Combine(directory, (bufferedOwner ? "buffered-" : "streamed-") + count + "-resume.json");
                var promoted = JsonNode.Parse(await File.ReadAllTextAsync(checkpointFile, TestContext.Current.CancellationToken))!;
                checkpoint.ShouldBe(promoted["observations"]!["inheritedCheckpointSha256"]!.GetValue<string>());
                if (phase == "inherited") observed["unchangedReplayVerified"]!.GetValue<bool>().ShouldBeTrue();
            }
            TestContext.Current.TestOutputHelper?.WriteLine($"BoundedIdentity phase={phase} count={count} pid={process.Id} elapsedMs={elapsed.ElapsedMilliseconds} evidence={prefix}.json");
        }
        pids.Distinct().Count().ShouldBe(inheritOwner ? 4 : 3);
    }
}

/// <summary>Isolated parallel class for the 32,769-event bounded-identity live scale qualification.</summary>
[Trait("Category", "LiveSidecar")]
public sealed class ProjectionBoundedIdentityScale32769LiveTests(DaprStateSidecarFixture fixture)
    : IClassFixture<DaprStateSidecarFixture>
{
    /// <summary>Qualifies 32,769-event staging and promoted handoff across distinct processes in parallel with the 10,001-event tier.</summary>
    [Theory(Explicit = true)]
    [Trait("Lane", "LiveScale")]
    [InlineData(32_769, false, Traits = ["DispatcherOwner", "streamed"])]
    [InlineData(32_769, true, Traits = ["DispatcherOwner", "buffered"])]
    public Task ProductionDispatcherResumesStagingAndPromotedHandoffAcrossDistinctProcesses(int count, bool bufferedOwner)
        => ProjectionBoundedIdentityLiveTests.RunProcessReplacementAsync(fixture, count, bufferedOwner, inheritOwner: false);
}
