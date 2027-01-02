using Dapr.Client;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Testing.Integration;

using Microsoft.Extensions.Options;

using Shouldly;

namespace Hexalith.EventStore.Testing.Integration.Tests;

public class DaprReadModelStoreDecoratorTests {
    [Fact]
    public void DecoratorImplementsEveryProductionAdapterCapability() {
        // Callers probe optional capabilities with `is IReadModel*` checks, so a capability the adapter gains
        // but the decorator misses would silently disable that behavior behind a fixture's injected failure.
        Type[] adapterCapabilities = typeof(DaprReadModelStore).GetInterfaces();
        Type[] decoratorCapabilities = typeof(DaprReadModelStoreDecorator).GetInterfaces();

        adapterCapabilities.ShouldContain(typeof(IReadModelStore));
        adapterCapabilities.Except(decoratorCapabilities).Select(type => type.FullName).ShouldBeEmpty(
            "DaprReadModelStoreDecorator must forward every interface DaprReadModelStore implements");
    }

    [Fact]
    public void DecoratorForwardsConfiguredBatchStoreProfile() {
        var options = new ReadModelBatchOptions();
        options.StoreProfiles["qualified-store"] = ReadModelBatchStoreProfile.TransactionQualified;
        using DaprClient daprClient = new DaprClientBuilder().Build();
        var adapter = new DaprReadModelStore(daprClient, Options.Create(options));
        IReadModelBatchStore decorator = new PassThroughDaprReadModelStoreDecorator(adapter);

        decorator.GetStoreProfile("qualified-store").ShouldBe(ReadModelBatchStoreProfile.TransactionQualified);
        decorator.GetStoreProfile("default-store").ShouldBe(ReadModelBatchStoreProfile.Resumable);
    }
}
