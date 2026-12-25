using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Contracts.Streams;

using Microsoft.Extensions.Options;

using Shouldly;

namespace Hexalith.EventStore.Client.Tests.Gateway;

public class EventStoreGatewayClientTests {
    /// <summary>Refuses reserved managed targets before any gateway transport or workload assertion.</summary>
    [Theory]
    [InlineData("human", "system", "CreateTenant")]
    [InlineData("workload", "SYSTEM", "CreateTenant")]
    [InlineData("bound", "SyStEm", "CreateTenant")]
    [InlineData("human", "system", "create-synthetic-tenant")]
    [InlineData("workload", "SYSTEM", "CreateSyntheticTenant")]
    [InlineData("bound", "SyStEm", "create-synthetic-tenant")]
    public async Task ProvisioningFailsLocally(string transport, string id, string commandType)
    {
        using HttpClient http = CreateClient(_ => throw new InvalidOperationException("Unexpected transport."));
        var client = new EventStoreGatewayClient(http, Options.Create(new EventStoreGatewayClientOptions()));
        var request = new SubmitCommandRequest("example", "platform:tenants", "tenants", id,
            commandType, JsonSerializer.SerializeToElement(new { TenantId = id }));
        var failure = await Should.ThrowAsync<EventStoreGatewayException>(() => transport switch
        {
            "workload" => client.SubmitWorkloadCommandAsync(request),
            "bound" => client.SubmitBoundWorkloadCommandAsync(new(request, "admin"), "proof"),
            _ => client.SubmitCommandAsync(request),
        });
        failure.StatusCode.ShouldBe(400);
        failure.Code.ShouldBe("tenant-id-reserved");
        failure.Errors["tenantId"].ShouldBe("This tenant ID cannot be used.");
    }

    [Fact]
    public async Task GetCommandStatusAsync_LegacyImplementationWithoutStatusSupportFailsClosed() {
        IEventStoreGatewayClient client = new LegacyGatewayClient();

        CommandStatusQueryResponse? response = await client.GetCommandStatusAsync("message-1");

        response.ShouldBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task GetCommandStatusAsync_RejectsMissingIdentifierOnLegacyAndHttpClients(string? messageId) {
        using HttpClient httpClient = CreateClient(_ => throw new InvalidOperationException("Unexpected status request."));
        IEventStoreGatewayClient[] clients = [
            new LegacyGatewayClient(),
            new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions())),
        ];

        foreach (IEventStoreGatewayClient client in clients) {
            Task<CommandStatusQueryResponse?> read = client.GetCommandStatusAsync(messageId!);
            ArgumentException error = await Assert.ThrowsAnyAsync<ArgumentException>(() => read);

            error.GetType().ShouldBe(messageId is null ? typeof(ArgumentNullException) : typeof(ArgumentException));
            error.ParamName.ShouldBe("messageId");
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("/")]
    [InlineData("///")]
    public async Task GetCommandStatusAsync_RejectsMissingPathBeforeSending(string? path) {
        using HttpClient httpClient = CreateClient(_ => throw new InvalidOperationException("Unexpected status request."));
        var options = new EventStoreGatewayClientOptions { CommandStatusPath = path! };
        var client = new EventStoreGatewayClient(httpClient, Options.Create(options));

        ArgumentException error = await Assert.ThrowsAnyAsync<ArgumentException>(() => client.GetCommandStatusAsync("message-1"));

        error.ParamName.ShouldBe(nameof(EventStoreGatewayClientOptions.CommandStatusPath));
    }

    [Fact]
    public async Task GetCommandStatusAsync_UsesConfiguredPathAndDeserializesRejectedStatus() {
        HttpRequestMessage? observedRequest = null;
        using HttpClient httpClient = CreateClient(request => {
            observedRequest = request;
            return Task.FromResult(Json(
                HttpStatusCode.OK,
                "{\"correlationId\":\"corr-1\",\"tenantId\":\"tenant-a\",\"status\":\"Rejected\",\"statusCode\":5,\"rejectionEventType\":\"OrderRejected\",\"messageId\":\"message/1\"}"));
        });
        var options = new EventStoreGatewayClientOptions { CommandStatusPath = "custom/status/" };
        var client = new EventStoreGatewayClient(httpClient, Options.Create(options));

        CommandStatusQueryResponse response = (await client.GetCommandStatusAsync("message/1")).ShouldNotBeNull();

        observedRequest.ShouldNotBeNull().RequestUri!.AbsolutePath.ShouldBe("/custom/status/message%2F1");
        response.TenantId.ShouldBe("tenant-a");
        response.MessageId.ShouldBe("message/1");
        response.RejectionEventType.ShouldBe("OrderRejected");
        response.IsRejected.ShouldBeTrue();
    }

    [Fact]
    public async Task GetCommandStatusAsync_ReturnsNullForMissingStatus() {
        using HttpClient httpClient = CreateClient(request => {
            request.Method.ShouldBe(HttpMethod.Get);
            request.RequestUri!.AbsolutePath.ShouldBe("/gateway/api/v1/commands/status/message%2F1");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        });
        httpClient.BaseAddress = new Uri("https://eventstore.local/gateway/");
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        CommandStatusQueryResponse? response = await client.GetCommandStatusAsync("message/1");

        response.ShouldBeNull();
    }

    [Fact]
    public async Task GetCommandStatusAsync_PreservesCompletedZeroEventCount() {
        using HttpClient httpClient = CreateClient(_ => Task.FromResult(Json(
            HttpStatusCode.OK,
            "{\"correlationId\":\"corr-1\",\"tenantId\":\"tenant-a\",\"status\":\"Completed\",\"statusCode\":4,\"messageId\":\"message-1\",\"eventCount\":0}")));
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        CommandStatusQueryResponse response = (await client.GetCommandStatusAsync("message-1")).ShouldNotBeNull();

        response.TenantId.ShouldBe("tenant-a");
        response.EventCount.ShouldBe(0);
    }

    [Fact]
    public async Task GetCommandStatusAsync_PreservesCommittedCommandAndAggregateProof() {
        using HttpClient httpClient = CreateClient(_ => Task.FromResult(Json(
            HttpStatusCode.OK,
            """{"correlationId":"corr-1","tenantId":"system","status":"Completed","statusCode":4,"messageId":"message-1","eventCount":1,"committedEventSequence":8,"domain":"tenants","aggregateId":"tenant.alpha"}""")));
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        CommandStatusQueryResponse response = (await client.GetCommandStatusAsync("message-1")).ShouldNotBeNull();

        response.MessageId.ShouldBe("message-1");
        response.CorrelationId.ShouldBe("corr-1");
        response.TenantId.ShouldBe("system");
        response.Domain.ShouldBe("tenants");
        response.AggregateId.ShouldBe("tenant.alpha");
        response.CommittedEventSequence.ShouldBe(8);
        response.EventCount.ShouldBe(1);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    public async Task GetCommandStatusAsync_RejectsIncompleteSuccessfulBodies(string json) {
        using HttpClient httpClient = CreateClient(_ =>
            Task.FromResult(Json(HttpStatusCode.OK, json)));
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreGatewayException exception = await Should.ThrowAsync<EventStoreGatewayException>(
            () => client.GetCommandStatusAsync("message-1"));

        exception.StatusCode.ShouldBe((int)HttpStatusCode.OK);
        exception.Detail.ShouldBe("Command status response body was incomplete or inconsistent.");
    }

    [Fact]
    public async Task GetCommandStatusAsync_AcceptsLegacyResponseWithoutMessageId() {
        using HttpClient httpClient = CreateClient(_ => Task.FromResult(Json(
            HttpStatusCode.OK,
            "{\"correlationId\":\"message-1\",\"status\":\"Completed\",\"statusCode\":4}")));
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        CommandStatusQueryResponse response = (await client.GetCommandStatusAsync("message-1")).ShouldNotBeNull();

        response.MessageId.ShouldBeNull();
        response.CommittedEventSequence.ShouldBeNull();
        response.Domain.ShouldBeNull();
        response.AggregateId.ShouldBeNull();
        response.FailureReason.ShouldBeNull();
        response.Retryable.ShouldBeNull();
    }

    [Fact]
    public async Task GetCommandStatusAsync_RejectsLegacyResponseWithoutRequestedIdentity() {
        using HttpClient httpClient = CreateClient(_ => Task.FromResult(Json(
            HttpStatusCode.OK,
            "{\"correlationId\":\"another-identifier\",\"status\":\"Completed\",\"statusCode\":4}")));
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        _ = await Should.ThrowAsync<EventStoreGatewayException>(
            () => client.GetCommandStatusAsync("message-1"));
    }

    [Fact]
    public async Task GetCommandStatusAsync_AcceptsCorrelationLookupResolvedToAnotherMessageId() {
        using HttpClient httpClient = CreateClient(_ => Task.FromResult(Json(
            HttpStatusCode.OK,
            "{\"correlationId\":\"correlation-1\",\"status\":\"Completed\",\"statusCode\":4,\"messageId\":\"message-1\"}")));
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        CommandStatusQueryResponse response = (await client.GetCommandStatusAsync("correlation-1")).ShouldNotBeNull();

        response.MessageId.ShouldBe("message-1");
        response.CorrelationId.ShouldBe("correlation-1");
    }

    [Fact]
    public async Task GetCommandStatusAsync_PreservesInfrastructureFailureAndRetryabilityEvidence() {
        using HttpClient httpClient = CreateClient(_ => Task.FromResult(Json(
            HttpStatusCode.OK,
            "{\"correlationId\":\"corr-1\",\"status\":\"Rejected\",\"statusCode\":5,\"failureReason\":\"BackpressureExceeded\",\"messageId\":\"message-1\",\"retryable\":true}")));
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        CommandStatusQueryResponse response = (await client.GetCommandStatusAsync("message-1")).ShouldNotBeNull();

        response.FailureReason.ShouldBe("BackpressureExceeded");
        response.Retryable.ShouldBe(true);
        response.IsRejected.ShouldBeFalse();
    }

    [Theory]
    [InlineData(CommandStatus.Received)]
    [InlineData(CommandStatus.Processing)]
    [InlineData(CommandStatus.EventsStored)]
    [InlineData(CommandStatus.EventsPublished)]
    [InlineData(CommandStatus.Completed)]
    [InlineData(CommandStatus.TimedOut)]
    public async Task GetCommandStatusAsync_RejectsUnexpectedRejectionEventType(CommandStatus status) {
        string json = JsonSerializer.Serialize(new {
            correlationId = "corr-1",
            messageId = "message-1",
            status = status.ToString(),
            statusCode = (int)status,
            rejectionEventType = "OrderRejected",
        });
        using HttpClient httpClient = CreateClient(_ => Task.FromResult(Json(HttpStatusCode.OK, json)));
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        await Should.ThrowAsync<EventStoreGatewayException>(() => client.GetCommandStatusAsync("message-1"));
    }

    [Fact]
    public async Task GetCommandStatusAsync_PreservesFailedPublicationOfARejectionEvent() {
        using HttpClient httpClient = CreateClient(_ => Task.FromResult(Json(HttpStatusCode.OK,
            """{"correlationId":"corr-1","messageId":"message-1","status":"PublishFailed","statusCode":6,"rejectionEventType":"OrderRejected","failureReason":"PublishFailed","retryable":true}""")));
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        CommandStatusQueryResponse response = (await client.GetCommandStatusAsync("message-1")).ShouldNotBeNull();

        response.RejectionEventType.ShouldBe("OrderRejected");
        response.Retryable.ShouldBe(true);
        response.IsRejected.ShouldBeFalse();
    }

    [Fact]
    public async Task GetCommandStatusAsync_RejectsAResponseForAnotherMessage() {
        using HttpClient httpClient = CreateClient(_ => Task.FromResult(Json(
            HttpStatusCode.OK,
            "{\"correlationId\":\"corr-1\",\"status\":\"Completed\",\"statusCode\":4,\"messageId\":\"other-message\"}")));
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        _ = await Should.ThrowAsync<EventStoreGatewayException>(
            () => client.GetCommandStatusAsync("message-1"));
    }

    [Theory]
    [InlineData("Completed", (int)CommandStatus.Rejected)]
    [InlineData("Rejected", (int)CommandStatus.Completed)]
    [InlineData("completed", (int)CommandStatus.Completed)]
    [InlineData("Unknown", 999)]
    public async Task GetCommandStatusAsync_RejectsContradictoryOrNonCanonicalStatusRepresentations(
        string status,
        int statusCode) {
        string json = JsonSerializer.Serialize(new {
            correlationId = "corr-1",
            status,
            statusCode,
            messageId = "message-1",
        });
        using HttpClient httpClient = CreateClient(_ =>
            Task.FromResult(Json(HttpStatusCode.OK, json)));
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        _ = await Should.ThrowAsync<EventStoreGatewayException>(
            () => client.GetCommandStatusAsync("message-1"));
    }

    [Fact]
    public async Task SubmitCommandAsync_PostsContractRequestAndReturnsCorrelationId() {
        HttpRequestMessage? observedRequest = null;
        string? observedBody = null;
        using HttpClient httpClient = CreateClient(async request => {
            observedRequest = request;
            observedBody = await request.Content!.ReadAsStringAsync().ConfigureAwait(false);
            return Json(HttpStatusCode.Accepted, "{\"correlationId\":\"corr-1\"}");
        });

        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));
        SubmitCommandRequest request = CreateCommandRequest();

        SubmitCommandResponse response = await client.SubmitCommandAsync(request);

        response.CorrelationId.ShouldBe("corr-1");
        _ = observedRequest.ShouldNotBeNull();
        observedRequest.Method.ShouldBe(HttpMethod.Post);
        observedRequest.RequestUri!.AbsolutePath.ShouldBe("/api/v1/commands");
        _ = observedBody.ShouldNotBeNull();
        observedBody.ShouldContain("\"messageId\":\"message-1\"");
        observedBody.ShouldContain("\"aggregateId\":\"party-1\"");
    }

    [Fact]
    public async Task SubmitQueryAsync_WithNotModified_ReturnsCacheResultAndETag() {
        HttpRequestMessage? observedRequest = null;
        using HttpClient httpClient = CreateClient(request => {
            observedRequest = request;
            var response = new HttpResponseMessage(HttpStatusCode.NotModified);
            response.Headers.ETag = new EntityTagHeaderValue("\"etag-1\"");
            response.Headers.Add("X-Hexalith-Query-Provenance", "ProjectionBacked");
            response.Headers.Add(ProjectionLifecyclePolicy.HeaderName, "Current");
            response.Headers.Add("X-Hexalith-Projection-Version", "model-v42");
            response.Headers.Add("X-Hexalith-Served-At", "2026-10-25T08:30:00.0000000+02:00");
            response.Headers.Add("X-Hexalith-Is-Stale", "true");
            response.Headers.Add("X-Hexalith-Is-Degraded", "false");
            response.Headers.Add("X-Hexalith-Warning-Codes", "degraded_search,source.warning-2");
            return Task.FromResult(response);
        });

        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreQueryResult result = await client.SubmitQueryAsync(CreateQueryRequest(), "\"etag-1\"");

        result.IsNotModified.ShouldBeTrue();
        result.Payload.ShouldBeNull();
        result.ETag.ShouldBe("etag-1");
        _ = result.Metadata.ShouldNotBeNull();
        result.Metadata.ETag.ShouldBe("etag-1");
        result.Metadata.IsNotModified.ShouldBe(true);
        result.Metadata.Lifecycle.ShouldBe(ProjectionLifecycleState.Current);
        result.Metadata.ProjectionVersion.ShouldBe("model-v42");
        result.Metadata.ServedAt.ShouldBe(new DateTimeOffset(2026, 10, 25, 8, 30, 0, TimeSpan.FromHours(2)));
        result.Metadata.IsStale.ShouldBe(false);
        result.Metadata.IsDegraded.ShouldBe(false);
        result.Metadata.WarningCodes.ShouldBe([QueryWarningCodes.DegradedSearch, "source.warning-2"]);
        _ = observedRequest.ShouldNotBeNull();
        observedRequest.Headers.TryGetValues("If-None-Match", out IEnumerable<string>? values).ShouldBeTrue();
        _ = values.ShouldNotBeNull();
        values.Single().ShouldBe("\"etag-1\"");
    }

    [Fact]
    public async Task SubmitQueryAsync_WithPayload_ReturnsTypedPayloadAndETag() {
        using HttpClient httpClient = CreateClient(_ => {
            HttpResponseMessage response = Json(
                HttpStatusCode.OK,
                "{\"correlationId\":\"corr-2\",\"payload\":{\"count\":3},\"metadata\":{\"provenance\":\"ProjectionBacked\",\"isStale\":false,\"paging\":{\"pageSize\":25,\"offset\":50,\"hasMore\":true}}}");
            response.Headers.ETag = new EntityTagHeaderValue("\"etag-2\"");
            response.Headers.Add("X-Hexalith-Query-Provenance", "ProjectionBacked");
            return Task.FromResult(response);
        });

        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreQueryResult<CounterDto> result = await client.SubmitQueryAsync<CounterDto>(CreateQueryRequest());

        result.IsNotModified.ShouldBeFalse();
        result.CorrelationId.ShouldBe("corr-2");
        result.ETag.ShouldBe("etag-2");
        _ = result.Payload.ShouldNotBeNull();
        result.Payload.Count.ShouldBe(3);
        _ = result.Metadata.ShouldNotBeNull();
        result.Metadata.ETag.ShouldBe("etag-2");
        result.Metadata.IsNotModified.ShouldBe(false);
        _ = result.Metadata.Paging.ShouldNotBeNull();
        result.Metadata.Paging.PageSize.ShouldBe(25);
        result.Metadata.Paging.Offset.ShouldBe(50);
        result.Metadata.Paging.HasMore.ShouldBe(true);
    }

    [Fact]
    public async Task SubmitQueryAsync_TypedAndUntypedResultsExposeEquivalentMetadata() {
        const string QueryJson = """
            {
              "correlationId": "corr-2",
              "payload": { "count": 3 },
              "metadata": {
                "provenance": "ProjectionBacked",
                "lifecycle": "Degraded",
                "etag": "body-etag",
                "isStale": true,
                "isDegraded": true,
                "projectionVersion": "party-v3",
                "servedAt": "2026-07-06T08:45:00Z",
                "paging": {
                  "pageSize": 25,
                  "offset": 50,
                  "nextCursor": "next-page",
                  "totalCount": 100,
                  "hasMore": true
                },
                "warningCodes": [ "degraded_search" ]
              }
            }
            """;
        using HttpClient untypedHttpClient = CreateClient(_ => {
            HttpResponseMessage response = Json(HttpStatusCode.OK, QueryJson);
            response.Headers.ETag = new EntityTagHeaderValue("\"gateway-etag\"");
            response.Headers.Add("X-Hexalith-Query-Provenance", "ProjectionBacked");
            response.Headers.Add(ProjectionLifecyclePolicy.HeaderName, "Degraded");
            return Task.FromResult(response);
        });
        using HttpClient typedHttpClient = CreateClient(_ => {
            HttpResponseMessage response = Json(HttpStatusCode.OK, QueryJson);
            response.Headers.ETag = new EntityTagHeaderValue("\"gateway-etag\"");
            response.Headers.Add("X-Hexalith-Query-Provenance", "ProjectionBacked");
            response.Headers.Add(ProjectionLifecyclePolicy.HeaderName, "Degraded");
            return Task.FromResult(response);
        });

        var untypedClient = new EventStoreGatewayClient(untypedHttpClient, Options.Create(new EventStoreGatewayClientOptions()));
        var typedClient = new EventStoreGatewayClient(typedHttpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreQueryResult untyped = await untypedClient.SubmitQueryAsync(CreateQueryRequest());
        EventStoreQueryResult<CounterDto> typed = await typedClient.SubmitQueryAsync<CounterDto>(CreateQueryRequest());

        _ = untyped.Metadata.ShouldNotBeNull();
        _ = typed.Metadata.ShouldNotBeNull();
        typed.Metadata.ETag.ShouldBe(untyped.Metadata.ETag);
        typed.Metadata.IsNotModified.ShouldBe(untyped.Metadata.IsNotModified);
        typed.Metadata.IsStale.ShouldBe(untyped.Metadata.IsStale);
        typed.Metadata.IsDegraded.ShouldBe(untyped.Metadata.IsDegraded);
        typed.Metadata.ProjectionVersion.ShouldBe(untyped.Metadata.ProjectionVersion);
        typed.Metadata.Provenance.ShouldBe(untyped.Metadata.Provenance);
        typed.Metadata.Lifecycle.ShouldBe(untyped.Metadata.Lifecycle);
        typed.Metadata.ServedAt.ShouldBe(untyped.Metadata.ServedAt);
        typed.Metadata.Paging.ShouldBe(untyped.Metadata.Paging);
        _ = typed.Metadata.WarningCodes.ShouldNotBeNull();
        _ = untyped.Metadata.WarningCodes.ShouldNotBeNull();
        typed.Metadata.WarningCodes.ToArray().ShouldBe(untyped.Metadata.WarningCodes.ToArray());
        untyped.Metadata.ETag.ShouldBe("gateway-etag");
        untyped.Metadata.IsNotModified.ShouldBe(false);
        untyped.Metadata.IsStale.ShouldBeNull();
        untyped.Metadata.IsDegraded.ShouldBe(true);
        untyped.Metadata.ProjectionVersion.ShouldBe("party-v3");
        untyped.Metadata.Provenance.ShouldBe(QueryResponseProvenance.ProjectionBacked);
        untyped.Metadata.Lifecycle.ShouldBe(ProjectionLifecycleState.Degraded);
        _ = untyped.Metadata.Paging.ShouldNotBeNull();
        untyped.Metadata.Paging.NextCursor.ShouldBe("next-page");
        untyped.Metadata.Paging.TotalCount.ShouldBe(100);
        untyped.Metadata.Paging.HasMore.ShouldBe(true);
        _ = untyped.Metadata.WarningCodes.ShouldNotBeNull();
        untyped.Metadata.WarningCodes.ShouldContain(QueryWarningCodes.DegradedSearch);
    }

    [Fact]
    public async Task SubmitQueryAsyncTyped_WithNotModified_ReturnsMetadataWithNormalizedETag() {
        using HttpClient httpClient = CreateClient(_ => {
            var response = new HttpResponseMessage(HttpStatusCode.NotModified);
            response.Headers.ETag = new EntityTagHeaderValue("\"etag-typed\"");
            response.Headers.Add("X-Hexalith-Query-Provenance", "ProjectionBacked");
            response.Headers.Add(ProjectionLifecyclePolicy.HeaderName, "Current");
            response.Headers.Add("X-Hexalith-Projection-Version", "independent,version");
            response.Headers.Add("X-Hexalith-Served-At", "2026-10-25T06:30:00.0000000+00:00");
            response.Headers.Add("X-Hexalith-Warning-Codes", "degraded_search,source.warning-2");
            return Task.FromResult(response);
        });

        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreQueryResult<CounterDto> result = await client.SubmitQueryAsync<CounterDto>(CreateQueryRequest(), "etag-typed");

        result.IsNotModified.ShouldBeTrue();
        result.ETag.ShouldBe("etag-typed");
        result.Payload.ShouldBeNull();
        _ = result.Metadata.ShouldNotBeNull();
        result.Metadata.ETag.ShouldBe("etag-typed");
        result.Metadata.IsNotModified.ShouldBe(true);
        result.Metadata.Provenance.ShouldBe(QueryResponseProvenance.ProjectionBacked);
        result.Metadata.Lifecycle.ShouldBe(ProjectionLifecycleState.Current);
        result.Metadata.ProjectionVersion.ShouldBe("independent,version");
        result.Metadata.ServedAt.ShouldBe(new DateTimeOffset(2026, 10, 25, 6, 30, 0, TimeSpan.Zero));
        result.Metadata.WarningCodes.ShouldBe([QueryWarningCodes.DegradedSearch, "source.warning-2"]);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("empty")]
    [InlineData("oversized")]
    [InlineData("control")]
    [InlineData("duplicate")]
    [InlineData("conflicting")]
    public async Task SubmitQueryAsync_NotModifiedWithInvalidMetadataHeaders_OmitsInvalidEvidence(string kind) {
        using HttpClient httpClient = CreateClient(_ => {
            var response = new HttpResponseMessage(HttpStatusCode.NotModified);
            response.Headers.ETag = new EntityTagHeaderValue("\"opaque-validator\"");
            response.Headers.Add("X-Hexalith-Query-Provenance", "ProjectionBacked");
            if (kind != "missing") {
                foreach ((string name, string valid, string other) in new[] {
                    ("X-Hexalith-Projection-Version", "version-42", "version-43"),
                    ("X-Hexalith-Served-At", "2026-10-25T06:30:00.0000000+00:00", "2026-10-25T06:31:00.0000000+00:00"),
                    ("X-Hexalith-Is-Stale", "false", "true"),
                    ("X-Hexalith-Is-Degraded", "false", "true"),
                    ("X-Hexalith-Warning-Codes", "warning_one", "warning_two"),
                }) {
                    string[] values = kind switch {
                        "empty" => [" "],
                        "oversized" => [new string('x', 4097)],
                        "control" => ["invalid\r\nvalue"],
                        "conflicting" => [valid, other],
                        _ => [valid, valid],
                    };
                    response.Headers.TryAddWithoutValidation(name, values).ShouldBeTrue();
                }
            }

            return Task.FromResult(response);
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreQueryResult result = await client.SubmitQueryAsync(CreateQueryRequest(), "opaque-validator");

        result.IsNotModified.ShouldBeTrue();
        result.ETag.ShouldBe("opaque-validator");
        QueryResponseMetadata metadata = result.Metadata.ShouldNotBeNull();
        metadata.ProjectionVersion.ShouldBeNull();
        metadata.ServedAt.ShouldBeNull();
        metadata.IsStale.ShouldBeNull();
        metadata.IsDegraded.ShouldBeNull();
        metadata.Lifecycle.ShouldBe(ProjectionLifecycleState.Unknown);
        metadata.WarningCodes.ShouldBeNull();
    }

    [Theory]
    [InlineData("invalid token")]
    [InlineData("warning,,other")]
    [InlineData("warning,other,")]
    [InlineData("one,two,three,four,five,six,seven,eight,nine,ten,eleven,twelve,thirteen,fourteen,fifteen,sixteen,seventeen")]
    public async Task SubmitQueryAsync_NotModifiedWithMalformedWarnings_OmitsOnlyWarnings(string warnings) {
        using HttpClient httpClient = CreateClient(_ => {
            var response = new HttpResponseMessage(HttpStatusCode.NotModified);
            response.Headers.ETag = new EntityTagHeaderValue("\"opaque-validator\"");
            response.Headers.Add("X-Hexalith-Query-Provenance", "ProjectionBacked");
            response.Headers.Add(ProjectionLifecyclePolicy.HeaderName, "Current");
            response.Headers.Add("X-Hexalith-Projection-Version", "independent,version");
            response.Headers.Add("X-Hexalith-Warning-Codes", warnings);
            return Task.FromResult(response);
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        QueryResponseMetadata metadata = (await client.SubmitQueryAsync(CreateQueryRequest(), "opaque-validator"))
            .Metadata.ShouldNotBeNull();

        metadata.WarningCodes.ShouldBeNull();
        metadata.ProjectionVersion.ShouldBe("independent,version");
        metadata.Lifecycle.ShouldBe(ProjectionLifecycleState.Current);
    }

    [Theory]
    [InlineData("TRUE", "False", "2026-10-25T06:30:00Z")]
    [InlineData("1", "0", "not-a-timestamp")]
    public async Task SubmitQueryAsync_NotModifiedWithMalformedTypedHeaders_PreservesIndependentVersion(
        string stale, string degraded, string servedAt) {
        using HttpClient httpClient = CreateClient(_ => {
            var response = new HttpResponseMessage(HttpStatusCode.NotModified);
            response.Headers.ETag = new EntityTagHeaderValue("\"opaque-validator\"");
            response.Headers.Add("X-Hexalith-Query-Provenance", "ProjectionBacked");
            response.Headers.Add("X-Hexalith-Projection-Version", new string('v', 4096));
            response.Headers.Add("X-Hexalith-Served-At", servedAt);
            response.Headers.Add("X-Hexalith-Is-Stale", stale);
            response.Headers.Add("X-Hexalith-Is-Degraded", degraded);
            return Task.FromResult(response);
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreQueryResult<CounterDto> result = await client.SubmitQueryAsync<CounterDto>(CreateQueryRequest(), "opaque-validator");

        QueryResponseMetadata metadata = result.Metadata.ShouldNotBeNull();
        metadata.ProjectionVersion.ShouldBe(new string('v', 4096));
        metadata.ServedAt.ShouldBeNull();
        metadata.IsStale.ShouldBeNull();
        metadata.IsDegraded.ShouldBeNull();
        metadata.Lifecycle.ShouldBe(ProjectionLifecycleState.Unknown);
    }

    [Fact]
    public async Task SubmitQueryAsync_NotModifiedWithoutLifecycle_PreservesLegacyFlagsWithoutCreatingLifecycle() {
        using HttpClient httpClient = CreateClient(_ => {
            var response = new HttpResponseMessage(HttpStatusCode.NotModified);
            response.Headers.ETag = new EntityTagHeaderValue("\"opaque-validator\"");
            response.Headers.Add("X-Hexalith-Query-Provenance", "ProjectionBacked");
            response.Headers.Add("X-Hexalith-Is-Stale", "false");
            response.Headers.Add("X-Hexalith-Is-Degraded", "true");
            return Task.FromResult(response);
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        QueryResponseMetadata metadata = (await client.SubmitQueryAsync(CreateQueryRequest(), "opaque-validator"))
            .Metadata.ShouldNotBeNull();

        metadata.IsStale.ShouldBe(false);
        metadata.IsDegraded.ShouldBe(true);
        metadata.Lifecycle.ShouldBe(ProjectionLifecycleState.Unknown);
        ProjectionLifecyclePolicy.IsProjectionConfirmed(metadata.Provenance, metadata.Lifecycle).ShouldBeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Unexpected")]
    [InlineData("current")]
    public async Task SubmitQueryAsync_WithUnsafeNotModifiedLifecycle_DefaultsUnknown(string? lifecycle) {
        using HttpClient httpClient = CreateClient(_ => {
            var response = new HttpResponseMessage(HttpStatusCode.NotModified);
            response.Headers.ETag = new EntityTagHeaderValue("\"etag-lifecycle\"");
            response.Headers.Add("X-Hexalith-Query-Provenance", "ProjectionBacked");
            if (lifecycle is not null) {
                response.Headers.Add(ProjectionLifecyclePolicy.HeaderName, lifecycle);
            }

            return Task.FromResult(response);
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreQueryResult result = await client.SubmitQueryAsync(CreateQueryRequest(), "etag-lifecycle");

        result.IsNotModified.ShouldBeTrue();
        _ = result.Metadata.ShouldNotBeNull();
        result.Metadata.Lifecycle.ShouldBe(ProjectionLifecycleState.Unknown);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SubmitQueryAsync_WithDuplicateNotModifiedLifecycle_DefaultsUnknown(bool conflicting) {
        using HttpClient httpClient = CreateClient(_ => {
            var response = new HttpResponseMessage(HttpStatusCode.NotModified);
            response.Headers.ETag = new EntityTagHeaderValue("\"etag-lifecycle\"");
            response.Headers.Add("X-Hexalith-Query-Provenance", "ProjectionBacked");
            response.Headers.Add(
                ProjectionLifecyclePolicy.HeaderName,
                conflicting ? ["Current", "Stale"] : ["Current", "Current"]);
            return Task.FromResult(response);
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreQueryResult result = await client.SubmitQueryAsync(CreateQueryRequest(), "etag-lifecycle");

        _ = result.Metadata.ShouldNotBeNull();
        result.Metadata.Lifecycle.ShouldBe(ProjectionLifecycleState.Unknown);
        result.Metadata.IsStale.ShouldBeNull();
        result.Metadata.IsDegraded.ShouldBeNull();
    }

    [Theory]
    [InlineData("Current", ProjectionLifecycleState.Current, false, null)]
    [InlineData("Stale", ProjectionLifecycleState.Stale, true, null)]
    [InlineData("Rebuilding", ProjectionLifecycleState.Rebuilding, null, null)]
    [InlineData("Degraded", ProjectionLifecycleState.Degraded, null, true)]
    [InlineData("Unavailable", ProjectionLifecycleState.Unavailable, null, null)]
    [InlineData("LocalOnly", ProjectionLifecycleState.LocalOnly, null, null)]
    public async Task SubmitQueryAsync_WithCanonicalNotModifiedLifecycle_ProjectsCompatibilityFields(
        string lifecycle,
        ProjectionLifecycleState expected,
        bool? expectedIsStale,
        bool? expectedIsDegraded) {
        using HttpClient httpClient = CreateClient(_ => {
            var response = new HttpResponseMessage(HttpStatusCode.NotModified);
            response.Headers.ETag = new EntityTagHeaderValue("\"etag-lifecycle\"");
            response.Headers.Add("X-Hexalith-Query-Provenance", "ProjectionBacked");
            response.Headers.Add(ProjectionLifecyclePolicy.HeaderName, lifecycle);
            return Task.FromResult(response);
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreQueryResult result = await client.SubmitQueryAsync(CreateQueryRequest(), "etag-lifecycle");

        _ = result.Metadata.ShouldNotBeNull();
        result.Metadata.Lifecycle.ShouldBe(expected);
        result.Metadata.IsStale.ShouldBe(expectedIsStale);
        result.Metadata.IsDegraded.ShouldBe(expectedIsDegraded);
    }

    [Theory]
    [InlineData("Current")]
    [InlineData("Stale")]
    [InlineData("Rebuilding")]
    [InlineData("Degraded")]
    [InlineData("Unavailable")]
    [InlineData("LocalOnly")]
    public async Task SubmitQueryAsync_WithAuthoritativeLifecycle_PreservesExactValue(string lifecycle) {
        using HttpClient httpClient = CreateClient(_ => {
            HttpResponseMessage response = Json(
                HttpStatusCode.OK,
                $$$"""{"correlationId":"corr-lifecycle","payload":{"count":3},"metadata":{"provenance":"ProjectionBacked","lifecycle":"{{{lifecycle}}}"}}""");
            response.Headers.Add("X-Hexalith-Query-Provenance", "ProjectionBacked");
            response.Headers.Add(ProjectionLifecyclePolicy.HeaderName, lifecycle);
            return Task.FromResult(response);
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreQueryResult result = await client.SubmitQueryAsync(CreateQueryRequest());

        _ = result.Metadata.ShouldNotBeNull();
        result.Metadata.Lifecycle.ShouldBe(Enum.Parse<ProjectionLifecycleState>(lifecycle));
    }

    [Fact]
    public async Task SubmitQueryAsync_WithMismatchedLifecycle_DefaultsUnknown() {
        using HttpClient httpClient = CreateClient(_ => {
            HttpResponseMessage response = Json(
                HttpStatusCode.OK,
                "{\"correlationId\":\"corr-lifecycle\",\"payload\":{\"count\":3},\"metadata\":{\"provenance\":\"ProjectionBacked\",\"lifecycle\":\"Current\",\"isStale\":false}}");
            response.Headers.Add("X-Hexalith-Query-Provenance", "ProjectionBacked");
            response.Headers.Add(ProjectionLifecyclePolicy.HeaderName, "Stale");
            return Task.FromResult(response);
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreQueryResult result = await client.SubmitQueryAsync(CreateQueryRequest());

        _ = result.Metadata.ShouldNotBeNull();
        result.Metadata.Lifecycle.ShouldBe(ProjectionLifecycleState.Unknown);
        result.Metadata.IsStale.ShouldBe(false);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SubmitQueryAsync_WithDuplicateSuccessLifecycle_DefaultsUnknown(bool conflicting) {
        using HttpClient httpClient = CreateClient(_ => {
            HttpResponseMessage response = Json(
                HttpStatusCode.OK,
                "{\"correlationId\":\"corr-lifecycle\",\"payload\":{\"count\":3},\"metadata\":{\"provenance\":\"ProjectionBacked\",\"lifecycle\":\"Current\",\"isStale\":false}}");
            response.Headers.Add("X-Hexalith-Query-Provenance", "ProjectionBacked");
            response.Headers.Add(
                ProjectionLifecyclePolicy.HeaderName,
                conflicting ? ["Current", "Stale"] : ["Current", "Current"]);
            return Task.FromResult(response);
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreQueryResult result = await client.SubmitQueryAsync(CreateQueryRequest());

        _ = result.Metadata.ShouldNotBeNull();
        result.Metadata.Lifecycle.ShouldBe(ProjectionLifecycleState.Unknown);
        result.Metadata.IsStale.ShouldBe(false);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("\"current\"", "current")]
    [InlineData("1", "1")]
    [InlineData("\"Unexpected\"", "Unexpected")]
    public async Task SubmitQueryAsync_WithUnsafeSuccessLifecycle_DefaultsUnknown(
        string? bodyLifecycle,
        string? headerLifecycle) {
        string lifecycleProperty = bodyLifecycle is null ? string.Empty : $",\"lifecycle\":{bodyLifecycle}";
        using HttpClient httpClient = CreateClient(_ => {
            HttpResponseMessage response = Json(
                HttpStatusCode.OK,
                $"{{\"correlationId\":\"corr-lifecycle\",\"payload\":{{\"count\":3}},\"metadata\":{{\"provenance\":\"ProjectionBacked\"{lifecycleProperty}}}}}");
            response.Headers.Add("X-Hexalith-Query-Provenance", "ProjectionBacked");
            if (headerLifecycle is not null) {
                response.Headers.Add(ProjectionLifecyclePolicy.HeaderName, headerLifecycle);
            }

            return Task.FromResult(response);
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreQueryResult result = await client.SubmitQueryAsync(CreateQueryRequest());

        _ = result.Metadata.ShouldNotBeNull();
        result.Metadata.Lifecycle.ShouldBe(ProjectionLifecycleState.Unknown);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Unexpected")]
    [InlineData("projectionbacked")]
    public async Task SubmitQueryAsync_WithUnsafeNotModifiedProvenance_ThrowsGatewayException(string? provenance) {
        using HttpClient httpClient = CreateClient(_ => {
            var response = new HttpResponseMessage(HttpStatusCode.NotModified);
            response.Headers.ETag = new EntityTagHeaderValue("\"etag-unsafe\"");
            if (provenance is not null) {
                response.Headers.Add("X-Hexalith-Query-Provenance", provenance);
            }

            return Task.FromResult(response);
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreGatewayException exception = await Should.ThrowAsync<EventStoreGatewayException>(
            () => client.SubmitQueryAsync(CreateQueryRequest(), "etag-unsafe"));

        exception.StatusCode.ShouldBe(502);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("*")]
    [InlineData("W/\"etag-unsafe\"")]
    public async Task SubmitQueryAsync_WithoutStrongNotModifiedETag_ThrowsGatewayException(string? etag) {
        using HttpClient httpClient = CreateClient(_ => {
            var response = new HttpResponseMessage(HttpStatusCode.NotModified);
            response.Headers.ETag = etag switch {
                null => null,
                "*" => EntityTagHeaderValue.Any,
                _ => EntityTagHeaderValue.Parse(etag),
            };
            response.Headers.Add("X-Hexalith-Query-Provenance", "ProjectionBacked");
            return Task.FromResult(response);
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreGatewayException exception = await Should.ThrowAsync<EventStoreGatewayException>(
            () => client.SubmitQueryAsync(CreateQueryRequest(), "etag-unsafe"));

        exception.StatusCode.ShouldBe(502);
    }

    [Fact]
    public async Task SubmitQueryAsync_WithDuplicateNotModifiedProvenance_ThrowsGatewayException() {
        using HttpClient httpClient = CreateClient(_ => {
            var response = new HttpResponseMessage(HttpStatusCode.NotModified);
            response.Headers.ETag = new EntityTagHeaderValue("\"etag-unsafe\"");
            response.Headers.Add("X-Hexalith-Query-Provenance", ["ProjectionBacked", "ProjectionBacked"]);
            return Task.FromResult(response);
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreGatewayException exception = await Should.ThrowAsync<EventStoreGatewayException>(
            () => client.SubmitQueryAsync(CreateQueryRequest(), "etag-unsafe"));

        exception.StatusCode.ShouldBe(502);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Unexpected")]
    [InlineData("HandlerComputed")]
    public async Task SubmitQueryAsync_WithContradictorySuccessProvenance_DefaultsUnknownAndClearsProjectionEvidence(
        string? headerProvenance) {
        using HttpClient httpClient = CreateClient(_ => {
            HttpResponseMessage response = Json(
                HttpStatusCode.OK,
                "{\"correlationId\":\"corr-safe\",\"payload\":{\"count\":3},\"metadata\":{\"provenance\":\"ProjectionBacked\",\"etag\":\"body-etag\",\"isNotModified\":true,\"isStale\":false,\"isDegraded\":true,\"projectionVersion\":\"v9\"}}");
            response.Headers.ETag = new EntityTagHeaderValue("\"http-etag\"", isWeak: true);
            if (headerProvenance is not null) {
                response.Headers.Add("X-Hexalith-Query-Provenance", headerProvenance);
            }

            return Task.FromResult(response);
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreQueryResult result = await client.SubmitQueryAsync(CreateQueryRequest());

        result.ETag.ShouldBeNull();
        result.IsNotModified.ShouldBeFalse();
        _ = result.Metadata.ShouldNotBeNull();
        result.Metadata.Provenance.ShouldBe(QueryResponseProvenance.Unknown);
        result.Metadata.ETag.ShouldBeNull();
        result.Metadata.IsNotModified.ShouldBeNull();
        result.Metadata.IsStale.ShouldBeNull();
        result.Metadata.ProjectionVersion.ShouldBeNull();
        result.Metadata.IsDegraded.ShouldBe(true);
    }

    [Fact]
    public async Task SubmitQueryAsync_WithDuplicateSuccessProvenance_DefaultsUnknownAndClearsProjectionEvidence() {
        using HttpClient httpClient = CreateClient(_ => {
            HttpResponseMessage response = Json(
                HttpStatusCode.OK,
                "{\"correlationId\":\"corr-safe\",\"payload\":{\"count\":3},\"metadata\":{\"provenance\":\"ProjectionBacked\",\"etag\":\"body-etag\",\"isNotModified\":true,\"isStale\":false,\"projectionVersion\":\"v9\"}}");
            response.Headers.ETag = new EntityTagHeaderValue("\"http-etag\"");
            response.Headers.Add("X-Hexalith-Query-Provenance", ["ProjectionBacked", "ProjectionBacked"]);
            return Task.FromResult(response);
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreQueryResult result = await client.SubmitQueryAsync(CreateQueryRequest());

        result.ETag.ShouldBeNull();
        _ = result.Metadata.ShouldNotBeNull();
        result.Metadata.Provenance.ShouldBe(QueryResponseProvenance.Unknown);
        result.Metadata.ETag.ShouldBeNull();
        result.Metadata.IsNotModified.ShouldBeNull();
        result.Metadata.IsStale.ShouldBeNull();
        result.Metadata.ProjectionVersion.ShouldBeNull();
    }

    [Theory]
    [InlineData("HandlerComputed")]
    [InlineData("Unknown")]
    public async Task SubmitQueryAsync_WithNonProjectionProvenance_SanitizesProjectionEvidence(string provenance) {
        using HttpClient httpClient = CreateClient(_ => {
            HttpResponseMessage response = Json(
                HttpStatusCode.OK,
                $$$"""{"correlationId":"corr-safe","payload":{"count":3},"metadata":{"provenance":"{{{provenance}}}","etag":"body-etag","isNotModified":true,"isStale":false,"isDegraded":true,"projectionVersion":"v9","warningCodes":["degraded_search"]}}""");
            response.Headers.ETag = new EntityTagHeaderValue("\"http-etag\"", isWeak: true);
            response.Headers.Add("X-Hexalith-Query-Provenance", provenance);
            return Task.FromResult(response);
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreQueryResult result = await client.SubmitQueryAsync(CreateQueryRequest());

        result.ETag.ShouldBeNull();
        result.IsNotModified.ShouldBeFalse();
        _ = result.Metadata.ShouldNotBeNull();
        result.Metadata.ETag.ShouldBeNull();
        result.Metadata.IsNotModified.ShouldBeNull();
        result.Metadata.IsStale.ShouldBeNull();
        result.Metadata.ProjectionVersion.ShouldBeNull();
        result.Metadata.IsDegraded.ShouldBe(true);
        result.Metadata.WarningCodes.ShouldBe([QueryWarningCodes.DegradedSearch]);
    }

    [Fact]
    public async Task SubmitQueryAsync_WithProjectionProvenanceAndBodyOnlyETag_LeavesValidatorAbsent() {
        using HttpClient httpClient = CreateClient(_ => {
            HttpResponseMessage response = Json(HttpStatusCode.OK, """
                {"correlationId":"corr-2","payload":{"count":3},"metadata":{"provenance":"ProjectionBacked","etag":"body-etag","projectionVersion":"v9"}}
                """);
            response.Headers.Add(QueryResponseProvenancePolicy.HeaderName, "ProjectionBacked");
            return Task.FromResult(response);
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreQueryResult result = await client.SubmitQueryAsync(CreateQueryRequest());

        result.ETag.ShouldBeNull();
        result.Metadata.ShouldNotBeNull().ETag.ShouldBeNull();
        result.Metadata.Provenance.ShouldBe(QueryResponseProvenance.ProjectionBacked);
        result.Metadata.ProjectionVersion.ShouldBe("v9");
    }

    [Fact]
    public async Task SubmitCommandAsync_WithProblemDetails_ThrowsGatewayException() {
        const string ProblemJson = """
            {
              "type": "https://hexalith.io/problems/insufficient-permissions",
              "title": "Insufficient Permissions",
              "status": 403,
              "detail": "Missing role.",
              "correlationId": "corr-denied",
              "tenantId": "tenant-a",
              "reason": "missing-role",
              "reasonCode": "insufficient_role",
              "retryAfter": "PT30S",
              "errors": {
                "permissions": "commands:* is required"
              },
              "traceCode": "trace-123"
            }
            """;
        using HttpClient httpClient = CreateClient(_ => Task.FromResult(Json(HttpStatusCode.Forbidden, ProblemJson, "application/problem+json")));
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreGatewayException ex = await Assert.ThrowsAsync<EventStoreGatewayException>(
            () => client.SubmitCommandAsync(CreateCommandRequest()));

        ex.StatusCode.ShouldBe(403);
        ex.Title.ShouldBe("Insufficient Permissions");
        ex.Type.ShouldBe("https://hexalith.io/problems/insufficient-permissions");
        ex.Detail.ShouldBe("Missing role.");
        ex.CorrelationId.ShouldBe("corr-denied");
        ex.TenantId.ShouldBe("tenant-a");
        ex.Reason.ShouldBe("missing-role");
        ex.ReasonCode.ShouldBe("insufficient_role");
        ex.RetryAfter.ShouldBe("PT30S");
        ex.Errors.ShouldContainKey("permissions");
        ex.Errors["permissions"].ShouldBe("commands:* is required");
        ex.Extensions.ShouldContainKey("traceCode");
        ex.Extensions["traceCode"].GetString().ShouldBe("trace-123");
    }

    [Fact]
    public async Task SubmitCommandAsync_WithExpiredIdempotencyKey_PreservesCanonicalContract() {
        const string ProblemJson = """
            {
              "type": "https://hexalith.io/problems/idempotency-key-expired",
              "title": "Idempotency Key Expired",
              "status": 409,
              "detail": "Refresh current state, then submit the intended mutation with a new idempotency key.",
              "correlationId": "corr-current",
              "reasonCode": "idempotency_key_expired",
              "code": "idempotency_key_expired",
              "category": "idempotency_key_expired",
              "retryable": false,
              "clientAction": "refresh_state_then_submit_with_new_key"
            }
            """;
        using HttpClient httpClient = CreateClient(
            _ => Task.FromResult(Json(HttpStatusCode.Conflict, ProblemJson, "application/problem+json")));
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreGatewayException exception = await Should.ThrowAsync<EventStoreGatewayException>(
            () => client.SubmitCommandAsync(CreateCommandRequest()));

        exception.StatusCode.ShouldBe(409);
        exception.ReasonCode.ShouldBe("idempotency_key_expired");
        exception.CorrelationId.ShouldBe("corr-current");
        exception.RetryAfter.ShouldBeNull();
        exception.Code.ShouldBe("idempotency_key_expired");
        exception.Category.ShouldBe("idempotency_key_expired");
        exception.Retryable.ShouldBe(false);
        exception.ClientAction.ShouldBe("refresh_state_then_submit_with_new_key");
        exception.Extensions["code"].GetString().ShouldBe("idempotency_key_expired");
        exception.Extensions["category"].GetString().ShouldBe("idempotency_key_expired");
        exception.Extensions["retryable"].GetBoolean().ShouldBeFalse();
        exception.Extensions["clientAction"].GetString()
            .ShouldBe("refresh_state_then_submit_with_new_key");
    }

    [Fact]
    public async Task SubmitCommandAsync_WithRawPayloadTooLargeResponse_ThrowsStatusOnlyGatewayException() {
        using HttpClient httpClient = CreateClient(
            _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.RequestEntityTooLarge) {
                ReasonPhrase = "Payload Too Large",
                Content = new StringContent("too large", Encoding.UTF8, "text/plain"),
            }));
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreGatewayException ex = await Assert.ThrowsAsync<EventStoreGatewayException>(
            () => client.SubmitCommandAsync(CreateCommandRequest()));

        ex.StatusCode.ShouldBe(413);
        ex.Title.ShouldBe("Payload Too Large");
        ex.CorrelationId.ShouldBeNull();
        ex.Extensions.ShouldBeEmpty();
    }

    [Fact]
    public async Task SubmitCommandAsync_WithCanceledToken_ThrowsOperationCanceledException() {
        using var cancellationSource = new CancellationTokenSource();
        await cancellationSource.CancelAsync();
        using HttpClient httpClient = CreateClient(_ =>
            Task.FromResult(Json(HttpStatusCode.Accepted, "{\"correlationId\":\"corr-1\"}")));
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.SubmitCommandAsync(CreateCommandRequest(), cancellationSource.Token));
    }

    [Fact]
    public async Task SubmitQueryAsync_WithSuccessFalse_ThrowsSemanticGatewayException() {
        const string QueryJson = """
            {
              "correlationId": "corr-semantic",
              "success": false,
              "errorMessage": "Projection denied.",
              "payload": {
                "reason": "forbidden"
              }
            }
            """;
        using HttpClient httpClient = CreateClient(_ => Task.FromResult(Json(HttpStatusCode.OK, QueryJson)));
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreGatewayException ex = await Assert.ThrowsAsync<EventStoreGatewayException>(
            () => client.SubmitQueryAsync(CreateQueryRequest()));

        ex.StatusCode.ShouldBe(200);
        ex.Title.ShouldBe("Query semantic failure");
        ex.Detail.ShouldBe("Projection denied.");
        ex.CorrelationId.ShouldBe("corr-semantic");
    }

    [Fact]
    public async Task SubmitQueryAsyncTyped_WithSuccessFalse_ThrowsSemanticGatewayException() {
        const string QueryJson = """
            {
              "correlationId": "corr-semantic",
              "success": false,
              "errorMessage": "Projection denied.",
              "payload": {
                "reason": "forbidden"
              }
            }
            """;
        using HttpClient httpClient = CreateClient(_ => Task.FromResult(Json(HttpStatusCode.OK, QueryJson)));
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreGatewayException ex = await Assert.ThrowsAsync<EventStoreGatewayException>(
            () => client.SubmitQueryAsync<CounterDto>(CreateQueryRequest()));

        ex.StatusCode.ShouldBe(200);
        ex.Title.ShouldBe("Query semantic failure");
        ex.Detail.ShouldBe("Projection denied.");
        ex.CorrelationId.ShouldBe("corr-semantic");
    }

    [Theory]
    [InlineData("etag-1", "\"etag-1\"")]
    [InlineData("\"etag-1\"", "\"etag-1\"")]
    [InlineData(" \t\"etag-1\"\t ", "\"etag-1\"")]
    [InlineData("Y291bnRlcg.AAAAAAAAAAAAAAAAAAAAAA", "\"Y291bnRlcg.AAAAAAAAAAAAAAAAAAAAAA\"")]
    [InlineData("\"Y291bnRlcg.AAAAAAAAAAAAAAAAAAAAAA\"", "\"Y291bnRlcg.AAAAAAAAAAAAAAAAAAAAAA\"")]
    [InlineData("\"opaque,validator\"", "\"opaque,validator\"")]
    [InlineData("!#$%&'()*+,-./09:;<=?@AZ[]^_`az{|}~", "\"!#$%&'()*+,-./09:;<=?@AZ[]^_`az{|}~\"")]
    [InlineData("\"!#$%&'()*+,-./09:;<=?@AZ[]^_`az{|}~\"", "\"!#$%&'()*+,-./09:;<=?@AZ[]^_`az{|}~\"")]
    [InlineData("a\\", "\"a\\\"")]
    [InlineData("\"a\\\"", "\"a\\\"")]
    [InlineData("\"W/opaque\"", "\"W/opaque\"")]
    public async Task SubmitQueryAsync_WithSupportedIfNoneMatch_SendsQuotedHeader(string ifNoneMatch, string expectedHeader) {
        HttpRequestMessage? observedRequest = null;
        using HttpClient httpClient = CreateClient(request => {
            observedRequest = request;
            return Task.FromResult(Json(HttpStatusCode.OK, "{\"correlationId\":\"corr-2\",\"payload\":{\"count\":3}}"));
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        _ = await client.SubmitQueryAsync(CreateQueryRequest(), ifNoneMatch);

        _ = observedRequest.ShouldNotBeNull();
        observedRequest.Headers.TryGetValues("If-None-Match", out IEnumerable<string>? values).ShouldBeTrue();
        _ = values.ShouldNotBeNull();
        values.Single().ShouldBe(expectedHeader);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SubmitQueryAsync_WithMaxLengthIfNoneMatch_SendsQuotedHeaderAndHandlesNotModified(bool quoted) {
        string opaqueTag = new('a', 4096);
        string ifNoneMatch = quoted ? $"\"{opaqueTag}\"" : opaqueTag;
        string expectedHeader = $"\"{opaqueTag}\"";
        HttpRequestMessage? observedRequest = null;
        using HttpClient httpClient = CreateClient(request => {
            observedRequest = request;
            var response = new HttpResponseMessage(HttpStatusCode.NotModified);
            response.Headers.ETag = new EntityTagHeaderValue(expectedHeader);
            response.Headers.Add(QueryResponseProvenancePolicy.HeaderName, "ProjectionBacked");
            return Task.FromResult(response);
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreQueryResult result = await client.SubmitQueryAsync(CreateQueryRequest(), ifNoneMatch);

        _ = observedRequest.ShouldNotBeNull();
        observedRequest.Headers.TryGetValues("If-None-Match", out IEnumerable<string>? values).ShouldBeTrue();
        _ = values.ShouldNotBeNull();
        values.Single().ShouldBe(expectedHeader);
        result.IsNotModified.ShouldBeTrue();
        result.ETag.ShouldBe(opaqueTag);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SubmitQueryAsync_WithOversizedIfNoneMatch_OmitsHeaderAndServesBody(bool quoted) {
        string opaqueTag = new('a', 4097);
        string ifNoneMatch = quoted ? $"\"{opaqueTag}\"" : opaqueTag;
        HttpRequestMessage? observedRequest = null;
        using HttpClient httpClient = CreateClient(request => {
            observedRequest = request;
            return Task.FromResult(Json(HttpStatusCode.OK, "{\"correlationId\":\"corr-2\",\"payload\":{\"count\":3}}"));
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreQueryResult result = await client.SubmitQueryAsync(CreateQueryRequest(), ifNoneMatch);

        _ = observedRequest.ShouldNotBeNull();
        observedRequest.Headers.Contains("If-None-Match").ShouldBeFalse();
        result.IsNotModified.ShouldBeFalse();
    }

    [Fact]
    public async Task SubmitQueryAsync_CommaValidatorFromResponse_IsReusableOnNextRequest() {
        int requests = 0;
        using HttpClient httpClient = CreateClient(request => {
            requests++;
            HttpResponseMessage response;
            if (requests == 1) {
                response = Json(HttpStatusCode.OK,
                    """{"correlationId":"corr-1","payload":{"count":3},"metadata":{"provenance":"ProjectionBacked"}}""");
            }
            else {
                request.Headers.IfNoneMatch.Single().Tag.ShouldBe("\"opaque,validator\"");
                response = new HttpResponseMessage(HttpStatusCode.NotModified);
            }

            response.Headers.ETag = new EntityTagHeaderValue("\"opaque,validator\"");
            response.Headers.Add("X-Hexalith-Query-Provenance", "ProjectionBacked");
            return Task.FromResult(response);
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreQueryResult original = await client.SubmitQueryAsync(CreateQueryRequest());
        EventStoreQueryResult reused = await client.SubmitQueryAsync(CreateQueryRequest(), original.ETag);

        original.ETag.ShouldBe("opaque,validator");
        reused.IsNotModified.ShouldBeTrue();
        reused.ETag.ShouldBe(original.ETag);
        requests.ShouldBe(2);
    }

    [Fact]
    public async Task SubmitQueryAsync_WithEmptyIfNoneMatch_OmitsHeader() {
        HttpRequestMessage? observedRequest = null;
        using HttpClient httpClient = CreateClient(request => {
            observedRequest = request;
            return Task.FromResult(Json(HttpStatusCode.OK, "{\"correlationId\":\"corr-2\",\"payload\":{\"count\":3}}"));
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        _ = await client.SubmitQueryAsync(CreateQueryRequest(), " ");

        _ = observedRequest.ShouldNotBeNull();
        observedRequest.Headers.Contains("If-None-Match").ShouldBeFalse();
    }

    [Theory]
    [InlineData("\"\"")]
    [InlineData("\"   \"")]
    [InlineData("*")]
    [InlineData("\"*\"")]
    [InlineData(" \"*\" ")]
    [InlineData("W/\"etag-1\"")]
    [InlineData("w/\"etag-1\"")]
    [InlineData("W/etag-1")]
    [InlineData("w/etag-1")]
    [InlineData("\"")]
    [InlineData("\"unterminated")]
    [InlineData("unterminated\"")]
    [InlineData("a\"b")]
    [InlineData("\"a\"b\"")]
    [InlineData("\"a\", \"b\"")]
    [InlineData("\"a\",\"b\"")]
    [InlineData("a, b")]
    [InlineData("☃")]
    [InlineData("\"☃\"")]
    [InlineData("tag-\u0100")]
    [InlineData("\"tag-\u0100\"")]
    [InlineData("tag-😀")]
    [InlineData("\"tag-😀\"")]
    [InlineData("タグ")]
    [InlineData("\"タグ\"")]
    [InlineData("caf\u00e9")]
    [InlineData("\"caf\u00e9\"")]
    [InlineData("tag val")]
    [InlineData("\"tag val\"")]
    [InlineData("tag\tval")]
    [InlineData("\"tag\tval\"")]
    [InlineData("tag\r\nval")]
    [InlineData("etag-1\r\n")]
    [InlineData("\netag-1")]
    [InlineData("tag\0val")]
    [InlineData("\"tag\0val\"")]
    [InlineData("tag\x7fval")]
    [InlineData("\"tag\x7fval\"")]
    public async Task SubmitQueryAsync_WithUnsupportedIfNoneMatch_OmitsHeaderAndServesBody(string ifNoneMatch) {
        // RFC 9110 conditional forms the gateway cannot express (wildcard, weak validators, tag
        // lists, empty/oversized/non-ASCII/control/malformed tags) degrade to an unconditional
        // request instead of failing the call with FormatException or a hard 400.
        HttpRequestMessage? observedRequest = null;
        using HttpClient httpClient = CreateClient(request => {
            observedRequest = request;
            return Task.FromResult(Json(HttpStatusCode.OK, "{\"correlationId\":\"corr-2\",\"payload\":{\"count\":3}}"));
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreQueryResult result = await client.SubmitQueryAsync(CreateQueryRequest(), ifNoneMatch);

        _ = observedRequest.ShouldNotBeNull();
        observedRequest.Headers.Contains("If-None-Match").ShouldBeFalse();
        result.IsNotModified.ShouldBeFalse();
    }

    [Fact]
    public async Task SubmitQueryAsync_WhenTransportFails_ThrowsGatewayServiceUnavailable() {
        using HttpClient httpClient = CreateClient(_ => throw new HttpRequestException("connection refused"));
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreGatewayException ex = await Assert.ThrowsAsync<EventStoreGatewayException>(
            () => client.SubmitQueryAsync(CreateQueryRequest()));

        ex.StatusCode.ShouldBe(503);
        _ = ex.InnerException.ShouldBeOfType<HttpRequestException>();
    }

    [Fact]
    public async Task SubmitQueryAsync_WithProjectionProvenanceAndWeakResponseETag_ThrowsGatewayException() {
        using HttpClient httpClient = CreateClient(_ => {
            HttpResponseMessage response = Json(HttpStatusCode.OK, """
                {"correlationId":"corr-2","payload":{"count":3},"metadata":{"provenance":"ProjectionBacked"}}
                """);
            response.Headers.Add(QueryResponseProvenancePolicy.HeaderName, "ProjectionBacked");
            response.Headers.ETag = new EntityTagHeaderValue("\"etag-2\"", isWeak: true);
            return Task.FromResult(response);
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreGatewayException ex = await Assert.ThrowsAsync<EventStoreGatewayException>(
            () => client.SubmitQueryAsync(CreateQueryRequest()));

        ex.StatusCode.ShouldBe(200);
        ex.Detail.ShouldBe("Query response contained an unsupported weak ETag.");
    }

    [Fact]
    public async Task SubmitQueryAsync_WithLegacyResponseAndWeakETag_IgnoresValidator() {
        using HttpClient httpClient = CreateClient(_ => {
            HttpResponseMessage response = Json(HttpStatusCode.OK, "{\"correlationId\":\"corr-2\",\"payload\":{\"count\":3}}");
            response.Headers.ETag = new EntityTagHeaderValue("\"etag-2\"", isWeak: true);
            return Task.FromResult(response);
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreQueryResult result = await client.SubmitQueryAsync(CreateQueryRequest());

        result.ETag.ShouldBeNull();
        result.Metadata.ShouldNotBeNull().Provenance.ShouldBe(QueryResponseProvenance.Unknown);
        result.Payload.ShouldNotBeNull().GetProperty("count").GetInt32().ShouldBe(3);
    }

    [Fact]
    public async Task SubmitQueryAsync_WithMalformedBody_ThrowsGatewayException() {
        using HttpClient httpClient = CreateClient(_ => Task.FromResult(Json(HttpStatusCode.OK, "{")));
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreGatewayException ex = await Assert.ThrowsAsync<EventStoreGatewayException>(
            () => client.SubmitQueryAsync(CreateQueryRequest()));

        ex.StatusCode.ShouldBe(200);
        ex.Detail.ShouldBe("Query response body could not be parsed.");
    }

    [Fact]
    public async Task SubmitQueryAsync_WithEmptyBody_ThrowsGatewayException() {
        using HttpClient httpClient = CreateClient(_ => Task.FromResult(Json(HttpStatusCode.OK, string.Empty)));
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreGatewayException ex = await Assert.ThrowsAsync<EventStoreGatewayException>(
            () => client.SubmitQueryAsync(CreateQueryRequest()));

        ex.StatusCode.ShouldBe(200);
        ex.Detail.ShouldBe("Query response body could not be parsed.");
    }

    [Fact]
    public async Task SubmitQueryAsyncTyped_WithInvalidPayloadShape_ThrowsGatewayException() {
        using HttpClient httpClient = CreateClient(_ => Task.FromResult(Json(HttpStatusCode.OK, "{\"correlationId\":\"corr-2\",\"payload\":{\"count\":\"invalid\"}}")));
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreGatewayException ex = await Assert.ThrowsAsync<EventStoreGatewayException>(
            () => client.SubmitQueryAsync<CounterDto>(CreateQueryRequest()));

        ex.StatusCode.ShouldBe(200);
        ex.Detail.ShouldBe("Query response payload could not be deserialized.");
    }

    [Fact]
    public async Task SubmitCommandAsync_WithNonJsonResponseAndRetryAfterHeader_ThrowsGatewayExceptionWithRetryAfter() {
        using HttpClient httpClient = CreateClient(_ => {
            var response = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) {
                ReasonPhrase = "Service Unavailable",
                Content = new StringContent("back off", Encoding.UTF8, "text/plain"),
            };
            response.Headers.Add("Retry-After", "120");
            return Task.FromResult(response);
        });
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreGatewayException ex = await Assert.ThrowsAsync<EventStoreGatewayException>(
            () => client.SubmitCommandAsync(CreateCommandRequest()));

        ex.StatusCode.ShouldBe(503);
        ex.RetryAfter.ShouldBe("120");
    }

    [Fact]
    public async Task SubmitQueryAsync_WithCanceledToken_ThrowsOperationCanceledException() {
        using var cancellationSource = new CancellationTokenSource();
        await cancellationSource.CancelAsync();
        using HttpClient httpClient = CreateClient(_ =>
            Task.FromResult(Json(HttpStatusCode.OK, "{\"correlationId\":\"corr-2\",\"payload\":{\"count\":3}}")));
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.SubmitQueryAsync(CreateQueryRequest(), cancellationToken: cancellationSource.Token));
    }

    private static SubmitCommandRequest CreateCommandRequest() {
        JsonElement payload = JsonSerializer.SerializeToElement(new { name = "Demo" });
        return new SubmitCommandRequest(
            "message-1",
            "tenant-a",
            "party",
            "party-1",
            "CreateParty",
            payload,
            "message-1");
    }

    [Fact]
    public async Task SubmitQueryAsync_WithProblemDetailsReasonCode_ExposesReasonCodeOnException() {
        const string problemJson = """
            {
                "type": "https://eventstore.hexalith.com/problems/not-found",
                "title": "Not Found",
                "status": 404,
                "detail": "The requested resource was not found.",
                "correlationId": "corr-404",
                "reasonCode": "query_projection_missing"
            }
            """;
        using HttpClient httpClient = CreateClient(_ =>
            Task.FromResult(Json(HttpStatusCode.NotFound, problemJson, "application/problem+json")));
        var client = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        EventStoreGatewayException ex = await Should.ThrowAsync<EventStoreGatewayException>(
            () => client.SubmitQueryAsync(CreateQueryRequest()));

        ex.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
        ex.ReasonCode.ShouldBe("query_projection_missing");
        ex.CorrelationId.ShouldBe("corr-404");
    }

    private static SubmitQueryRequest CreateQueryRequest()
        => new(
            Tenant: "tenant-a",
            Domain: "party",
            AggregateId: "party-1",
            QueryType: "GetParty",
            EntityId: "party-1");

    private static HttpClient CreateClient(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler)
        => CreateClient((request, _) => handler(request));

    private static HttpClient CreateClient(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
        => new(new RecordingHandler(handler)) { BaseAddress = new Uri("https://eventstore.local/") };

    private static HttpResponseMessage Json(HttpStatusCode statusCode, string json, string contentType = "application/json")
        => new(statusCode) {
            Content = new StringContent(json, Encoding.UTF8, contentType),
        };

    private sealed record CounterDto(int Count);

    private sealed class LegacyGatewayClient : IEventStoreGatewayClient {
        public Task<SubmitCommandResponse> SubmitCommandAsync(
            SubmitCommandRequest request,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<EventStoreQueryResult> SubmitQueryAsync(
            SubmitQueryRequest request,
            string? ifNoneMatch = null,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<EventStoreQueryResult<T>> SubmitQueryAsync<T>(
            SubmitQueryRequest request,
            string? ifNoneMatch = null,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<StreamReadPage> ReadStreamAsync(
            StreamReadRequest request,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private sealed class RecordingHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => handler(request, cancellationToken);
    }
}
