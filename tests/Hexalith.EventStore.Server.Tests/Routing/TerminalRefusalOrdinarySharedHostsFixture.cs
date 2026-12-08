using System.Text.Json;

using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.ServiceDefaults.Routing;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Routing;

/// <summary>
/// Shares immutable ordinary-receiver Kestrel hosts across <see cref="TerminalRefusalOrdinaryHttpTests"/>
/// instead of booting 25 separate Kestrel servers serially.
/// </summary>
public sealed class TerminalRefusalOrdinarySharedHostsFixture : IAsyncLifetime
{
    private int _ineligibleResolutions;
    private int _ineligibleCallbacks;
    private int _budgetResolutions;
    private int _budgetCallbacks;

    internal TerminalRefusalHttpFixture ProofMutationHost { get; } = new(ordinaryReceiver: true);

    internal TerminalRefusalHttpFixture IneligibleHost { get; } = new(ordinaryReceiver: true);

    internal TerminalRefusalHttpFixture BudgetHost { get; } = new(ordinaryReceiver: true);

    internal string? ProofMutationMode { get; set; }

    internal int IneligibleResolutions => Volatile.Read(ref _ineligibleResolutions);

    internal int IneligibleCallbacks => Volatile.Read(ref _ineligibleCallbacks);

    internal int BudgetResolutions => Volatile.Read(ref _budgetResolutions);

    internal int BudgetCallbacks => Volatile.Read(ref _budgetCallbacks);

    internal void ResetProofMutationHost()
    {
        ProofMutationMode = null;
        ProofMutationHost.ResetForReuse();
    }

    internal void ResetIneligibleHost()
    {
        Interlocked.Exchange(ref _ineligibleResolutions, 0);
        Interlocked.Exchange(ref _ineligibleCallbacks, 0);
        IneligibleHost.ResetForReuse();
    }

    internal void ResetBudgetHost()
    {
        Interlocked.Exchange(ref _budgetResolutions, 0);
        Interlocked.Exchange(ref _budgetCallbacks, 0);
        BudgetHost.ResetForReuse();
    }

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        Task startProof = ProofMutationHost.StartAsync(knownRule: true, middleware: app => app.Use((context, next) =>
        {
            string? mode = ProofMutationMode;
            if (mode is not null)
            {
                string header = RouteCatalogInvocationHandler.ProcessBindingHeader;
                context.Request.Headers[header].Count.ShouldBe(1);
                context.Request.Headers[header][0].ShouldBe(RouteCatalogActivationBinding.ComputeDigest(ProofMutationHost.Activation));
                if (mode == "missing")
                {
                    context.Request.Headers.Remove(header);
                }

                if (mode == "wrong")
                {
                    context.Request.Headers[header] = new string('0', 64);
                }

                if (mode == "duplicate")
                {
                    context.Request.Headers.Append(header, context.Request.Headers[header][0]);
                }

                if (mode == "other-attempt")
                {
                    context.Request.Headers[header] = RouteCatalogActivationBinding.ComputeDigest(
                        ProofMutationHost.Activation with { AttemptId = "different-attempt" });
                }
            }

            return next(context);
        }));

        Task startIneligible = IneligibleHost.StartAsync(registerRule: false, commandByteBudget: 256, configure: services =>
        {
            services.AddScoped(_ =>
            {
                Interlocked.Increment(ref _ineligibleResolutions);
                return new TerminalRefusalScopedService();
            });
            services.AddEventStoreDomainServiceTerminalRefusal<TerminalRefusalScopedService>(
                "counter",
                "unsupported",
                (_, _, _) =>
                {
                    Interlocked.Increment(ref _ineligibleCallbacks);
                    return Task.FromResult(DomainServiceTerminalRefusal.NoOpinion);
                },
                ConfigureSerializer);
            services.AddEventStoreDomainServiceTerminalRefusal<TerminalRefusalScopedService>(
                "unowned",
                "unsupported",
                (_, _, _) =>
                {
                    Interlocked.Increment(ref _ineligibleCallbacks);
                    return Task.FromResult(DomainServiceTerminalRefusal.NoOpinion);
                },
                ConfigureSerializer);
        });

        Task startBudget = BudgetHost.StartAsync(registerRule: false, commandByteBudget: 256, configure: services =>
        {
            services.AddScoped(_ =>
            {
                Interlocked.Increment(ref _budgetResolutions);
                return new TerminalRefusalScopedService();
            });
            services.AddEventStoreDomainServiceTerminalRefusal<TerminalRefusalScopedService>(
                "counter",
                "unsupported",
                (_, context, _) =>
                {
                    Interlocked.Increment(ref _budgetCallbacks);
                    context.Extensions!["clé😀"].ShouldBe("é😀");
                    return Task.FromResult(DomainServiceTerminalRefusal.Reject(new TerminalRefusalRejected("unsupported")));
                },
                ConfigureSerializer);
        });

        await Task.WhenAll(startProof, startIneligible, startBudget).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await ProofMutationHost.DisposeAsync().ConfigureAwait(false);
        await IneligibleHost.DisposeAsync().ConfigureAwait(false);
        await BudgetHost.DisposeAsync().ConfigureAwait(false);
    }

    private static void ConfigureSerializer(BoundedV1DomainSerializerProfile profile)
        => profile.Add<TerminalRefusalRejected>(
            "terminal-refusal-rejected",
            "json",
            128,
            (value, stream, token) => JsonSerializer.SerializeAsync(stream, value, cancellationToken: token));
}
