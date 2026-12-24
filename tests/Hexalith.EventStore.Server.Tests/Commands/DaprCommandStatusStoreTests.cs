
using Dapr;
using Dapr.Client;

using Grpc.Core;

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
    public async Task RestrictedStatusRequestsUseStrongReads()
    {
        _options.Value.RestrictedArchives = true;
        var token = TestContext.Current.CancellationToken;
        _ = await CreateStore().ReadStatusAsync("tenant-a", "message", token);
        _ = await _daprClient.Received(1).GetStateAndETagAsync<CommandStatusRecord>(
            "statestore", "tenant-a:message:status", ConsistencyMode.Strong, cancellationToken: token);
    }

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

        _ = _daprClient.GetStateAndETagAsync<CommandStatusRecord>(
            "statestore",
            "tenant-a:message-123:status",
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns((expected, "etag-1"));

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

        _ = _daprClient.GetStateAndETagAsync<CommandStatusRecord>(
            Arg.Any<string>(),
            Arg.Any<string>(),
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(((CommandStatusRecord)null!, string.Empty));

        // Act
        CommandStatusRecord? result = await store.ReadStatusAsync("tenant-a", "corr-missing", CancellationToken.None);

        // Assert
        result.ShouldBeNull();
    }

    [Fact]
    public async Task ReadStatusAsync_DaprClientThrows_LogsWarningAndReturnsNull() {
        // Arrange
        DaprCommandStatusStore store = CreateStore();

        _ = _daprClient.GetStateAndETagAsync<CommandStatusRecord>(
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
    public async Task ObserveStatusAsync_ExistingKey_ReturnsFoundObservationWithETag()
    {
        // Arrange
        DaprCommandStatusStore store = CreateStore();
        var expected = new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "agg-1", 2, null, null, null, "message-123", "corr-123")
        {
            Domain = "orders",
            CommittedEventSequence = 5,
        };

        _ = _daprClient.GetStateAndETagAsync<CommandStatusRecord>(
            "statestore",
            "tenant-a:message-123:status",
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns((expected, "etag-42"));

        // Act
        CommandStatusObservation observation = await store.ObserveStatusAsync("tenant-a", "message-123", CancellationToken.None);

        // Assert
        observation.Outcome.ShouldBe(CommandStatusObservationOutcome.Found);
        observation.IsDefinitive.ShouldBeTrue();
        observation.Record.ShouldBe(expected);
        observation.ETag.ShouldBe("etag-42");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ObserveStatusAsync_ExistingKeyWithMissingOrBlankETag_ReturnsFoundWithNullETag(string? rawETag)
    {
        // Arrange
        DaprCommandStatusStore store = CreateStore();
        var expected = new CommandStatusRecord(CommandStatus.Received, DateTimeOffset.UtcNow, "agg-1", null, null, null, null, "message-123", "corr-123");

        _ = _daprClient.GetStateAndETagAsync<CommandStatusRecord>(
            "statestore",
            "tenant-a:message-123:status",
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns((expected, rawETag!));

        // Act
        CommandStatusObservation observation = await store.ObserveStatusAsync("tenant-a", "message-123", CancellationToken.None);
        CommandStatusRecord? readRecord = await store.ReadStatusAsync("tenant-a", "message-123", CancellationToken.None);

        // Assert
        observation.Outcome.ShouldBe(CommandStatusObservationOutcome.Found);
        observation.IsDefinitive.ShouldBeTrue();
        observation.Record.ShouldBe(expected);
        observation.ETag.ShouldBeNull();
        readRecord.ShouldBe(expected);
    }

    [Fact]
    public async Task ObserveStatusAsync_NonExistentKey_ReturnsNotFoundObservation()
    {
        // Arrange
        DaprCommandStatusStore store = CreateStore();

        _ = _daprClient.GetStateAndETagAsync<CommandStatusRecord>(
            Arg.Any<string>(),
            Arg.Any<string>(),
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(((CommandStatusRecord)null!, string.Empty));

        // Act
        CommandStatusObservation observation = await store.ObserveStatusAsync("tenant-a", "message-missing", CancellationToken.None);

        // Assert
        observation.Outcome.ShouldBe(CommandStatusObservationOutcome.NotFound);
        observation.IsDefinitive.ShouldBeTrue();
        observation.Record.ShouldBeNull();
        observation.ETag.ShouldBeNull();
    }

    [Fact]
    public async Task ObserveStatusAsync_NullRecordWithNonEmptyETag_ReturnsReadFailedObservation()
    {
        // Arrange
        DaprCommandStatusStore store = CreateStore();

        _ = _daprClient.GetStateAndETagAsync<CommandStatusRecord>(
            Arg.Any<string>(),
            Arg.Any<string>(),
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(((CommandStatusRecord)null!, "etag-orphan"));

        // Act
        CommandStatusObservation observation = await store.ObserveStatusAsync("tenant-a", "message-123", CancellationToken.None);

        // Assert
        observation.Outcome.ShouldBe(CommandStatusObservationOutcome.ReadFailed);
        observation.IsDefinitive.ShouldBeFalse();
        observation.Record.ShouldBeNull();
        observation.ETag.ShouldBeNull();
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

        _ = _daprClient.GetStateAndETagAsync<CommandStatusRecord>(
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

        _ = _daprClient.GetStateAndETagAsync<CommandStatusRecord>(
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
        _ = await _daprClient.DidNotReceiveWithAnyArgs().GetStateAndETagAsync<CommandStatusRecord>(default!, default!, default, default, default);
    }

    [Theory]
    [InlineData("etag-1", "etag-1")]
    [InlineData(null, "")]
    public async Task TryWriteStatusAsync_ValidPrecondition_CallsTrySaveStateWithFirstWriteAndTtlMetadata(
        string? expectedETag,
        string expectedDaprETag)
    {
        // Arrange
        DaprCommandStatusStore store = CreateStore();
        var record = new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "agg-1", 2, null, null, null, "message-123", "corr-123")
        {
            Domain = "orders",
        };
        _ = _daprClient.TrySaveStateAsync(
            "statestore",
            "tenant-a:message-123:status",
            record,
            expectedDaprETag,
            Arg.Is<StateOptions>(opts => opts.Concurrency == ConcurrencyMode.FirstWrite),
            Arg.Is<IReadOnlyDictionary<string, string>>(m => m["ttlInSeconds"] == "86400"),
            Arg.Any<CancellationToken>())
            .Returns(true);

        // Act
        bool saved = await store.TryWriteStatusAsync("tenant-a", "message-123", record, expectedETag, CancellationToken.None);

        // Assert
        saved.ShouldBeTrue();
        _ = await _daprClient.Received(1).TrySaveStateAsync(
            "statestore",
            "tenant-a:message-123:status",
            record,
            expectedDaprETag,
            Arg.Is<StateOptions>(opts => opts.Concurrency == ConcurrencyMode.FirstWrite),
            Arg.Is<IReadOnlyDictionary<string, string>>(m => m["ttlInSeconds"] == "86400"),
            Arg.Any<CancellationToken>());
        await _daprClient.DidNotReceiveWithAnyArgs().SaveStateAsync<CommandStatusRecord>(default!, default!, default!, default, default, default);
    }

    [Fact]
    public async Task TryWriteStatusAsync_WhenDaprReturnsFalse_ReturnsFalseWithoutUnconditionalSave()
    {
        // Arrange
        DaprCommandStatusStore store = CreateStore();
        var record = new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "agg-1", 2, null, null, null);
        _ = _daprClient.TrySaveStateAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            Arg.Any<string>(),
            Arg.Any<StateOptions?>(),
            Arg.Any<IReadOnlyDictionary<string, string>>(),
            Arg.Any<CancellationToken>())
            .Returns(false);

        // Act
        bool saved = await store.TryWriteStatusAsync("tenant-a", "message-123", record, "etag-1", CancellationToken.None);

        // Assert
        saved.ShouldBeFalse();
        await _daprClient.DidNotReceiveWithAnyArgs().SaveStateAsync<CommandStatusRecord>(default!, default!, default!, default, default, default);
    }

    [Theory]
    [InlineData("aborted", "etag-1")]
    [InlineData("failed-precondition", "etag-1")]
    [InlineData("already-exists", null)]
    [InlineData("redis-lua-first-write", null)]
    public async Task TryWriteStatusAsync_ConflictRpcException_ReturnsFalse(string conflictKind, string? expectedETag)
    {
        // Arrange
        DaprCommandStatusStore store = CreateStore();
        var record = new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "agg-1", 2, null, null, null);
        RpcException rpc = conflictKind switch
        {
            "aborted" => new RpcException(new Status(StatusCode.Aborted, "etag mismatch")),
            "failed-precondition" => new RpcException(new Status(StatusCode.FailedPrecondition, "precondition failed")),
            "already-exists" => new RpcException(new Status(StatusCode.AlreadyExists, "key already exists")),
            _ => new RpcException(new Status(
                StatusCode.Internal,
                "ERR Error running script (call to f_0123456789abcdef0123456789abcdef01234567): @user_script:14: user_script:14: failed to set key app||tenant-a:message-123:status script: 0123456789abcdef0123456789abcdef01234567, on @user_script:14.")),
        };
        _ = _daprClient.TrySaveStateAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            Arg.Any<string>(),
            Arg.Any<StateOptions?>(),
            Arg.Any<IReadOnlyDictionary<string, string>>(),
            Arg.Any<CancellationToken>())
            .ThrowsAsync(new DaprException("State operation failed", rpc));

        // Act
        bool saved = await store.TryWriteStatusAsync("tenant-a", "message-123", record, expectedETag, CancellationToken.None);

        // Assert
        saved.ShouldBeFalse();
    }

    [Theory]
    [InlineData("unavailable")]
    [InlineData("dapr-no-rpc")]
    [InlineData("invalid-op")]
    [InlineData("redis-unrelated-key")]
    public async Task TryWriteStatusAsync_TransientOrUnrelatedError_PropagatesException(string errorKind)
    {
        // Arrange
        DaprCommandStatusStore store = CreateStore();
        var record = new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "agg-1", 2, null, null, null);
        Exception error = errorKind switch
        {
            "unavailable" => new DaprException("Sidecar unavailable", new RpcException(new Status(StatusCode.Unavailable, "unavailable"))),
            "dapr-no-rpc" => new DaprException("Transient transport error"),
            "redis-unrelated-key" => new DaprException("State operation failed", new RpcException(
                new Status(StatusCode.Internal, "user_script:14: failed to set key app||other-tenant:other:status"))),
            _ => new InvalidOperationException("Dapr sidecar unavailable"),
        };
        _ = _daprClient.TrySaveStateAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            Arg.Any<string>(),
            Arg.Any<StateOptions?>(),
            Arg.Any<IReadOnlyDictionary<string, string>>(),
            Arg.Any<CancellationToken>())
            .ThrowsAsync(error);

        // Act & Assert
        _ = await Should.ThrowAsync<Exception>(
            () => store.TryWriteStatusAsync("tenant-a", "message-123", record, null, CancellationToken.None));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task TryWriteStatusAsync_BlankNonNullExpectedETag_ThrowsArgumentExceptionWithoutCallingDapr(string invalidETag)
    {
        // Arrange
        DaprCommandStatusStore store = CreateStore();
        var record = new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "agg-1", 2, null, null, null);

        // Act & Assert
        _ = await Should.ThrowAsync<ArgumentException>(
            () => store.TryWriteStatusAsync("tenant-a", "message-123", record, invalidETag, CancellationToken.None));
        _ = await _daprClient.DidNotReceiveWithAnyArgs().TrySaveStateAsync<CommandStatusRecord>(default!, default!, default!, default!, default, default, default);
    }

    [Fact]
    public async Task TryWriteStatusAsync_PreCanceledToken_PropagatesCancellationWithoutCallingDapr()
    {
        // Arrange
        DaprCommandStatusStore store = CreateStore();
        var record = new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "agg-1", 2, null, null, null);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        // Act & Assert
        _ = await Should.ThrowAsync<OperationCanceledException>(
            () => store.TryWriteStatusAsync("tenant-a", "message-123", record, "etag-1", cts.Token));
        _ = await _daprClient.DidNotReceiveWithAnyArgs().TrySaveStateAsync<CommandStatusRecord>(default!, default!, default!, default!, default, default, default);
    }

    [Fact]
    public async Task TryWriteStatusAsync_DaprClientThrowsOperationCanceled_PropagatesCancellation()
    {
        // Arrange
        DaprCommandStatusStore store = CreateStore();
        var record = new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "agg-1", 2, null, null, null);
        _ = _daprClient.TrySaveStateAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            Arg.Any<string>(),
            Arg.Any<StateOptions?>(),
            Arg.Any<IReadOnlyDictionary<string, string>>(),
            Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException("Write canceled"));

        // Act & Assert
        _ = await Should.ThrowAsync<OperationCanceledException>(
            () => store.TryWriteStatusAsync("tenant-a", "message-123", record, "etag-1", CancellationToken.None));
    }

    [Fact]
    public void CommandStatusObservation_IsDefinitive_MatchesOutcomeAndRecordInvariants()
    {
        var record = new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "agg-1", 1, null, null, null);

        CommandStatusObservation.Found(record).IsDefinitive.ShouldBeTrue();
        CommandStatusObservation.Found(record, "etag-1").IsDefinitive.ShouldBeTrue();
        CommandStatusObservation.Found(record, "etag-1").ETag.ShouldBe("etag-1");
        CommandStatusObservation.Found(record, "   ").ETag.ShouldBeNull();
        CommandStatusObservation.NotFound().IsDefinitive.ShouldBeTrue();
        CommandStatusObservation.ReadFailed().IsDefinitive.ShouldBeFalse();
        new CommandStatusObservation(CommandStatusObservationOutcome.Found, null).IsDefinitive.ShouldBeFalse();
        new CommandStatusObservation(CommandStatusObservationOutcome.NotFound, record).IsDefinitive.ShouldBeFalse();
        new CommandStatusObservation(CommandStatusObservationOutcome.NotFound, null, "etag-1").IsDefinitive.ShouldBeFalse();
        new CommandStatusObservation(CommandStatusObservationOutcome.ReadFailed, record).IsDefinitive.ShouldBeFalse();
    }

    [Fact]
    public async Task StrongVersionedStatusCannotAliasOrdinaryOrAnotherExecution()
    {
        var state = new RestrictedArchiveState();
        var token = TestContext.Current.CancellationToken;
        var owner = new CommandStatusOwnership(Guid.NewGuid(), "tenant", "id", "orders", "first", "Place",
            "trace", DateTimeOffset.UtcNow.AddMinutes(2), Guid.NewGuid()) { SchemaVersion = 1 };
        var status = new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow,
            "first", 3, null, null, null, "id", "trace") { Domain = "orders" };
        string address = CommandStatusOwnership.StatusAddress("id", owner.Version);
        await state.Status.WriteStatusAsync("tenant", address, status, token);
        await state.Status.WriteStatusAsync("tenant", "id", status with { EventCount = 99 }, token);
        (await state.Status.ObserveOwnedStatusAsync(owner, token)).Record.ShouldBe(status);
        (await state.Status.ObserveOwnedStatusAsync(owner with { Enrollment = Guid.NewGuid() }, token)).Record.ShouldBeNull();
        (await state.Status.ObserveOwnedStatusAsync(owner with { ArchiveId = Guid.NewGuid() }, token)).Record.ShouldBeNull();
        (await state.Status.ObserveOwnedStatusAsync(owner with { SchemaVersion = 0 }, token)).IsDefinitive.ShouldBeFalse();
        (await state.Status.ObserveOwnedStatusAsync(owner with { ExpiresAt = DateTimeOffset.UtcNow }, token)).IsDefinitive.ShouldBeFalse();
        state.Reads.Count.ShouldBe(3);
        state.Reads.ShouldNotContain("tenant:id:status");
        state.BeforeFetch = _ => throw new IOException("unavailable");
        (await state.Status.ObserveOwnedStatusAsync(owner, token)).Outcome.ShouldBe(CommandStatusObservationOutcome.ReadFailed);
        state.Now = 20;
        state.Keys.ShouldBeEmpty();
    }
}
