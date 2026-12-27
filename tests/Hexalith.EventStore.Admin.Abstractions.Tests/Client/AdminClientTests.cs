using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Client;
using Hexalith.EventStore.Admin.Abstractions.Models;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Consistency;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Admin.Abstractions.Models.Tenants;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Security;
using Hexalith.EventStore.Testing.Http;

namespace Hexalith.EventStore.Admin.Abstractions.Tests.Client;

/// <summary>Exercises the public typed boundary through an HTTP handler.</summary>
public sealed class AdminClientTests
{
    private const string Id = "01J8Z9Y0X1W2V3T4S5R6Q7P8N9";

    /// <summary>Verifies the actual HTTP verb and path for every public facet operation.</summary>
    [Fact]
    public async Task EveryServerActionHasExactlyOneTypedMapping()
    {
        List<string> requests = [];
        using HttpClient http = new(new MockHttpMessageHandler(request =>
        {
            requests.Add($"{request.Method} {request.RequestUri!.AbsolutePath}");
            return new HttpResponseMessage(HttpStatusCode.Forbidden);
        })) { BaseAddress = new Uri("https://admin.test") };
        AdminClient client = new(http);
        foreach (PropertyInfo facet in typeof(AdminClient).GetProperties().Where(p => p.PropertyType.Namespace == typeof(AdminClient).Namespace))
        {
            foreach (MethodInfo method in facet.PropertyType.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            {
                object?[] values = method.GetParameters().Select(Sample).ToArray();
                int before = requests.Count;
                await (Task)method.Invoke(facet.GetValue(client), values)!;
                requests.Count.ShouldBe(before + 1, method.Name);
            }
        }

        string[] expected = AdminMutationAuditCatalog.HttpControllerEntries.Select(entry =>
            entry.HttpMethod + " " + Regex.Replace(entry.RouteTemplate!, @"\{[^}]+\}", m => m.Value == "{sequenceNumber}" ? "1" : "item")).ToArray();
        requests.Distinct().Count().ShouldBe(72);
        requests.Order().ShouldBe(expected.Order());
        client.Settings.CapabilityId.ShouldBe("dashboard-settings");
    }

    /// <summary>Malformed tenant, key, page, body and range inputs never reach the handler.</summary>
    [Fact]
    public async Task InvalidInputMakesNoRequests()
    {
        MockHttpMessageHandler handler = new(_ => new HttpResponseMessage(HttpStatusCode.OK));
        using HttpClient http = new(handler) { BaseAddress = new Uri("https://admin.test") };
        AdminClient client = new(http);
        CancellationToken ct = TestContext.Current.CancellationToken;
        foreach (string tenant in new[] { "system", "SysTem", " foo", "foo ", "foo\n", "a%2fb", "a/b", "-a", "a-", new string('a', 65) })
        {
            (await client.Streams.GetRecentlyActiveStreamsAsync(tenant, null, ct: ct)).Outcome.ShouldBe(AdminOutcome.Validation);
        }

        (await client.Projections.PauseProjectionAsync("a", "..", ct)).Outcome.ShouldBe(AdminOutcome.Validation);
        (await client.Storage.SetSnapshotPolicyAsync("a", "b", "c", 0, ct)).Outcome.ShouldBe(AdminOutcome.Validation);
        (await client.Audit.QueryAuditRecordsAsync(new(Count: 501), ct)).Outcome.ShouldBe(AdminOutcome.Validation);
        (await client.Recovery.GetDeadLettersAsync("a", 0, ct: ct)).Outcome.ShouldBe(AdminOutcome.Validation);
        (await client.Recovery.RetryDeadLettersAsync("a", [], ct)).Outcome.ShouldBe(AdminOutcome.Validation);
        (await client.Streams.GetAggregateStateDiffAsync("a", "b", "c", 10, 9, ct)).Outcome.ShouldBe(AdminOutcome.Validation);
        (await client.Streams.SandboxCommandAsync("a", "b", "c", new("test", "[]", null, null, null), ct)).Outcome.ShouldBe(AdminOutcome.Validation);
        (await client.Health.GetHealthHistoryAsync(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(8), ct: ct)).Outcome.ShouldBe(AdminOutcome.Validation);
        (await client.Backups.TriggerRestoreAsync("bkp", DateTimeOffset.UtcNow.AddDays(1), false, "a", ct)).Outcome.ShouldBe(AdminOutcome.Validation);
        (await client.Tenants.AddUserToTenantAsync("a", "user", "invalid", ct)).Outcome.ShouldBe(AdminOutcome.Validation);
        (await client.Tenants.ChangeUserRoleAsync("a", "user", "1", ct)).Outcome.ShouldBe(AdminOutcome.Validation);
        (await client.Projections.ListProjectionsAsync(null, ct)).Outcome.ShouldBe(AdminOutcome.Validation);
        (await client.Backups.GetBackupJobsAsync(null, ct)).Outcome.ShouldBe(AdminOutcome.Validation);
        (await client.Recovery.GetDeadLettersAsync(null, ct: ct)).Outcome.ShouldBe(AdminOutcome.Validation);
        (await client.Consistency.GetChecksAsync(null, ct)).Outcome.ShouldBe(AdminOutcome.Validation);
        handler.CallCount.ShouldBe(0);
    }

    /// <summary>Preserves the opaque continuation value and sends it only once.</summary>
    [Fact]
    public async Task OpaquePageAndSegmentRoundTrip()
    {
        string? path = null;
        using HttpClient http = MockHttpMessageHandler.CreateCapturingClient(
            request => path = request.RequestUri!.PathAndQuery, HttpStatusCode.OK,
            """{"items":[],"totalCount":0,"continuationToken":"a%2Fb+/?="}""");
        AdminClient client = new(http);
        var page = await client.Recovery.GetDeadLettersAsync("Acme", 10, "a%2Fb+/?=", TestContext.Current.CancellationToken);
        path.ShouldBe("/api/v1/admin/dead-letters?tenantId=acme&count=10&continuationToken=a%252Fb%2B%2F%3F%3D");
        page.Value.ShouldNotBeNull().ContinuationToken.ShouldBe("a%2Fb+/?=");
        page.ToString().ShouldNotContain("a%2F");
        _ = await client.Projections.GetProjectionDetailAsync("Acme", "a%2Fb /?#", TestContext.Current.CancellationToken);
        path.ShouldBe("/api/v1/admin/projections/acme/a%252Fb%20%2F%3F%23");
    }

    /// <summary>Maps failures without trusting arbitrary fields or replacing the HTTP status.</summary>
    [Theory]
    [InlineData(400, AdminOutcome.Validation)]
    [InlineData(401, AdminOutcome.Denied)]
    [InlineData(403, AdminOutcome.Denied)]
    [InlineData(404, AdminOutcome.NotFound)]
    [InlineData(409, AdminOutcome.Conflict)]
    [InlineData(429, AdminOutcome.Throttled)]
    [InlineData(501, AdminOutcome.Deferred)]
    [InlineData(503, AdminOutcome.Unavailable)]
    [InlineData(504, AdminOutcome.Timeout)]
    [InlineData(418, AdminOutcome.Unknown)]
    [InlineData(200, AdminOutcome.Malformed)]
    public async Task ErrorsRemainBounded(int status, AdminOutcome expected)
    {
        using HttpClient http = new(new MockHttpMessageHandler(_ =>
        {
            HttpResponseMessage reply = new((HttpStatusCode)status)
            {
                Content = new StringContent(JsonSerializer.Serialize(new
                {
                    detail = "Bearer " + $"SENTINEL-{Guid.NewGuid():N}",
                    reasonCode = "SENTINEL",
                    traceId = "https://SENTINEL",
                    etag = "SENTINEL",
                    field = "tenantId",
                }),
                    Encoding.UTF8, "application/problem+json"),
            };
            reply.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(7));
            reply.Headers.Add("X-Correlation-ID", Id);
            return reply;
        })) { BaseAddress = new Uri("https://admin.test") };
        var result = await new AdminClient(http).Health.GetDaprComponentStatusAsync(TestContext.Current.CancellationToken);
        result.Status.ShouldBe(status);
        result.Outcome.ShouldBe(expected);
        result.CorrelationId.ShouldBe(Id);
        JsonSerializer.Serialize(result).ShouldNotContain("SENTINEL");
        if (status == 429)
        {
            result.RetryAfter.ShouldBe(TimeSpan.FromSeconds(7));
            result.Retryable.ShouldBeTrue();
        }

        if (status == 400)
        {
            result.Fields["field"].ShouldBe("tenantId");
        }
    }

    /// <summary>Headers and a receipt alone cannot turn an accepted write into terminal success.</summary>
    [Theory]
    [InlineData(200, null, AdminOutcome.EvidencePending)]
    [InlineData(202, null, AdminOutcome.Accepted)]
    [InlineData(202, "succeeded", AdminOutcome.Accepted)]
    [InlineData(200, "pending", AdminOutcome.EvidencePending)]
    [InlineData(200, "failed", AdminOutcome.Failed)]
    [InlineData(200, "succeeded", AdminOutcome.Succeeded)]
    public async Task MutationRequiresTerminalEvidence(int status, string? state, AdminOutcome expected)
    {
        MockHttpMessageHandler handler = new(request =>
        {
            string operation = request.Headers.GetValues(AdminAuditHeaders.IdempotencyKey).Single();
            HttpResponseMessage reply = new((HttpStatusCode)status)
            {
                Content = JsonContent.Create(new AdminOperationResult(true, operation, "SENTINEL", null) { AuditId = Id }),
            };
            reply.Headers.ETag = new EntityTagHeaderValue("\"opaque\"");
            if (state is not null)
            {
                reply.Headers.Add(AdminAuditHeaders.AuditState, state);
                reply.Headers.Add(AdminAuditHeaders.AuditId, Id);
                reply.Headers.Add(AdminAuditHeaders.OperationId, operation);
            }

            return reply;
        });
        using HttpClient http = new(handler) { BaseAddress = new Uri("https://admin.test") };
        var result = await new AdminClient(http).Projections.PauseProjectionAsync("tenant", "orders", TestContext.Current.CancellationToken);
        handler.CallCount.ShouldBe(1);
        MessageIdGrammar.IsValid(result.OperationId, 2).ShouldBeTrue();
        result.Outcome.ShouldBe(expected);
        result.Value.ShouldNotBeNull().Success.ShouldBe(expected == AdminOutcome.Succeeded);
        JsonSerializer.Serialize(result).ShouldNotContain("SENTINEL");
    }

    /// <summary>Caller cancellation reaches the transport and cannot trigger another submission.</summary>
    [Fact]
    public async Task CancelDuringMutationKeepsOperationForRefresh()
    {
        using CancellationTokenSource caller = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        MockHttpMessageHandler handler = new(async (_, token) =>
        {
            await caller.CancelAsync();
            await Task.Delay(TimeSpan.FromSeconds(3), token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        using HttpClient http = new(handler) { BaseAddress = new Uri("https://admin.test") };
        var result = await new AdminClient(http).Storage.CreateSnapshotAsync("tenant", "orders", "id", caller.Token);
        result.Outcome.ShouldBe(AdminOutcome.Cancelled);
        result.OperationId.ShouldNotBeNull();
        handler.CallCount.ShouldBe(1);
    }

    /// <summary>Missing status cannot become a positive operator verdict.</summary>
    [Theory]
    [InlineData("""[{"componentName":"store","componentType":"state.redis"}]""")]
    [InlineData("""[{"componentName":"store","componentType":"state.redis","status":99,"lastCheckUtc":"2026-01-01T00:00:00Z"}]""")]
    [InlineData("[null]")]
    public async Task InvalidHealthIsMalformed(string body)
    {
        using HttpClient http = MockHttpMessageHandler.CreateCapturingClient(_ => { }, HttpStatusCode.OK, body);
        var result = await new AdminClient(http).Health.GetDaprComponentStatusAsync(TestContext.Current.CancellationToken);
        result.Outcome.ShouldBe(AdminOutcome.Malformed);
    }

    /// <summary>Both snapshot representations round trip without manufacturing content.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SnapshotRepresentationIsPreserved(bool redacted)
    {
        AggregateStateSnapshot snapshot = redacted
            ? AggregateStateSnapshot.WithRedactedState("a", "orders", "id", 1, DateTimeOffset.UnixEpoch,
                AdminRedactedContent.Protected("state", "missing-key", "admin-inspection", 1, false, true, "Contact support"))
            : new("a", "orders", "id", 1, DateTimeOffset.UnixEpoch, "{}");
        using HttpClient http = MockHttpMessageHandler.CreateCapturingClient(_ => { }, HttpStatusCode.OK,
            JsonSerializer.Serialize(snapshot, JsonSerializerOptions.Web));
        var result = await new AdminClient(http).Streams.GetAggregateStateAtPositionAsync("a", "orders", "id", 1, TestContext.Current.CancellationToken);
        result.Value.ShouldBe(snapshot);
    }

    /// <summary>Alternate coordinator receipts preserve evidence without accepting domain data.</summary>
    [Theory]
    [InlineData(202, "indeterminate", AdminOutcome.EvidencePending)]
    [InlineData(422, "failed", AdminOutcome.Failed)]
    public async Task CoordinatorReceiptPreservesEvidence(int status, string state, AdminOutcome expected)
    {
        using HttpClient http = new(new MockHttpMessageHandler(request =>
        {
            string operation = request.Headers.GetValues(AdminAuditHeaders.IdempotencyKey).Single();
            HttpResponseMessage response = new((HttpStatusCode)status)
            {
                Content = JsonContent.Create(new AdminOperationResult(false, operation, "SENTINEL", "DLQ_INVALID_STATE") { AuditId = Id, State = state }),
            };
            response.Headers.Add(AdminAuditHeaders.AuditState, state);
            response.Headers.Add(AdminAuditHeaders.AuditId, Id);
            response.Headers.Add(AdminAuditHeaders.OperationId, operation);
            return response;
        })) { BaseAddress = new Uri("https://admin.test") };
        AdminClient client = new(http);
        CancellationToken ct = TestContext.Current.CancellationToken;
        if (status == 202)
        {
            var result = await client.Backups.SubmitAdmissionDecisionAsync("a", Id, RestoredBackupAdmissionState.Quarantined, ct);
            result.Outcome.ShouldBe(expected);
            result.Value.ShouldBeNull();
            result.AuditId.ShouldBe(Id);
        }
        else
        {
            var result = await client.Recovery.RetryDeadLettersAsync("a", ["item"], ct);
            result.Outcome.ShouldBe(expected);
            result.AuditId.ShouldBe(Id);
            JsonSerializer.Serialize(result).ShouldNotContain("SENTINEL");
        }
    }

    /// <summary>A pending admission is domain data, distinct from a generic coordinator receipt.</summary>
    [Fact]
    public async Task PendingAdmissionPreservesDomainValue()
    {
        RestoredBackupAdmissionResult pending = new(Id, RestoredBackupAdmissionState.Pending, "a", "orders", null, 1, 2,
            "manifest", 1, KeyReferencePolicy.NoKeyReference, null, null, "pending", CryptoShreddingNextAction.None,
            null, null, "operator", DateTimeOffset.UnixEpoch, false);
        using HttpClient http = new(new MockHttpMessageHandler(request =>
        {
            HttpResponseMessage response = new(HttpStatusCode.Accepted) { Content = JsonContent.Create(pending) };
            response.Headers.Add(AdminAuditHeaders.AuditState, "pending");
            response.Headers.Add(AdminAuditHeaders.AuditId, Id);
            response.Headers.Add(AdminAuditHeaders.OperationId, request.Headers.GetValues(AdminAuditHeaders.IdempotencyKey).Single());
            return response;
        })) { BaseAddress = new Uri("https://admin.test") };
        var result = await new AdminClient(http).Backups.SubmitAdmissionDecisionAsync("a", Id, RestoredBackupAdmissionState.Quarantined, TestContext.Current.CancellationToken);
        result.Outcome.ShouldBe(AdminOutcome.EvidencePending);
        result.Value.ShouldBe(pending);
    }

    /// <summary>Unauthorised extensions and non-JSON responses cannot masquerade as diagnostics.</summary>
    [Theory]
    [InlineData("text/plain", "key-invalidated", null)]
    [InlineData("application/json", "key-invalidated", "key-invalidated")]
    [InlineData("application/problem+json", "deferred-validation", "deferred-validation")]
    [InlineData("application/problem+json", "quarantined", "quarantined")]
    public async Task PreservesOnlyKnownReasons(string media, string reason, string? expected)
    {
        using HttpClient http = new(new MockHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = new StringContent(JsonSerializer.Serialize(new { reasonCode = reason, detail = "SENTINEL" }), Encoding.UTF8, media),
        })) { BaseAddress = new Uri("https://admin.test") };
        var result = await new AdminClient(http).Health.GetSystemHealthAsync(TestContext.Current.CancellationToken);
        result.Outcome.ShouldBe(AdminOutcome.Conflict);
        result.ReasonCode.ShouldBe(expected);
        JsonSerializer.Serialize(result).ShouldNotContain("SENTINEL");
    }

    /// <summary>Even an unknown-length response has a strict upper read bound.</summary>
    [Fact]
    public async Task OversizedStreamStopsAtBoundWithoutLosingStatus()
    {
        using CountedStream data = new();
        using HttpClient http = new(new MockHttpMessageHandler(_ =>
        {
            HttpResponseMessage response = new(HttpStatusCode.Forbidden) { Content = new StreamContent(data) };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/problem+json");
            response.Content.Headers.ContentLength = null;
            response.Headers.Add("X-Correlation-ID", Id);
            return response;
        })) { BaseAddress = new Uri("https://admin.test") };
        var result = await new AdminClient(http).Health.GetSystemHealthAsync(TestContext.Current.CancellationToken);
        result.Outcome.ShouldBe(AdminOutcome.Denied);
        result.CorrelationId.ShouldBe(Id);
        result.Fields.ShouldBeEmpty();
        data.BytesRead.ShouldBe(65_537);
    }

    private sealed class CountedStream : MemoryStream
    {
        internal CountedStream() : base(new byte[131072]) { }
        internal int BytesRead { get; private set; }
        public override bool CanSeek => false;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            int read = await base.ReadAsync(buffer, cancellationToken);
            BytesRead += read;
            return read;
        }
    }

    private static object? Sample(ParameterInfo p)
    {
        DateTimeOffset now = DateTimeOffset.UnixEpoch;
        return p.ParameterType.Name switch
        {
            "CancellationToken" => TestContext.Current.CancellationToken,
            "String" when p.Name is "role" or "newRole" => "TenantReader",
            "String" => "item",
            "Int64" => p.Name == "badSequence" ? 2L : 1L,
            "Int32" => 10,
            "Boolean" => true,
            "Nullable`1" => null,
            "DateTimeOffset" => now,
            "IReadOnlyList`1" when p.Name == "checkTypes" => new[] { ConsistencyCheckType.SequenceContinuity },
            "IReadOnlyList`1" => new[] { "item" },
            nameof(AdminAuditQueryFilter) => new AdminAuditQueryFilter("item"),
            nameof(SandboxCommandRequest) => new SandboxCommandRequest("item", "{}", null, null, null),
            nameof(StreamExportRequest) => new StreamExportRequest("item", "orders", "item"),
            nameof(CreateTenantRequest) => new CreateTenantRequest("item", "Item", null),
            nameof(RestoredBackupAdmissionState) => RestoredBackupAdmissionState.Quarantined,
            nameof(RestoredBackupAdmissionRequest) => new RestoredBackupAdmissionRequest(Id, "item", "orders", "item",
                1, 5, "manifest", now, now, 1, KeyReferencePolicy.NoKeyReference, null, null, null, "admin"),
            nameof(CryptoShreddingWorkflowRequest) => new CryptoShreddingWorkflowRequest(
                new(Id, "item", "orders", CryptoShreddingWorkflowScope.Aggregate, "item", null, null, KeyReferencePolicy.NoKeyReference, null),
                CryptoShreddingWorkflowState.Invalidated, "admin", null, now),
            _ => throw new InvalidOperationException(p.Name),
        };
    }
}
