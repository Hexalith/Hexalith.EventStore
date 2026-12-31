using System.Net;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Streams;

using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Client.Tests.Gateway;

public sealed class EventStoreGatewayWorkloadClientTests
{
    /// <summary>Submission failures keep the HTTP status and any independent retry guidance.</summary>
    [Theory]
    [InlineData(503, """{"status":403}""", null, null, null)]
    [InlineData(403, """{"status":503}""", null, null, null)]
    [InlineData(403, """{"status":403,"retryable":false}""", null, false, null)]
    [InlineData(503, """{"status":503,"retryable":true}""", "60", true, "60")]
    [InlineData(403, """{"status":503,"retryable":true,"retryAfter":"PT30S"}""", "60", true, "PT30S")]
    [InlineData(503, """{"status":403,"retryAfter":" "}""", "60", null, "60")]
    [InlineData(403, """{"status":"503","retryable":true}""", null, true, null)]
    [InlineData(503, null, "60", null, "60")]
    [InlineData(403, "", null, null, null)]
    [InlineData(503, """{"status":403""", "60", null, "60")]
    [InlineData(503, """{"status":403,"title":"\uD800"}""", "60", null, "60")]
    [InlineData(403, """{"status":503,"detail":"\uD800","retryable":true,"retryAfter":"PT30S"}""", "60", true, "PT30S")]
    [InlineData(403, "null", "60", null, "60")]
    [InlineData(503, "[]", "60", null, "60")]
    public async Task SubmitWorkloadCommandPreservesHttpStatusAndRetryHintsAsync(
        int httpStatus, string? body, string? retryAfterHeader, bool? expectedRetryable, string? expectedRetryAfter)
    {
        using var http = new HttpClient(new Handler(_ =>
        {
            var response = new HttpResponseMessage((HttpStatusCode)httpStatus);
            if (body is not null)
            {
                response.Content = new StringContent(body, Encoding.UTF8, "application/problem+json");
            }

            if (retryAfterHeader is not null)
            {
                response.Headers.Add("Retry-After", retryAfterHeader);
            }

            return response;
        })) { BaseAddress = new Uri("https://eventstore.test/") };
        var client = new EventStoreGatewayClient(http, Options.Create(new EventStoreGatewayClientOptions()), new StubAssertions());
        var request = new SubmitCommandRequest("message-1", "tenant-a", "timesheets", "entry-1", "CommitMagicLinkUse",
            JsonSerializer.SerializeToElement(new { capabilityId = "capability-1" }));

        var error = await Should.ThrowAsync<EventStoreGatewayException>(
            () => client.SubmitWorkloadCommandAsync(request, TestContext.Current.CancellationToken));

        error.StatusCode.ShouldBe(httpStatus);
        error.Retryable.ShouldBe(expectedRetryable);
        error.RetryAfter.ShouldBe(expectedRetryAfter);
    }

    [Fact]
    public async Task RetryUsesTheOriginalWorkloadRequestAndChecksTheSuccessorLineage()
    {
        const string logical = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
        const string successor = "01ARZ3NDEKTSV4RRFFQ69G5FAW";
        var original = new SubmitCommandRequest(logical, "tenant-a", "orders", "a", "confirm",
            JsonSerializer.SerializeToElement(new { order = "a" }));
        IEventStoreGatewayClient gateway = Substitute.For<IEventStoreGatewayClient>();
        gateway.SubmitWorkloadCommandAsync(Arg.Any<SubmitCommandRequest>(), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResponse(logical, MessageId: successor),
                new SubmitCommandResponse(logical, MessageId: logical));
        CancellationToken token = TestContext.Current.CancellationToken;
        SubmitCommandResponse receipt = await gateway.RetryWorkloadCommandAsync(original, token);
        await gateway.Received(1).SubmitWorkloadCommandAsync(Arg.Is<SubmitCommandRequest>(request =>
            request.MessageId == logical && request.Extensions![WorkloadRetry.ExtensionKey] == WorkloadRetry.Retry), token);
        var status = new CommandStatusQueryResponse(logical, nameof(CommandStatus.Completed),
            (int)CommandStatus.Completed, MessageId: successor)
        {
            TenantId = original.Tenant, Domain = original.Domain, AggregateId = original.AggregateId,
            EventCount = 1, CommittedEventSequence = 2,
        };
        receipt.ClassifyWorkloadResult(original, status).ShouldBe(WorkloadRetryOutcome.Committed);
        receipt.ClassifyWorkloadResult(original, status with { CorrelationId = successor })
            .ShouldBe(WorkloadRetryOutcome.Indeterminate);
        var prior = new SubmitCommandResponse(logical, MessageId: logical);
        CommandStatusQueryResponse noOp = status with { MessageId = logical, EventCount = 0, CommittedEventSequence = null };
        prior.ClassifyWorkloadResult(original, noOp).ShouldBe(WorkloadRetryOutcome.Indeterminate);
        prior.ClassifyWorkloadResult(original, noOp with
        {
            Status = nameof(CommandStatus.Rejected), StatusCode = (int)CommandStatus.Rejected, RejectionEventType = "denied",
        }).ShouldBe(WorkloadRetryOutcome.Refused);
        (prior with { ResultPayload = JsonSerializer.Deserialize<JsonElement>(WorkloadRetry.Retained) })
            .ClassifyWorkloadResult(original, noOp).ShouldBe(WorkloadRetryOutcome.Eligible);
        await Should.ThrowAsync<EventStoreGatewayException>(() => gateway.RetryWorkloadCommandAsync(original, token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        await Should.ThrowAsync<OperationCanceledException>(() => gateway.RetryWorkloadCommandAsync(original, canceled.Token));
    }

    [Theory]
    [InlineData("platform:tenants", "tenants", "system", true)]
    [InlineData("platform:global-administrators", "global-administrators", "system", true)]
    [InlineData("platform:tenants", "tenants", "platform:tenants", false)]
    [InlineData("platform:global-administrators", "global-administrators", "tenant-a", false)]
    [InlineData("tenant-a", "timesheets", "tenant-a", true)]
    [InlineData("tenant-a", "timesheets", "system", false)]
    public async Task Stream_scope_mapping_keeps_original_assertion_and_proof_binding(
        string scope, string domain, string storageTenant, bool accepted)
    {
        var original = new StreamReadRequest(scope, domain, "aggregate-1");
        var assertions = Substitute.For<IEventStoreGatewayWorkloadAssertionSource>();
        assertions.IssueAsync(EventStoreGatewayWorkloadOperations.StreamRead, scope, domain, Arg.Any<CancellationToken>())
            .Returns(new ValueTask<string?>("original-assertion"));
        var proofs = Substitute.For<IEventStoreGatewayStreamReadProofSource>();
        proofs.IssueAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<string?>("original-proof"));
        using var http = new HttpClient(new Handler(message =>
        {
            message.Headers.Contains("X-Hexalith-Scope").ShouldBe(scope.StartsWith("platform:", StringComparison.Ordinal));
            if (scope.StartsWith("platform:", StringComparison.Ordinal)) message.Headers.GetValues("X-Hexalith-Scope").ShouldBe([scope]);
            message.Headers.Contains("X-Hexalith-Tenant").ShouldBeFalse();
            message.Headers.GetValues("X-Hexalith-Bound-Stream-Read-Proof").ShouldBe(["original-proof"]);
            message.Headers.GetValues("X-Hexalith-Workload-Assertion").ShouldBe(["original-assertion"]);
            JsonSerializer.Deserialize<StreamReadRequest>(message.Content!.ReadAsStringAsync().GetAwaiter().GetResult(),
                EventStoreGatewayClient.JsonOptions).ShouldBe(original);
            return StreamResponse(storageTenant, domain, "aggregate-1");
        })) { BaseAddress = new Uri("https://eventstore.test/") };
        var gateway = new EventStoreGatewayClient(http, Options.Create(new EventStoreGatewayClientOptions()), assertions, proofs);
        if (accepted) (await gateway.ReadWorkloadStreamAsync(original)).Tenant.ShouldBe(storageTenant);
        else await Should.ThrowAsync<EventStoreGatewayException>(() => gateway.ReadWorkloadStreamAsync(original));
        await proofs.Received(1).IssueAsync(Arg.Is<StreamReadRequest>(request => ReferenceEquals(original, request)), Arg.Any<CancellationToken>());
        await assertions.Received(1).IssueAsync(EventStoreGatewayWorkloadOperations.StreamRead, scope, domain, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("platform:tenants", "global-administrators", null)]
    [InlineData("platform:global-administrators", "tenants", null)]
    [InlineData("platform:other", "other", null)]
    [InlineData("platform:tenants", "tenants", "X-Hexalith-Scope")]
    [InlineData("platform:tenants", "tenants", "X-Hexalith-Tenant")]
    [InlineData("tenant-a", "timesheets", "X-Hexalith-Scope")]
    [InlineData("tenant-a", "timesheets", "X-Hexalith-Tenant")]
    public async Task Unsupported_or_conflicting_stream_scope_refuses_before_credentials(
        string scope, string domain, string? header)
    {
        using var http = new HttpClient(new Handler(_ => throw new InvalidOperationException("Unexpected transport")))
            { BaseAddress = new Uri("https://eventstore.test/") };
        if (header is not null) http.DefaultRequestHeaders.Add(header, "conflicting-scope");
        var assertions = Substitute.For<IEventStoreGatewayWorkloadAssertionSource>();
        var proofs = Substitute.For<IEventStoreGatewayStreamReadProofSource>();
        var gateway = new EventStoreGatewayClient(http, Options.Create(new EventStoreGatewayClientOptions()), assertions, proofs);
        await Should.ThrowAsync<InvalidOperationException>(() => gateway.ReadWorkloadStreamAsync(new(scope, domain, "aggregate-1")));
        await proofs.DidNotReceive().IssueAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("other", "aggregate-1")]
    [InlineData("tenants", "other")]
    public async Task Platform_mapping_still_requires_exact_domain_and_aggregate(string domain, string aggregate)
    {
        using var http = new HttpClient(new Handler(_ => StreamResponse("system", domain, aggregate)))
            { BaseAddress = new Uri("https://eventstore.test/") };
        var gateway = new EventStoreGatewayClient(http, Options.Create(new EventStoreGatewayClientOptions()), new StubAssertions());
        await Should.ThrowAsync<EventStoreGatewayException>(() => gateway.ReadWorkloadStreamAsync(new("platform:tenants", "tenants", "aggregate-1")));
    }

    private static HttpResponseMessage StreamResponse(string tenant, string domain, string aggregate)
        => new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(new StreamReadPage(
            tenant, domain, aggregate, [], new(0, null, null, 0, 0, false, null)), EventStoreGatewayClient.JsonOptions),
            Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Workload_calls_attach_assertion_and_use_only_workload_routes()
    {
        var requests = new List<(string Path, string? Assertion, string? Body)>();
        using var http = new HttpClient(new Handler(request =>
        {
            requests.Add((request.RequestUri!.AbsolutePath,
                request.Headers.GetValues("X-Hexalith-Workload-Assertion").Single(),
                request.Content?.ReadAsStringAsync().GetAwaiter().GetResult()));
            string json = request.RequestUri.AbsolutePath switch
            {
                "/api/v1/commands/workload" => """{"correlationId":"message-1","messageId":"message-1"}""",
                "/api/v1/commands/status/workload/tenant-a/message-1" =>
                    """{"correlationId":"message-1","tenantId":"tenant-a","status":"Completed","statusCode":4,"messageId":"message-1","domain":"timesheets","aggregateId":"entry-1","eventCount":2,"committedEventSequence":7}""",
                "/api/v1/streams/read/workload" => JsonSerializer.Serialize(new StreamReadPage(
                    "tenant-a", "timesheets", "entry-1", [],
                    new StreamReadMetadata(0, null, null, 0, 0, false, null)),
                    EventStoreGatewayClient.JsonOptions),
                _ => throw new InvalidOperationException("Unexpected route")
            };
            return new HttpResponseMessage(request.RequestUri.AbsolutePath == "/api/v1/commands/workload"
                ? HttpStatusCode.Accepted : HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        })) { BaseAddress = new Uri("https://eventstore.test/") };
        var source = new StubAssertions();
        var gateway = new EventStoreGatewayClient(http, Options.Create(new EventStoreGatewayClientOptions()), source);

        await gateway.SubmitWorkloadCommandAsync(new SubmitCommandRequest(
            "message-1", "tenant-a", "timesheets", "entry-1", "CommitMagicLinkUse",
            JsonSerializer.SerializeToElement(new { capabilityId = "capability-1" })));
        CommandStatusQueryResponse status = (await gateway.GetWorkloadCommandStatusAsync(
            "tenant-a", "message-1")).ShouldNotBeNull();
        status.TenantId.ShouldBe("tenant-a");
        status.Domain.ShouldBe("timesheets");
        status.AggregateId.ShouldBe("entry-1");
        status.EventCount.ShouldBe(2);
        status.CommittedEventSequence.ShouldBe(7);
        var streamRequest = new StreamReadRequest(
            "tenant-a", "timesheets", "entry-1", FromSequence: 5,
            ContinuationToken: new ReplayContinuationToken("cursor-1"), PageSize: 17);
        (await gateway.ReadWorkloadStreamAsync(streamRequest)).Domain.ShouldBe("timesheets");

        requests.Select(static request => request.Path).ShouldBe([
            "/api/v1/commands/workload",
            "/api/v1/commands/status/workload/tenant-a/message-1",
            "/api/v1/streams/read/workload"
        ]);
        requests.Select(static request => request.Assertion).ShouldAllBe(static assertion => assertion == "signed-assertion");
        requests[1].Body.ShouldBeNull();
        SubmitCommandRequest submitted = JsonSerializer.Deserialize<SubmitCommandRequest>(
            requests[0].Body!, EventStoreGatewayClient.JsonOptions).ShouldNotBeNull();
        submitted.MessageId.ShouldBe("message-1");
        submitted.Tenant.ShouldBe("tenant-a");
        submitted.Domain.ShouldBe("timesheets");
        submitted.AggregateId.ShouldBe("entry-1");
        submitted.CommandType.ShouldBe("CommitMagicLinkUse");
        submitted.Payload.GetProperty("capabilityId").GetString().ShouldBe("capability-1");
        StreamReadRequest transmitted = JsonSerializer.Deserialize<StreamReadRequest>(
            requests[2].Body!, EventStoreGatewayClient.JsonOptions).ShouldNotBeNull();
        transmitted.Tenant.ShouldBe("tenant-a");
        transmitted.Domain.ShouldBe("timesheets");
        transmitted.AggregateId.ShouldBe("entry-1");
        transmitted.FromSequence.ShouldBe(5);
        transmitted.ContinuationToken.ShouldBe(new ReplayContinuationToken("cursor-1"));
        transmitted.PageSize.ShouldBe(17);
        source.Issued.ShouldBe([
            (EventStoreGatewayWorkloadOperations.CommandSubmit, "tenant-a"),
            (EventStoreGatewayWorkloadOperations.CommandStatus, "tenant-a"),
            (EventStoreGatewayWorkloadOperations.StreamRead, "tenant-a")
        ]);
    }

    [Theory]
    [InlineData(CommandStatus.Completed)]
    [InlineData(CommandStatus.PublishFailed)]
    public async Task WorkloadStatusValidatesRejectionEventAgainstLifecycle(CommandStatus status)
    {
        string json = JsonSerializer.Serialize(new
        {
            correlationId = "corr-1",
            messageId = "message-1",
            tenantId = "tenant-a",
            status = status.ToString(),
            statusCode = (int)status,
            rejectionEventType = "OrderRejected",
        });
        using var http = new HttpClient(new Handler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        })) { BaseAddress = new Uri("https://eventstore.test/") };
        var gateway = new EventStoreGatewayClient(http, Options.Create(new EventStoreGatewayClientOptions()), new StubAssertions());

        Task<CommandStatusQueryResponse?> read = gateway.GetWorkloadCommandStatusAsync("tenant-a", "message-1");
        if (status == CommandStatus.Completed)
        {
            await Should.ThrowAsync<EventStoreGatewayException>(() => read);
        }
        else
        {
            (await read).ShouldNotBeNull().RejectionEventType.ShouldBe("OrderRejected");
        }
    }

    [Fact]
    public async Task Missing_assertion_fails_before_transport()
    {
        int calls = 0;
        using var http = new HttpClient(new Handler(_ =>
        {
            calls++;
            return new HttpResponseMessage(HttpStatusCode.OK);
        })) { BaseAddress = new Uri("https://eventstore.test/") };
        var gateway = new EventStoreGatewayClient(http, Options.Create(new EventStoreGatewayClientOptions()));

        await Should.ThrowAsync<InvalidOperationException>(() =>
            gateway.GetWorkloadCommandStatusAsync("tenant-a", "message-1"));
        calls.ShouldBe(0);
    }

    /// <summary>Uses one canonical tenant for the status route, assertion and receipt.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task MixedCaseStatusTenantIsCanonicalBeforeCredentialsAndTransport()
    {
        var assertions = Substitute.For<IEventStoreGatewayWorkloadAssertionSource>();
        assertions.IssueAsync(EventStoreGatewayWorkloadOperations.CommandStatus, "acme", Arg.Any<CancellationToken>())
            .Returns(new ValueTask<string?>("canonical-assertion"));
        using var http = new HttpClient(new Handler(request =>
        {
            request.RequestUri!.AbsolutePath.ShouldBe("/api/v1/commands/status/workload/acme/message-1");
            request.Headers.GetValues("X-Hexalith-Workload-Assertion").ShouldBe(["canonical-assertion"]);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"correlationId":"message-1","tenantId":"acme","status":"Completed","statusCode":4,"messageId":"message-1"}""",
                    Encoding.UTF8, "application/json"),
            };
        })) { BaseAddress = new Uri("https://eventstore.test/") };
        var gateway = new EventStoreGatewayClient(http, Options.Create(new EventStoreGatewayClientOptions()), assertions);

        (await gateway.GetWorkloadCommandStatusAsync("AcMe", "message-1")).ShouldNotBeNull()
            .TenantId.ShouldBe("acme");

        await assertions.Received(1).IssueAsync(EventStoreGatewayWorkloadOperations.CommandStatus,
            "acme", Arg.Any<CancellationToken>());
        assertions.ReceivedCalls().ShouldHaveSingleItem();
    }

    /// <summary>Rejects invalid and reserved status scope before credentials or transport.</summary>
    /// <param name="tenant">The invalid tenant.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData(" acme")]
    [InlineData("acme ")]
    [InlineData("ac_me")]
    [InlineData("-acme")]
    [InlineData("acme-")]
    [InlineData("system")]
    [InlineData("SYSTEM")]
    [InlineData("platform:tenants")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task InvalidStatusTenantNeverAcquiresCredentials(string tenant)
    {
        using var http = new HttpClient(new Handler(_ => throw new InvalidOperationException("Unexpected transport")))
            { BaseAddress = new Uri("https://eventstore.test/") };
        var assertions = Substitute.For<IEventStoreGatewayWorkloadAssertionSource>();
        var gateway = new EventStoreGatewayClient(http, Options.Create(new EventStoreGatewayClientOptions()), assertions);

        await Should.ThrowAsync<ArgumentException>(() => gateway.GetWorkloadCommandStatusAsync(tenant, "message-1"));

        assertions.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Rejects additional scope headers before credentials or transport.</summary>
    /// <param name="header">The extra scope header.</param>
    /// <param name="value">The duplicate or conflicting scope.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData("X-Hexalith-Tenant", "acme")]
    [InlineData("X-Hexalith-Tenant", "other")]
    [InlineData("X-Hexalith-Scope", "platform:tenants")]
    public async Task AdditionalStatusScopeNeverAcquiresCredentials(string header, string value)
    {
        using var http = new HttpClient(new Handler(_ => throw new InvalidOperationException("Unexpected transport")))
            { BaseAddress = new Uri("https://eventstore.test/") };
        http.DefaultRequestHeaders.Add(header, value);
        var assertions = Substitute.For<IEventStoreGatewayWorkloadAssertionSource>();
        var gateway = new EventStoreGatewayClient(http, Options.Create(new EventStoreGatewayClientOptions()), assertions);

        await Should.ThrowAsync<InvalidOperationException>(() => gateway.GetWorkloadCommandStatusAsync("acme", "message-1"));

        assertions.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Sends the signed bound workload status proof header with canonicalized tenant and returns status or null on 404.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task BoundWorkloadCommandStatusAttachesProofAndCanonicalizesTenant()
    {
        var assertions = Substitute.For<IEventStoreGatewayWorkloadAssertionSource>();
        assertions.IssueAsync(EventStoreGatewayWorkloadOperations.CommandStatus, "acme", Arg.Any<CancellationToken>())
            .Returns(new ValueTask<string?>("unbound-assertion"));
        int callCount = 0;
        using var http = new HttpClient(new Handler(request =>
        {
            callCount++;
            request.Method.ShouldBe(HttpMethod.Get);
            request.RequestUri!.AbsolutePath.ShouldBe("/api/v1/commands/status/workload/acme/message-1");
            request.Headers.GetValues("X-Hexalith-Workload-Assertion").ShouldBe(["unbound-assertion"]);
            request.Headers.GetValues(BoundWorkloadCommandProof.HeaderName).ShouldBe(["signed-status-proof"]);
            if (callCount == 2)
            {
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"correlationId":"message-1","tenantId":"acme","status":"Completed","statusCode":4,"messageId":"message-1","domain":"chatbot"}""",
                    Encoding.UTF8, "application/json"),
            };
        })) { BaseAddress = new Uri("https://eventstore.test/") };
        var gateway = new EventStoreGatewayClient(http, Options.Create(new EventStoreGatewayClientOptions()), assertions);

        CommandStatusQueryResponse? status = await gateway.GetBoundWorkloadCommandStatusAsync("AcMe", "message-1", "signed-status-proof");
        status.ShouldNotBeNull();
        status.TenantId.ShouldBe("acme");
        status.Domain.ShouldBe("chatbot");

        (await gateway.GetBoundWorkloadCommandStatusAsync("acme", "message-1", "signed-status-proof")).ShouldBeNull();
    }

    /// <summary>Rejects missing, blank, or oversized status proofs before acquiring credentials or sending HTTP.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task BoundWorkloadCommandStatusRejectsInvalidProofBeforeTransport()
    {
        using var http = new HttpClient(new Handler(_ => throw new InvalidOperationException("Unexpected transport")))
            { BaseAddress = new Uri("https://eventstore.test/") };
        var assertions = Substitute.For<IEventStoreGatewayWorkloadAssertionSource>();
        var gateway = new EventStoreGatewayClient(http, Options.Create(new EventStoreGatewayClientOptions()), assertions);

        await Should.ThrowAsync<ArgumentException>(() => gateway.GetBoundWorkloadCommandStatusAsync("acme", "message-1", ""));
        await Should.ThrowAsync<ArgumentException>(() => gateway.GetBoundWorkloadCommandStatusAsync("acme", "message-1", "   "));
        await Should.ThrowAsync<ArgumentOutOfRangeException>(() =>
            gateway.GetBoundWorkloadCommandStatusAsync("acme", "message-1", new string('a', 8193)));
        await Should.ThrowAsync<ArgumentException>(() =>
            gateway.GetBoundWorkloadCommandStatusAsync("system", "message-1", "signed-status-proof"));

        assertions.ReceivedCalls().ShouldBeEmpty();
    }

    private sealed class StubAssertions : IEventStoreGatewayWorkloadAssertionSource
    {
        public List<(string Operation, string Tenant)> Issued { get; } = [];

        public ValueTask<string?> IssueAsync(string operation, string tenant, CancellationToken cancellationToken)
        {
            Issued.Add((operation, tenant));
            return ValueTask.FromResult<string?>("signed-assertion");
        }
    }

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> handle) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(handle(request));
    }
}
