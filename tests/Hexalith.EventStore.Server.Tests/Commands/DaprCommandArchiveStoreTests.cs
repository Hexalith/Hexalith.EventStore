using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Server.Commands;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Commands;

public class DaprCommandArchiveStoreTests {
    private readonly DaprClient _daprClient = Substitute.For<DaprClient>();
    private readonly IOptions<CommandStatusOptions> _options = Options.Create(new CommandStatusOptions());

    private DaprCommandArchiveStore CreateStore() => new(_daprClient, _options, NullLogger<DaprCommandArchiveStore>.Instance);

    private static ArchivedCommand CurrentCommand() => new("tenant-a", "party", "party-1", "RebindHumanActorBinding",
        """{"bindingPurpose":"receipt-v1"}"""u8.ToArray(), null, DateTimeOffset.UtcNow, "message", "trace");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RefusesCurrentWritesBeforeAnyArchiveOrOwnershipChange(bool restricted)
    {
        _options.Value.RestrictedArchives = restricted;
        var store = CreateStore();
        var command = CurrentCommand();
        var token = TestContext.Current.CancellationToken;
        await Should.ThrowAsync<OwnerCommandRefusedException>(() => store.WriteCommandAsync("tenant-a", "message", command, token));
        var enrolled = command with { StatusEnrollment = Guid.NewGuid() };
        await Should.ThrowAsync<OwnerCommandRefusedException>(() => store.WriteOwnedCommandAsync(enrolled, Guid.NewGuid(), token));
        _daprClient.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExistingProtectedArchiveIsNeitherReturnedNorTreatedAsMissing(bool restricted)
    {
        _options.Value.RestrictedArchives = restricted;
        var token = TestContext.Current.CancellationToken;
        _daprClient.GetStateAsync<ArchivedCommand>("statestore", "tenant-a:message:command",
            Arg.Any<ConsistencyMode?>(), cancellationToken: token).Returns(CurrentCommand());
        var error = await Should.ThrowAsync<OwnerCommandRefusedException>(
            () => CreateStore().ReadCommandAsync("tenant-a", "message", token));
        error.Code.ShouldBe("current_binding_unavailable");
    }

    [Fact]
    public async Task MatchingStatusOwnershipCannotReleaseAnExistingCurrentArchive()
    {
        _options.Value.RestrictedArchives = true;
        var token = TestContext.Current.CancellationToken;
        var command = CurrentCommand() with { StatusEnrollment = Guid.NewGuid() };
        var owner = CommandStatusOwnership.Create(command, "tenant-a", "message", DateTimeOffset.UtcNow.AddMinutes(1),
            Guid.NewGuid()).ShouldNotBeNull();
        _daprClient.GetStateAsync<ArchivedCommand>("statestore", DaprCommandArchiveStore.VersionKey(owner),
            ConsistencyMode.Strong, cancellationToken: token).Returns(command);
        await Should.ThrowAsync<OwnerCommandRefusedException>(() => CreateStore().ReadOwnedCommandAsync(owner, token));
    }

    private static ArchivedCommand CreateTestCommand() => new(
        Tenant: "tenant-a",
        Domain: "orders",
        AggregateId: "agg-001",
        CommandType: "CreateOrder",
        Payload: [1, 2, 3],
        Extensions: null,
        OriginalTimestamp: DateTimeOffset.UtcNow);

    [Fact]
    public async Task RestrictedArchiveCommitsOwnershipAndPayloadWithTheSameLifetime()
    {
        _options.Value.RestrictedArchives = true;
        var store = CreateStore();
        var command = CreateTestCommand() with { MessageId = "message", CorrelationId = "trace", StatusEnrollment = Guid.NewGuid() };
        var token = TestContext.Current.CancellationToken;
        await store.WriteCommandAsync("tenant-a", "message", command, token);
        var operations = _daprClient.ReceivedCalls()
            .Single(call => call.GetMethodInfo().Name == nameof(DaprClient.ExecuteStateTransactionAsync))
            .GetArguments()[1].ShouldBeAssignableTo<IReadOnlyList<StateTransactionRequest>>();
        operations.Count.ShouldBe(2);
        operations[0].Key.ShouldStartWith("tenant-a:message:command:version:");
        operations[1].Key.ShouldBe("tenant-a:message:command:status-owner");
        foreach (var operation in operations)
        {
            operation.Metadata!["ttlInSeconds"].ShouldBe("86400");
            operation.OperationType.ShouldBe(StateOperationType.Upsert);
        }
        var original = JsonSerializer.Deserialize<ArchivedCommand>(operations[0].Value!, _daprClient.JsonSerializerOptions).ShouldNotBeNull();
        original.Payload.ShouldBe(command.Payload);
        original.StatusEnrollment.ShouldBe(command.StatusEnrollment);
        var owner = JsonSerializer.Deserialize<CommandStatusOwnership>(operations[1].Value!, _daprClient.JsonSerializerOptions).ShouldNotBeNull();
        owner.Authorizes(command.StatusEnrollment!.Value, "tenant-a", "message").ShouldBeTrue();
        using var json = JsonDocument.Parse(operations[1].Value!);
        json.RootElement.EnumerateObject().Any(p => p.Name.Equals("payload", StringComparison.OrdinalIgnoreCase)).ShouldBeFalse();
        _daprClient.ClearReceivedCalls();
        _daprClient.GetStateAsync<CommandStatusOwnership>("statestore", operations[1].Key, ConsistencyMode.Strong,
            cancellationToken: token).Returns(owner);
        (await store.ReadStatusOwnershipAsync("tenant-a", "message", token)).ShouldBe(owner);
        await _daprClient.DidNotReceiveWithAnyArgs().GetStateAsync<ArchivedCommand>(default!, default!, cancellationToken: default);
        _daprClient.GetStateAsync<ArchivedCommand>("statestore", operations[0].Key, ConsistencyMode.Strong,
            cancellationToken: token).Returns(command);
        (await store.ReadOwnedCommandAsync(owner with { Enrollment = Guid.NewGuid() }, token)).ShouldBeNull();
        (await store.ReadOwnedCommandAsync(owner with { CorrelationId = "different" }, token)).ShouldBeNull();
        await _daprClient.DidNotReceive().GetStateAsync<ArchivedCommand>("statestore", operations[0].Key,
            ConsistencyMode.Strong, cancellationToken: token);
        (await store.ReadOwnedCommandAsync(owner, token)).ShouldBe(command);
        (await store.ReadCommandAsync("tenant-a", "message", token)).ShouldBe(command);
        _daprClient.ClearReceivedCalls();
        await store.WriteCommandAsync("tenant-a", "message", command with { StatusEnrollment = null }, token);
        var replacement = _daprClient.ReceivedCalls()
            .Single(call => call.GetMethodInfo().Name == nameof(DaprClient.ExecuteStateTransactionAsync))
            .GetArguments()[1].ShouldBeAssignableTo<IReadOnlyList<StateTransactionRequest>>();
        replacement[0].Key.ShouldBe("tenant-a:message:command");
        replacement[1].Key.ShouldBe(operations[1].Key);
        replacement[1].OperationType.ShouldBe(StateOperationType.Delete);
    }

    [Fact]
    public async Task RestrictedArchiveNeverFallsBackWhenTransactionFails()
    {
        var command = CreateTestCommand() with { MessageId = "message", CorrelationId = "trace", StatusEnrollment = Guid.NewGuid() };
        var token = TestContext.Current.CancellationToken;
        _options.Value.RestrictedArchives = true;
        _daprClient.ExecuteStateTransactionAsync("statestore", Arg.Any<IReadOnlyList<StateTransactionRequest>>(),
            cancellationToken: token).ThrowsAsync(new InvalidOperationException());
        await Should.ThrowAsync<InvalidOperationException>(() => CreateStore().WriteCommandAsync("tenant-a", "message", command, token));
        await _daprClient.DidNotReceiveWithAnyArgs().SaveStateAsync<ArchivedCommand>(default!, default!, default!, cancellationToken: default);
    }

    [Fact]
    public async Task WriteCommandAsync_ValidCommand_CallsSaveStateWithCorrectKey() {
        // Arrange
        DaprCommandArchiveStore store = CreateStore();
        ArchivedCommand command = CreateTestCommand();

        // Act
        await store.WriteCommandAsync("tenant-a", "message-123", command, CancellationToken.None);

        // Assert
        await _daprClient.Received(1).SaveStateAsync(
            "statestore",
            "tenant-a:message-123:command",
            command,
            stateOptions: Arg.Any<StateOptions?>(),
            metadata: Arg.Is<IReadOnlyDictionary<string, string>>(m => m.ContainsKey("ttlInSeconds")),
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task WriteCommandAsync_IncludesTtlMetadata_Default86400Seconds() {
        // Arrange
        DaprCommandArchiveStore store = CreateStore();
        ArchivedCommand command = CreateTestCommand();

        // Act
        await store.WriteCommandAsync("tenant-a", "corr-123", command, CancellationToken.None);

        // Assert
        await _daprClient.Received(1).SaveStateAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<ArchivedCommand>(),
            stateOptions: Arg.Any<StateOptions?>(),
            metadata: Arg.Is<IReadOnlyDictionary<string, string>>(m => m["ttlInSeconds"] == "86400"),
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task WriteCommandAsync_DaprClientThrows_PropagatesException() {
        // Arrange
        DaprCommandArchiveStore store = CreateStore();
        ArchivedCommand command = CreateTestCommand();

        _ = _daprClient.SaveStateAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<ArchivedCommand>(),
            stateOptions: Arg.Any<StateOptions?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Dapr sidecar unavailable"));

        // Act & Assert - exception propagates to caller (advisory handling is caller's responsibility)
        _ = await Should.ThrowAsync<InvalidOperationException>(
            () => store.WriteCommandAsync("tenant-a", "corr-123", command, CancellationToken.None));
    }

    [Fact]
    public async Task ReadCommandAsync_ExistingKey_ReturnsArchivedCommand() {
        // Arrange
        DaprCommandArchiveStore store = CreateStore();
        ArchivedCommand expected = CreateTestCommand();

        _ = _daprClient.GetStateAsync<ArchivedCommand>(
            "statestore",
            "tenant-a:message-123:command",
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(expected);

        // Act
        ArchivedCommand? result = await store.ReadCommandAsync("tenant-a", "message-123", CancellationToken.None);

        // Assert
        _ = result.ShouldNotBeNull();
        result.ShouldBe(expected);
    }

    [Fact]
    public async Task ReadCommandAsync_NonExistentKey_ReturnsNull() {
        // Arrange
        DaprCommandArchiveStore store = CreateStore();

        _ = _daprClient.GetStateAsync<ArchivedCommand>(
            Arg.Any<string>(),
            Arg.Any<string>(),
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns((ArchivedCommand)null!);

        // Act
        ArchivedCommand? result = await store.ReadCommandAsync("tenant-a", "corr-missing", CancellationToken.None);

        // Assert
        result.ShouldBeNull();
    }

    [Fact]
    public async Task ReadCommandAsync_DaprClientThrows_LogsWarningAndReturnsNull() {
        // Arrange
        DaprCommandArchiveStore store = CreateStore();

        _ = _daprClient.GetStateAsync<ArchivedCommand>(
            Arg.Any<string>(),
            Arg.Any<string>(),
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Dapr sidecar unavailable"));

        // Act
        ArchivedCommand? result = await store.ReadCommandAsync("tenant-a", "corr-123", CancellationToken.None);

        // Assert
        result.ShouldBeNull();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task InterruptedTransactionExposesOneCompleteState(int step)
    {
        var state = new RestrictedArchiveState { InterruptAt = step };
        var command = CreateTestCommand() with { MessageId = "id", CorrelationId = "trace", StatusEnrollment = Guid.NewGuid() };
        var token = TestContext.Current.CancellationToken;
        await Should.ThrowAsync<IOException>(() => state.Archive.WriteCommandAsync(command.Tenant, "id", command, token));
        state.Keys.Length.ShouldBe(step == 3 ? 2 : 0);
        state.InterruptAt = 0;
        if (step != 3) await state.Archive.WriteCommandAsync(command.Tenant, "id", command, token);
        var owner = (await state.Archive.ReadStatusOwnershipAsync(command.Tenant, "id", token)).ShouldNotBeNull();
        (await state.Archive.ReadOwnedCommandAsync(owner, token)).ShouldNotBeNull().Payload.ShouldBe(command.Payload);
        state.InterruptAt = step;
        await Should.ThrowAsync<IOException>(() => state.Archive.WriteCommandAsync(command.Tenant, "id",
            command with { StatusEnrollment = null, Payload = [8] }, token));
        (await state.Archive.ReadStatusOwnershipAsync(command.Tenant, "id", token)).ShouldBe(step == 3 ? null : owner);
        (await state.Archive.ReadCommandAsync(command.Tenant, "id", token)).ShouldNotBeNull().Payload
            .ShouldBe(step == 3 ? new byte[] { 8 } : command.Payload);
    }

    [Fact]
    public async Task SupersededVersionsAndReceiptHaveIndependentExpiry()
    {
        var state = new RestrictedArchiveState();
        var command = CreateTestCommand() with { MessageId = "id", CorrelationId = "trace", StatusEnrollment = Guid.NewGuid() };
        var token = TestContext.Current.CancellationToken;
        var first = (await state.Archive.WriteOwnedCommandAsync(command, Guid.NewGuid(), token)).ShouldNotBeNull();
        state.Now = 10;
        var second = (await state.Archive.WriteOwnedCommandAsync(command, Guid.NewGuid(), token)).ShouldNotBeNull();
        first.Version.ShouldNotBe(second.Version);
        state.Keys.Length.ShouldBe(3);
        state.Now = 20;
        state.Keys.Length.ShouldBe(2);
        (await state.Archive.ReadOwnedCommandAsync(first, token)).ShouldBeNull();
        (await state.Archive.ReadStatusOwnershipAsync(command.Tenant, "id", token)).ShouldBe(second);
        (await state.Archive.ReadOwnedCommandAsync(second, token)).ShouldNotBeNull();
        state.Now = 30;
        state.Keys.ShouldBeEmpty();
        (await state.Archive.ReadStatusOwnershipAsync(command.Tenant, "id", token)).ShouldBeNull();
    }
}
