using Hexalith.EventStore.Client.Projections;

namespace Hexalith.EventStore.Testing.Integration.Tests;

/// <summary>Concrete pass-through subclass of <see cref="DaprReadModelStoreDecorator"/> for capability delegation tests.</summary>
internal sealed class PassThroughDaprReadModelStoreDecorator(DaprReadModelStore inner)
    : DaprReadModelStoreDecorator(inner);
