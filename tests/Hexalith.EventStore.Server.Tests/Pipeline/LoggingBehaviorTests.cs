
using System.Diagnostics;
using System.Security.Cryptography;

using Hexalith.EventStore.Pipeline;
using Hexalith.EventStore.Server.Pipeline.Commands;

using Hexalith.EventStore.Server.Pipeline;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Pipeline;

public class LoggingBehaviorTests : IDisposable {
    private readonly List<LogEntry> _logEntries = [];
    private readonly TestLogger<LoggingBehavior<SubmitCommand, SubmitCommandResult>> _logger;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly LoggingBehavior<SubmitCommand, SubmitCommandResult> _behavior;
    private readonly ActivityListener _activityListener;
    private readonly List<Activity> _capturedActivities = [];

    public LoggingBehaviorTests() {
        _logger = new TestLogger<LoggingBehavior<SubmitCommand, SubmitCommandResult>>(_logEntries);
        _httpContextAccessor = Substitute.For<IHttpContextAccessor>();

        var httpContext = new DefaultHttpContext();
        httpContext.Items["CorrelationId"] = "test-correlation-id";
        _ = _httpContextAccessor.HttpContext.Returns(httpContext);

        _behavior = new LoggingBehavior<SubmitCommand, SubmitCommandResult>(_logger, _httpContextAccessor);

        _activityListener = new ActivityListener {
            ShouldListenTo = source => source.Name == "Hexalith.EventStore",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStarted = activity => _capturedActivities.Add(activity),
        };
        ActivitySource.AddActivityListener(_activityListener);
    }

    public void Dispose() {
        _activityListener.Dispose();
        GC.SuppressFinalize(this);
    }

    private static SubmitCommand CreateTestCommand(
        string tenant = "test-tenant",
        string domain = "test-domain",
        string aggregateId = "agg-001",
        string commandType = "CreateOrder",
        string correlationId = "test-correlation-id") =>
        new(
            MessageId: Guid.NewGuid().ToString(),
            Tenant: tenant,
            Domain: domain,
            AggregateId: aggregateId,
            CommandType: commandType,
            Payload: [0x01, 0x02, 0x03],
            CorrelationId: correlationId,
            UserId: "test-user",
            Extensions: new Dictionary<string, string> {
                ["key1"] = "value1",
                ["secret"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)),
            });

    private static RequestHandlerDelegate<SubmitCommandResult> CreateSuccessDelegate() =>
        new((_) => Task.FromResult(new SubmitCommandResult("test-correlation-id")));

    private static RequestHandlerDelegate<SubmitCommandResult> CreateFailingDelegate() =>
        new((_) => throw new InvalidOperationException("Handler failed"));

    [Fact]
    public async Task LoggingBehavior_ValidRequest_LogsEntryAndExit() {
        // Arrange
        SubmitCommand command = CreateTestCommand();

        // Act
        _ = await _behavior.Handle(command, CreateSuccessDelegate(), CancellationToken.None);

        // Assert
        _logEntries.Count.ShouldBeGreaterThanOrEqualTo(2);

        LogEntry entryLog = _logEntries.First(e => e.Message.Contains("Request pipeline entry"));
        entryLog.Level.ShouldBe(LogLevel.Information);
        entryLog.Message.ShouldContain("test-correlation-id");
        entryLog.Message.ShouldContain("CreateOrder");
        entryLog.Message.ShouldContain("test-tenant");
        entryLog.Message.ShouldContain("test-domain");

        LogEntry exitLog = _logEntries.First(e => e.Message.Contains("Request pipeline exit"));
        exitLog.Level.ShouldBe(LogLevel.Information);
        exitLog.Message.ShouldContain("test-correlation-id");
        exitLog.Message.ShouldContain("CreateOrder");
    }

    [Fact]
    public async Task LoggingBehavior_ValidRequest_IncludesDurationMs() {
        // Arrange
        SubmitCommand command = CreateTestCommand();

        // Act
        _ = await _behavior.Handle(command, CreateSuccessDelegate(), CancellationToken.None);

        // Assert
        LogEntry exitLog = _logEntries.First(e => e.Message.Contains("pipeline exit"));
        exitLog.Message.ShouldContain("DurationMs=");
    }

    [Fact]
    public async Task LoggingBehavior_HandlerThrows_LogsErrorAndRethrows() {
        // Arrange
        SubmitCommand command = CreateTestCommand();

        // Act & Assert
        _ = await Should.ThrowAsync<InvalidOperationException>(
            () => _behavior.Handle(command, CreateFailingDelegate(), CancellationToken.None));

        LogEntry errorLog = _logEntries.First(e => e.Level == LogLevel.Error);
        errorLog.Message.ShouldContain("Request pipeline error");
        errorLog.Message.ShouldContain("test-correlation-id");
        errorLog.Message.ShouldContain("test-tenant");
        errorLog.Message.ShouldContain("test-domain");
        errorLog.Message.ShouldContain("agg-001");
        errorLog.Message.ShouldContain("InvalidOperationException");
        errorLog.Message.ShouldContain("Protected data diagnostic details were redacted.");
        errorLog.Message.ShouldNotContain("Handler failed");
    }

    [Fact]
    public async Task LoggingBehavior_DomainCommandRejected_LogsWarningRejectionAndMarksActivityOk() {
        // Arrange
        SubmitCommand command = CreateTestCommand();
        static RequestHandlerDelegate<SubmitCommandResult> CreateRejectedDelegate() =>
            new((_) => throw new DomainCommandRejectedException(
                "test-correlation-id",
                "test-tenant",
                "OrderAlreadyExists",
                "Duplicate order."));

        // Act & Assert
        _ = await Should.ThrowAsync<DomainCommandRejectedException>(
            () => _behavior.Handle(command, CreateRejectedDelegate(), CancellationToken.None));

        LogEntry rejectionLog = _logEntries.First(e => e.Level == LogLevel.Warning);
        rejectionLog.Message.ShouldContain("Request pipeline rejection");
        rejectionLog.Message.ShouldContain("test-correlation-id");
        rejectionLog.Message.ShouldContain("OrderAlreadyExists");
        rejectionLog.Message.ShouldContain("Stage=PipelineRejection");

        Activity? activity = _capturedActivities.FirstOrDefault(
            a => a.OperationName == "EventStore.Submit"
                && Equals(a.GetTagItem("eventstore.correlation_id"), "test-correlation-id"));
        _ = activity.ShouldNotBeNull();
        activity.Status.ShouldBe(ActivityStatusCode.Ok);
    }

    [Fact]
    public async Task LoggingBehavior_NeverLogsPayload() {
        // Arrange
        SubmitCommand command = CreateTestCommand();

        // Act
        _ = await _behavior.Handle(command, CreateSuccessDelegate(), CancellationToken.None);

        // Assert - Payload bytes should never appear in any log entry
        foreach (LogEntry entry in _logEntries) {
            entry.Message.ShouldNotContain("Payload");
            entry.Message.ShouldNotContain("System.Byte[]");
        }
    }

    [Fact]
    public async Task LoggingBehavior_NeverLogsExtensions() {
        // Arrange
        SubmitCommand command = CreateTestCommand();

        // Act
        _ = await _behavior.Handle(command, CreateSuccessDelegate(), CancellationToken.None);

        // Assert - Extensions values should never appear in any log entry
        foreach (LogEntry entry in _logEntries) {
            entry.Message.ShouldNotContain("Extensions");
            entry.Message.ShouldNotContain("sensitive-data");
            entry.Message.ShouldNotContain("value1");
        }
    }

    [Fact]
    public async Task LoggingBehavior_CreatesOpenTelemetryActivity() {
        // Arrange
        SubmitCommand command = CreateTestCommand();

        // Act
        _ = await _behavior.Handle(command, CreateSuccessDelegate(), CancellationToken.None);

        // Assert - filter by operation name AND correlation ID to avoid parallel test interference
        Activity? activity = _capturedActivities.FirstOrDefault(
            a => a.OperationName == "EventStore.Submit"
                && Equals(a.GetTagItem("eventstore.correlation_id"), "test-correlation-id"));
        _ = activity.ShouldNotBeNull();
        activity.GetTagItem("eventstore.tenant_id").ShouldBe("test-tenant");
        activity.GetTagItem("eventstore.domain").ShouldBe("test-domain");
        activity.GetTagItem("eventstore.command_type").ShouldBe("CreateOrder");
    }

    [Fact]
    public async Task LoggingBehavior_ExceptionSetsActivityStatusError() {
        // Arrange
        SubmitCommand command = CreateTestCommand();

        // Act
        _ = await Should.ThrowAsync<InvalidOperationException>(
            () => _behavior.Handle(command, CreateFailingDelegate(), CancellationToken.None));

        // Assert - filter by operation name AND correlation ID to avoid parallel test interference
        Activity? activity = _capturedActivities.FirstOrDefault(
            a => a.OperationName == "EventStore.Submit"
                && Equals(a.GetTagItem("eventstore.correlation_id"), "test-correlation-id"));
        _ = activity.ShouldNotBeNull();
        activity.Status.ShouldBe(ActivityStatusCode.Error);
    }

    [Fact]
    public async Task LoggingBehavior_NoHttpContext_GeneratesFallbackCorrelationId() {
        // Arrange
        _ = _httpContextAccessor.HttpContext.Returns((HttpContext?)null);
        SubmitCommand command = CreateTestCommand();

        // Act
        _ = await _behavior.Handle(command, CreateSuccessDelegate(), CancellationToken.None);

        // Assert - should still log entry/exit without crashing
        _logEntries.Count.ShouldBeGreaterThanOrEqualTo(2);
        LogEntry entryLog = _logEntries.First(e => e.Message.Contains("pipeline entry"));
        entryLog.Message.ShouldContain("CorrelationId=");
    }

    /// <summary>
    /// Simple test logger that captures log entries for assertion.
    /// </summary>
    private sealed class TestLogger<T>(List<LogEntry> entries) : ILogger<T> {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) => entries.Add(new LogEntry(logLevel, formatter(state, exception)));
    }
}

internal record LogEntry(LogLevel Level, string Message);
