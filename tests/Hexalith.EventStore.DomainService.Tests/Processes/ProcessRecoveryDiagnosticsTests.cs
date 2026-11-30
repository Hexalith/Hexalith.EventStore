using System.Collections.Concurrent;
using System.Diagnostics.Metrics;

using Hexalith.EventStore.Client.Effects;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Processes;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.DomainService.Tests.Fixtures;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests.Processes;

/// <summary>Exercises the hosted recovery diagnostics and their data boundary.</summary>
public sealed class ProcessRecoveryDiagnosticsTests
{
    /// <summary>A failed pass logs fixed fields, emits metrics, and yields to a successful persisted sweep.</summary>
    [Fact]
    public async Task HostedPassFaultEmitsBoundedDiagnosticsAndContinuesRecovery()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        var logger = new ReminderDiagnosticLogger<ProcessRecoveryDiagnostics>();
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddSingleton<ILogger<ProcessRecoveryDiagnostics>>(logger);
        builder.Services.AddSingleton<IReadModelStore>(new FaultOnceOnSweepReadStore(new InMemoryReadModelStore()));
        builder.Services.AddSingleton(Substitute.For<IEventStoreGatewayClient>());
        builder.Services.AddSingleton(Substitute.For<ITrustedEffectSubmitter>());
        builder.Services.AddSingleton(Substitute.For<IProcessDelegationProvider>());
        builder.Services.AddSingleton(Substitute.For<IProcessDispositionAuthorizer>());
        builder.Services.AddSingleton(Substitute.For<IProcessDispositionAuditSink>());
        builder.Services.AddEventStoreProcesses<EmptyCatalog, EmptyTranslator>(
            options => options.ReconciliationInterval = TimeSpan.FromSeconds(1));
        using IHost host = builder.Build();
        var diagnostics = host.Services.GetRequiredService<ProcessRecoveryDiagnostics>();
        var measurements = new ConcurrentQueue<(string Name, long Value, KeyValuePair<string, object?>[] Tags)>();
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, active) =>
        {
            if (ReferenceEquals(instrument.Meter, diagnostics.Meter))
                active.EnableMeasurementEvents(instrument);
        };
        listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
        {
            measurements.Enqueue((instrument.Name, value, tags.ToArray()));
            if (tags.Length == 1 && Equals(tags[0].Value, "cycle-complete"))
                completed.TrySetResult();
        });
        listener.Start();

        await host.StartAsync(cancellationToken);
        try
        {
            await completed.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            ProcessSweepState sweep = await host.Services.GetRequiredService<ProcessSweepStore>().GetAsync(cancellationToken);
            sweep.Complete.ShouldBeTrue();
            sweep.Unresolved.ShouldBe(0);
            host.Services.GetRequiredService<ProcessReconciler>().LocalFailureReason.ShouldBeNull();
        }
        finally
        {
            await host.StopAsync(CancellationToken.None);
        }

        measurements.Where(entry => entry.Name == "eventstore.process.reconciliation.passes")
            .Take(2).Select(entry => entry.Tags.Single()).ShouldBe(
            [
                new KeyValuePair<string, object?>("process.outcome", "failed"),
                new KeyValuePair<string, object?>("process.outcome", "cycle-complete"),
            ]);
        var failure = measurements.Single(entry => entry.Name == "eventstore.process.recovery.failures");
        failure.Value.ShouldBe(1);
        failure.Tags.ShouldBe(
        [
            new KeyValuePair<string, object?>("process.stage", "hosted-pass"),
            new KeyValuePair<string, object?>("process.failure.kind", "deadline"),
        ]);
        var log = logger.Entries.ShouldHaveSingleItem();
        log.Level.ShouldBe(LogLevel.Warning);
        log.Exception.ShouldBeNull();
        log.Fields["Stage"].ShouldBe("hosted-pass");
        log.Fields["FailureKind"].ShouldBe("deadline");
        log.Message.ShouldBe("Process recovery failed at hosted-pass with deadline.");
    }
}
