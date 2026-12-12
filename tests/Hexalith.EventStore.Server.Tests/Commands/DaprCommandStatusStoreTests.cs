
using Dapr;
using Dapr.Client;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Server.Commands;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Commands;

public class DaprCommandStatusStoreTests {
    private readonly DaprClient _daprClient = Substitute.For<DaprClient>();
    private readonly IOptions<CommandStatusOptions> _options = Options.Create(new CommandStatusOptions());
    private readonly ILogger<DaprCommandStatusStore> _logger = NullLogger<DaprCommandStatusStore>.Instance;

    private DaprCommandStatusStore CreateStore() => new(_daprClient, _options, _logger);

    [Fact]
    public async Task WriteStatusAsync_ValidStatus_CallsSaveStateWithCorrectKey() {
        // Arrange
        DaprCommandStatusStore store = CreateStore();
        var record = new CommandStatusRecord(CommandStatus.Received, DateTimeOffset.UtcNow, "agg-1", null, null, null, null);

        // Act
        await store.WriteStatusAsync("tenant-a", "message-123", record, CancellationToken.None);

        // Assert
        await _daprClient.Received(1).SaveStateAsync(
            "statestore",
            "tenant-a:message-123:status",
            record,
            stateOptions: Arg.Any<StateOptions?>(),
            metadata: Arg.Is<IReadOnlyDictionary<string, string>>(m => m.ContainsKey("ttlInSeconds")),
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task WriteStatusAsync_IncludesTtlMetadata_Default86400Seconds() {
        // Arrange
        DaprCommandStatusStore store = CreateStore();
        var record = new CommandStatusRecord(CommandStatus.Received, DateTimeOffset.UtcNow, "agg-1", null, null, null, null);

        // Act
        await store.WriteStatusAsync("tenant-a", "corr-123", record, CancellationToken.None);

        // Assert
        await _daprClient.Received(1).SaveStateAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            stateOptions: Arg.Any<StateOptions?>(),
            metadata: Arg.Is<IReadOnlyDictionary<string, string>>(m => m["ttlInSeconds"] == "86400"),
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task WriteStatusAsync_DaprClientThrows_PropagatesException() {
        // Arrange
        DaprCommandStatusStore store = CreateStore();
        var record = new CommandStatusRecord(CommandStatus.Received, DateTimeOffset.UtcNow, "agg-1", null, null, null, null);

        _ = _daprClient.SaveStateAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            stateOptions: Arg.Any<StateOptions?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Dapr sidecar unavailable"));

        // Act & Assert - exception propagates to caller (advisory handling is caller's responsibility)
        _ = await Should.ThrowAsync<InvalidOperationException>(
            () => store.WriteStatusAsync("tenant-a", "corr-123", record, CancellationToken.None));
    }

    [Fact]
    public async Task ReadStatusAsync_ExistingKey_ReturnsRecord() {
        // Arrange
        DaprCommandStatusStore store = CreateStore();
        var expected = new CommandStatusRecord(CommandStatus.Received, DateTimeOffset.UtcNow, "agg-1", null, null, null, null);

        _ = _daprClient.GetStateAsync<CommandStatusRecord>(
            "statestore",
            "tenant-a:message-123:status",
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(expected);

        // Act
        CommandStatusRecord? result = await store.ReadStatusAsync("tenant-a", "message-123", CancellationToken.None);

        // Assert
        _ = result.ShouldNotBeNull();
        result.ShouldBe(expected);
    }

    [Fact]
    public async Task ReadStatusAsync_NonExistentKey_ReturnsNull() {
        // Arrange
        DaprCommandStatusStore store = CreateStore();

        _ = _daprClient.GetStateAsync<CommandStatusRecord>(
            Arg.Any<string>(),
            Arg.Any<string>(),
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns((CommandStatusRecord)null!);

        // Act
        CommandStatusRecord? result = await store.ReadStatusAsync("tenant-a", "corr-missing", CancellationToken.None);

        // Assert
        result.ShouldBeNull();
    }

    [Fact]
    public async Task ReadStatusAsync_DaprClientThrows_LogsWarningAndReturnsNull() {
        // Arrange
        DaprCommandStatusStore store = CreateStore();

        _ = _daprClient.GetStateAsync<CommandStatusRecord>(
            Arg.Any<string>(),
            Arg.Any<string>(),
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Dapr sidecar unavailable"));

        // Act
        CommandStatusRecord? result = await store.ReadStatusAsync("tenant-a", "corr-123", CancellationToken.None);

        // Assert
        result.ShouldBeNull();
    }

    [Fact]
    public async Task ObserveStatusAsync_ExistingKey_ReturnsFoundObservation()
    {
        // Arrange
        DaprCommandStatusStore store = CreateStore();
        var expected = new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "agg-1", 2, null, null, null, "message-123", "corr-123")
        {
            Domain = "orders",
            CommittedEventSequence = 5,
        };

        _ = _daprClient.GetStateAsync<CommandStatusRecord>(
            "statestore",
            "tenant-a:message-123:status",
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(expected);

        // Act
        CommandStatusObservation observation = await store.ObserveStatusAsync("tenant-a", "message-123", CancellationToken.None);

        // Assert
        observation.Outcome.ShouldBe(CommandStatusObservationOutcome.Found);
        observation.IsDefinitive.ShouldBeTrue();
        observation.Record.ShouldBe(expected);
    }

    [Fact]
    public async Task ObserveStatusAsync_NonExistentKey_ReturnsNotFoundObservation()
    {
        // Arrange
        DaprCommandStatusStore store = CreateStore();

        _ = _daprClient.GetStateAsync<CommandStatusRecord>(
            Arg.Any<string>(),
            Arg.Any<string>(),
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns((CommandStatusRecord)null!);

        // Act
        CommandStatusObservation observation = await store.ObserveStatusAsync("tenant-a", "message-missing", CancellationToken.None);

        // Assert
        observation.Outcome.ShouldBe(CommandStatusObservationOutcome.NotFound);
        observation.IsDefinitive.ShouldBeTrue();
        observation.Record.ShouldBeNull();
    }

    [Theory]
    [InlineData("dapr")]
    [InlineData("http")]
    [InlineData("io")]
    [InlineData("invalid-op")]
    public async Task ObserveStatusAsync_TransientReadFailure_ReturnsReadFailedObservation(string failureKind)
    {
        // Arrange
        DaprCommandStatusStore store = CreateStore();
        Exception exception = failureKind switch
        {
            "dapr" => new DaprException("State store unavailable"),
            "http" => new HttpRequestException("Sidecar connection reset"),
            "io" => new IOException("Transient read error"),
            _ => new InvalidOperationException("Dapr sidecar unavailable"),
        };

        _ = _daprClient.GetStateAsync<CommandStatusRecord>(
            Arg.Any<string>(),
            Arg.Any<string>(),
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(exception);

        // Act
        CommandStatusObservation observation = await store.ObserveStatusAsync("tenant-a", "message-123", CancellationToken.None);

        // Assert
        observation.Outcome.ShouldBe(CommandStatusObservationOutcome.ReadFailed);
        observation.IsDefinitive.ShouldBeFalse();
        observation.Record.ShouldBeNull();
    }

    [Fact]
    public async Task ObserveStatusAsync_DaprClientThrowsOperationCanceled_PropagatesCancellation()
    {
        // Arrange
        DaprCommandStatusStore store = CreateStore();

        _ = _daprClient.GetStateAsync<CommandStatusRecord>(
            Arg.Any<string>(),
            Arg.Any<string>(),
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException("Read canceled"));

        // Act & Assert
        _ = await Should.ThrowAsync<OperationCanceledException>(
            () => store.ObserveStatusAsync("tenant-a", "message-123", CancellationToken.None));
    }

    [Fact]
    public async Task ObserveStatusAsync_PreCanceledToken_PropagatesCancellationWithoutCallingDapr()
    {
        // Arrange
        DaprCommandStatusStore store = CreateStore();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        // Act & Assert
        _ = await Should.ThrowAsync<OperationCanceledException>(
            () => store.ObserveStatusAsync("tenant-a", "message-123", cts.Token));
        _ = await _daprClient.DidNotReceiveWithAnyArgs().GetStateAsync<CommandStatusRecord>(default!, default!, default, default, default);
    }

    [Fact]
    public void CommandStatusObservation_IsDefinitive_MatchesOutcomeAndRecordInvariants()
    {
        var record = new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "agg-1", 1, null, null, null);

        CommandStatusObservation.Found(record).IsDefinitive.ShouldBeTrue();
        CommandStatusObservation.NotFound().IsDefinitive.ShouldBeTrue();
        CommandStatusObservation.ReadFailed().IsDefinitive.ShouldBeFalse();
        new CommandStatusObservation(CommandStatusObservationOutcome.Found, null).IsDefinitive.ShouldBeFalse();
        new CommandStatusObservation(CommandStatusObservationOutcome.NotFound, record).IsDefinitive.ShouldBeFalse();
        new CommandStatusObservation(CommandStatusObservationOutcome.ReadFailed, record).IsDefinitive.ShouldBeFalse();
    }
}
