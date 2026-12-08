namespace Hexalith.EventStore.Server.Tests.Routing;

/// <summary>
/// Shares four immutable <c>TestServer</c> host configurations across <see cref="TerminalRefusalHttpTests"/>
/// instead of constructing ~70 identical hosts serially.
/// </summary>
public sealed class TerminalRefusalSharedHostsFixture : IAsyncLifetime
{
    internal TerminalRefusalHttpFixture DefaultHost { get; } = new();

    internal TerminalRefusalHttpFixture UnregisteredHost { get; } = new();

    internal TerminalRefusalHttpFixture KnownRuleHost { get; } = new();

    internal TerminalRefusalHttpFixture Budget128Host { get; } = new();

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(
            DefaultHost.StartAsync(),
            UnregisteredHost.StartAsync(registerRule: false, knownRule: false),
            KnownRuleHost.StartAsync(registerRule: true, knownRule: true),
            Budget128Host.StartAsync(commandByteBudget: 128)).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await DefaultHost.DisposeAsync().ConfigureAwait(false);
        await UnregisteredHost.DisposeAsync().ConfigureAwait(false);
        await KnownRuleHost.DisposeAsync().ConfigureAwait(false);
        await Budget128Host.DisposeAsync().ConfigureAwait(false);
    }
}
