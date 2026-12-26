extern alias eventstore;

using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Client.Tests.Projections;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Tests.TestUtilities;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

using NSubstitute;

using Shouldly;

using EventStoreProgram = eventstore::Program;
using EventStoreTenantValidator = Hexalith.EventStore.Authorization.ITenantValidator;

namespace Hexalith.EventStore.Server.Tests.Controllers;

/// <summary>
/// Proves physical tenant-scope cardinality on direct Gateway snapshot and snapshot-policy
/// mutation requests through the real MVC pipeline, authentication, filter, controller, and state store.
/// </summary>
public sealed class AdminStorageCommandGatewayScopeTests
{
    private const string TestIssuer = "https://gateway-storage-scope.example.test";
    private const string TestAudience = "hexalith-eventstore";

    /// <summary>
    /// Provides invalid body tenant-scope cardinality and malformed payload scenarios for each direct Gateway storage mutation.
    /// </summary>
    /// <returns>Operation name paired with scenario label and raw request body.</returns>
    public static IEnumerable<object[]> InvalidBodyScenarios()
    {
        foreach (string operation in new[] { "snapshot", "set", "delete" })
        {
            yield return [operation, "duplicate-identical", BuildBody(operation, """{"tenantId":"tenant-a","tenantId":"tenant-a",""")];
            yield return [operation, "duplicate-differing", BuildBody(operation, """{"tenantId":"tenant-a","tenantId":"tenant-b",""")];
            yield return [operation, "duplicate-case-identical", BuildBody(operation, """{"tenantId":"tenant-a","TenantId":"tenant-a",""")];
            yield return [operation, "duplicate-case-differing", BuildBody(operation, """{"tenantId":"tenant-b","TENANTID":"tenant-a",""")];
            yield return [operation, "duplicate-unicode-lower", BuildBody(operation, """{"tenantId":"tenant-a","\u0074enantId":"tenant-b",""")];
            yield return [operation, "duplicate-unicode-upper-identical", BuildBody(operation, """{"tenantId":"tenant-a","\u0054enantId":"tenant-a",""")];
            yield return [operation, "competing-tenant-alias-property", BuildBody(operation, """{"tenantId":"tenant-a","tenant":"tenant-b",""")];
            yield return [operation, "missing-tenant-property", BuildBody(operation, "{")];
            yield return [operation, "nested-only-tenant-property", BuildBody(operation, """{"meta":{"tenantId":"tenant-a"},""")];
            yield return [operation, "non-string-tenant-property", BuildBody(operation, """{"tenantId":123,""")];
            yield return [operation, "null-tenant-property", BuildBody(operation, """{"tenantId":null,""")];
            yield return [operation, "reserved-tenant", BuildBody(operation, """{"tenantId":"SYSTEM",""")];
            yield return [operation, "malformed-tenant", BuildBody(operation, """{"tenantId":" tenant-a",""")];
            yield return [operation, "cross-tenant", BuildBody(operation, """{"tenantId":"tenant-b",""")];
            yield return [operation, "empty-body", string.Empty];
            yield return [operation, "malformed-json", """{"tenantId":"tenant-a","""];
            yield return [operation, "array-root", """[{"tenantId":"tenant-a"}]"""];
        }
    }

    /// <summary>
    /// Provides competing tenant query parameter and header scenarios for each direct Gateway storage mutation.
    /// </summary>
    /// <returns>Operation name paired with scenario label, query string, optional header name, and optional header value.</returns>
    public static IEnumerable<object?[]> CompetingScopeScenarios()
    {
        foreach (string operation in new[] { "snapshot", "set", "delete" })
        {
            yield return [operation, "query-tenantId-same", "?tenantId=tenant-a", null, null];
            yield return [operation, "query-tenantId-different", "?tenantId=tenant-b", null, null];
            yield return [operation, "query-tenantId-case-variant", "?TenantId=tenant-b", null, null];
            yield return [operation, "query-tenantId-empty", "?tenantId=", null, null];
            yield return [operation, "query-tenantId-repeated", "?tenantId=tenant-a&tenantId=tenant-a", null, null];
            yield return [operation, "query-tenant-alias-same", "?tenant=tenant-a", null, null];
            yield return [operation, "query-tenant-alias-different", "?tenant=tenant-b", null, null];
            yield return [operation, "query-tenant-alias-case-variant", "?TENANT=tenant-b", null, null];
            yield return [operation, "header-tenant", string.Empty, "X-Hexalith-Tenant", "tenant-a"];
            yield return [operation, "header-platform-scope", string.Empty, "X-Hexalith-Scope", "platform:eventstore-admin"];
        }
    }

    /// <summary>
    /// Verifies that duplicate, escaped, missing, malformed, or unauthorized body tenant properties are rejected
    /// before validators, actors, or state-store operations run, leaving persisted state unchanged.
    /// </summary>
    /// <param name="operation">The direct Gateway storage mutation under test.</param>
    /// <param name="scenario">The negative scenario label.</param>
    /// <param name="rawJson">The raw JSON request body.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [MemberData(nameof(InvalidBodyScenarios))]
    public async Task DirectGatewayStorageMutation_InvalidBodyTenantCardinality_RejectsWithZeroProtectedWork(
        string operation,
        string scenario,
        string rawJson)
    {
        (WebApplicationFactory<EventStoreProgram> factory, HttpClient client, RecordingDaprClient state,
            IActorProxyFactory actorProxyFactory, IAggregateActor actor,
            EventStoreTenantValidator tenantValidator, IRbacValidator rbacValidator, string signingKey) = CreateHost();
        await using (factory)
        using (client)
        {
            SeedExistingPolicy(state, "tenant-a");
            byte[] beforeTenantPolicies = [.. state.ByteStoreValue(StorageIndexKeys.TenantSnapshotPolicies("tenant-a"))];
            byte[] beforeGlobalPolicies = [.. state.ByteStoreValue(StorageIndexKeys.GlobalSnapshotPolicies)];
            int byteReads = 0;
            state.BeforeReadByteState = _ => byteReads++;

            using HttpRequestMessage request = CreateMutationRequest(operation, rawJson, signingKey);
            using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

            await AssertBoundedForbiddenAsync(response, scenario, "tenant-a", "tenant-b", "SYSTEM", "orders", "OrderAggregate", "order-1");
            tenantValidator.ReceivedCalls().ShouldBeEmpty();
            rbacValidator.ReceivedCalls().ShouldBeEmpty();
            actorProxyFactory.ReceivedCalls().ShouldBeEmpty();
            actor.ReceivedCalls().ShouldBeEmpty();
            byteReads.ShouldBe(0);
            state.TrySaveByteOperations.ShouldBeEmpty();
            state.ByteStoreValue(StorageIndexKeys.TenantSnapshotPolicies("tenant-a")).ShouldBe(beforeTenantPolicies);
            state.ByteStoreValue(StorageIndexKeys.GlobalSnapshotPolicies).ShouldBe(beforeGlobalPolicies);
            state.ByteStoreContains(StorageIndexKeys.TenantSnapshotJobs("tenant-a")).ShouldBeFalse();
        }
    }

    /// <summary>
    /// Verifies that competing tenant query parameters or scope headers on direct Gateway storage mutations
    /// are rejected before validators, actors, or state-store operations run.
    /// </summary>
    /// <param name="operation">The direct Gateway storage mutation under test.</param>
    /// <param name="scenario">The negative scenario label.</param>
    /// <param name="query">The competing query string.</param>
    /// <param name="headerName">An optional competing header name.</param>
    /// <param name="headerValue">An optional competing header value.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [MemberData(nameof(CompetingScopeScenarios))]
    public async Task DirectGatewayStorageMutation_CompetingQueryOrHeaderScope_RejectsWithZeroProtectedWork(
        string operation,
        string scenario,
        string query,
        string? headerName,
        string? headerValue)
    {
        (WebApplicationFactory<EventStoreProgram> factory, HttpClient client, RecordingDaprClient state,
            IActorProxyFactory actorProxyFactory, IAggregateActor actor,
            EventStoreTenantValidator tenantValidator, IRbacValidator rbacValidator, string signingKey) = CreateHost();
        await using (factory)
        using (client)
        {
            SeedExistingPolicy(state, "tenant-a");
            byte[] beforeTenantPolicies = [.. state.ByteStoreValue(StorageIndexKeys.TenantSnapshotPolicies("tenant-a"))];
            byte[] beforeGlobalPolicies = [.. state.ByteStoreValue(StorageIndexKeys.GlobalSnapshotPolicies)];
            int byteReads = 0;
            state.BeforeReadByteState = _ => byteReads++;

            string validBody = BuildBody(operation, """{"tenantId":"tenant-a",""");
            using HttpRequestMessage request = CreateMutationRequest(operation, validBody, signingKey, query);
            if (headerName is not null)
            {
                request.Headers.Add(headerName, headerValue);
            }

            using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

            await AssertBoundedForbiddenAsync(response, scenario, "tenant-a", "tenant-b", "orders", "OrderAggregate", "order-1");
            tenantValidator.ReceivedCalls().ShouldBeEmpty();
            rbacValidator.ReceivedCalls().ShouldBeEmpty();
            actorProxyFactory.ReceivedCalls().ShouldBeEmpty();
            actor.ReceivedCalls().ShouldBeEmpty();
            byteReads.ShouldBe(0);
            state.TrySaveByteOperations.ShouldBeEmpty();
            state.ByteStoreValue(StorageIndexKeys.TenantSnapshotPolicies("tenant-a")).ShouldBe(beforeTenantPolicies);
            state.ByteStoreValue(StorageIndexKeys.GlobalSnapshotPolicies).ShouldBe(beforeGlobalPolicies);
            state.ByteStoreContains(StorageIndexKeys.TenantSnapshotJobs("tenant-a")).ShouldBeFalse();
        }
    }

    /// <summary>
    /// Verifies that a non-JSON content type is rejected before protected work runs.
    /// </summary>
    /// <param name="operation">The direct Gateway storage mutation under test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData("snapshot")]
    [InlineData("set")]
    [InlineData("delete")]
    public async Task DirectGatewayStorageMutation_NonJsonContentType_RejectsWithZeroProtectedWork(string operation)
    {
        (WebApplicationFactory<EventStoreProgram> factory, HttpClient client, RecordingDaprClient state,
            IActorProxyFactory actorProxyFactory, IAggregateActor actor,
            EventStoreTenantValidator tenantValidator, IRbacValidator rbacValidator, string signingKey) = CreateHost();
        await using (factory)
        using (client)
        {
            string body = BuildBody(operation, """{"tenantId":"tenant-a",""");
            using HttpRequestMessage request = CreateMutationRequest(operation, body, signingKey, mediaType: "text/plain");
            using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

            response.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
            tenantValidator.ReceivedCalls().ShouldBeEmpty();
            rbacValidator.ReceivedCalls().ShouldBeEmpty();
            actorProxyFactory.ReceivedCalls().ShouldBeEmpty();
            actor.ReceivedCalls().ShouldBeEmpty();
            state.TrySaveByteOperations.ShouldBeEmpty();
        }
    }

    /// <summary>
    /// Verifies that a non-UTF-8 JSON body (such as UTF-16 with duplicate tenant properties) fails closed
    /// with zero protected work.
    /// </summary>
    /// <param name="operation">The direct Gateway storage mutation under test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData("snapshot")]
    [InlineData("set")]
    [InlineData("delete")]
    public async Task DirectGatewayStorageMutation_NonUtf8JsonCharset_RejectsWithZeroProtectedWork(string operation)
    {
        (WebApplicationFactory<EventStoreProgram> factory, HttpClient client, RecordingDaprClient state,
            IActorProxyFactory actorProxyFactory, IAggregateActor actor,
            EventStoreTenantValidator tenantValidator, IRbacValidator rbacValidator, string signingKey) = CreateHost();
        await using (factory)
        using (client)
        {
            string duplicateBody = BuildBody(operation, """{"tenantId":"tenant-b","TenantId":"tenant-a",""");
            using HttpRequestMessage request = CreateMutationRequest(operation, duplicateBody, signingKey, encoding: Encoding.Unicode);
            using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

            await AssertBoundedForbiddenAsync(response, "utf16-duplicate", "tenant-a", "tenant-b", "orders", "OrderAggregate", "order-1");
            tenantValidator.ReceivedCalls().ShouldBeEmpty();
            rbacValidator.ReceivedCalls().ShouldBeEmpty();
            actorProxyFactory.ReceivedCalls().ShouldBeEmpty();
            actor.ReceivedCalls().ShouldBeEmpty();
            state.TrySaveByteOperations.ShouldBeEmpty();
        }
    }

    /// <summary>
    /// Verifies that a valid single-tenant manual snapshot mutation succeeds with canonical tenant scope,
    /// ignores nested non-root properties, invokes the aggregate actor, and persists snapshot job evidence.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task DirectGatewayCreateSnapshot_ValidSingleTenantControl_SucceedsAndPersistsCanonicalJobEvidence()
    {
        (WebApplicationFactory<EventStoreProgram> factory, HttpClient client, RecordingDaprClient state,
            IActorProxyFactory actorProxyFactory, IAggregateActor actor,
            EventStoreTenantValidator tenantValidator, IRbacValidator rbacValidator, string signingKey) = CreateHost();
        await using (factory)
        using (client)
        {
            const string body = """{"tenantId":"Tenant-A","domain":"orders","aggregateId":"order-1","meta":{"tenantId":"nested-ignored"}}""";
            using HttpRequestMessage request = CreateMutationRequest("snapshot", body, signingKey);
            using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            AdminOperationResult? result = await response.Content.ReadFromJsonAsync<AdminOperationResult>(TestContext.Current.CancellationToken);
            result.ShouldNotBeNull();
            result.Success.ShouldBeTrue();

            _ = await tenantValidator.Received(1).ValidateAsync(Arg.Any<ClaimsPrincipal>(), "tenant-a", Arg.Any<CancellationToken>(), "order-1");
            _ = await rbacValidator.Received(1).ValidateAsync(Arg.Any<ClaimsPrincipal>(), "tenant-a", "orders", "command:replay", "command", Arg.Any<CancellationToken>(), "order-1");
            _ = actorProxyFactory.Received(1).CreateActorProxy<IAggregateActor>(new ActorId("tenant-a:orders:order-1"), "AggregateActor");
            _ = await actor.Received(1).CreateManualSnapshotAsync(null);

            state.ByteStoreContains(StorageIndexKeys.TenantSnapshotJobs("tenant-a")).ShouldBeTrue();
            state.ByteStoreContains(StorageIndexKeys.GlobalSnapshotJobs).ShouldBeTrue();
            ScopedStorageIndex<SnapshotJob> tenantJobs = JsonSerializer.Deserialize<ScopedStorageIndex<SnapshotJob>>(
                state.ByteStoreValue(StorageIndexKeys.TenantSnapshotJobs("tenant-a")),
                JsonSerializerOptions.Web)!;
            tenantJobs.ScopeKind.ShouldBe(StorageIndexKeys.TenantScopeKind);
            tenantJobs.ScopeTenantId.ShouldBe("tenant-a");
            SnapshotJob job = tenantJobs.Items.ShouldHaveSingleItem();
            job.TenantId.ShouldBe("tenant-a");
            job.Domain.ShouldBe("orders");
            job.AggregateId.ShouldBe("order-1");
            job.Status.ShouldBe(SnapshotJobStatus.Done);
        }
    }

    /// <summary>
    /// Verifies that valid single-tenant snapshot-policy set and delete mutations succeed with canonical tenant scope
    /// and persist the expected policy state-store end-state.
    /// </summary>
    /// <param name="escapedPropertyName">Whether to send a single valid JSON Unicode-escaped <c>tenantId</c> property name.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DirectGatewaySnapshotPolicy_ValidSingleTenantControls_PersistAndDeleteCanonicalPolicyState(bool escapedPropertyName)
    {
        (WebApplicationFactory<EventStoreProgram> factory, HttpClient client, RecordingDaprClient state,
            _, _, EventStoreTenantValidator tenantValidator, IRbacValidator rbacValidator, string signingKey) = CreateHost();
        await using (factory)
        using (client)
        {
            string propertyName = escapedPropertyName ? """\u0074enantId""" : "tenantId";
            string setBody = $$"""{"{{propertyName}}":"Tenant-A","domain":"orders","aggregateType":"OrderAggregate","intervalEvents":25}""";
            using HttpRequestMessage setRequest = CreateMutationRequest("set", setBody, signingKey);
            using HttpResponseMessage setResponse = await client.SendAsync(setRequest, TestContext.Current.CancellationToken);

            setResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
            AdminOperationResult? setResult = await setResponse.Content.ReadFromJsonAsync<AdminOperationResult>(TestContext.Current.CancellationToken);
            setResult.ShouldNotBeNull();
            setResult.Success.ShouldBeTrue();

            _ = await tenantValidator.Received(1).ValidateAsync(Arg.Any<ClaimsPrincipal>(), "tenant-a", Arg.Any<CancellationToken>(), "OrderAggregate");
            _ = await rbacValidator.Received(1).ValidateAsync(Arg.Any<ClaimsPrincipal>(), "tenant-a", "orders", "snapshot:policy", "admin", Arg.Any<CancellationToken>(), "OrderAggregate");

            ScopedStorageIndex<SnapshotPolicy> persistedAfterSet = JsonSerializer.Deserialize<ScopedStorageIndex<SnapshotPolicy>>(
                state.ByteStoreValue(StorageIndexKeys.TenantSnapshotPolicies("tenant-a")),
                JsonSerializerOptions.Web)!;
            persistedAfterSet.ScopeKind.ShouldBe(StorageIndexKeys.TenantScopeKind);
            persistedAfterSet.ScopeTenantId.ShouldBe("tenant-a");
            SnapshotPolicy savedPolicy = persistedAfterSet.Items.ShouldHaveSingleItem();
            savedPolicy.TenantId.ShouldBe("tenant-a");
            savedPolicy.Domain.ShouldBe("orders");
            savedPolicy.AggregateType.ShouldBe("OrderAggregate");
            savedPolicy.IntervalEvents.ShouldBe(25);

            string deleteBody = $$"""{"{{propertyName}}":"Tenant-A","domain":"orders","aggregateType":"OrderAggregate"}""";
            using HttpRequestMessage deleteRequest = CreateMutationRequest("delete", deleteBody, signingKey);
            using HttpResponseMessage deleteResponse = await client.SendAsync(deleteRequest, TestContext.Current.CancellationToken);

            deleteResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
            AdminOperationResult? deleteResult = await deleteResponse.Content.ReadFromJsonAsync<AdminOperationResult>(TestContext.Current.CancellationToken);
            deleteResult.ShouldNotBeNull();
            deleteResult.Success.ShouldBeTrue();

            ScopedStorageIndex<SnapshotPolicy> persistedTenantAfterDelete = JsonSerializer.Deserialize<ScopedStorageIndex<SnapshotPolicy>>(
                state.ByteStoreValue(StorageIndexKeys.TenantSnapshotPolicies("tenant-a")),
                JsonSerializerOptions.Web)!;
            ScopedStorageIndex<SnapshotPolicy> persistedGlobalAfterDelete = JsonSerializer.Deserialize<ScopedStorageIndex<SnapshotPolicy>>(
                state.ByteStoreValue(StorageIndexKeys.GlobalSnapshotPolicies),
                JsonSerializerOptions.Web)!;
            persistedTenantAfterDelete.Items.ShouldBeEmpty();
            persistedGlobalAfterDelete.Items.ShouldBeEmpty();
        }
    }

    private static string BuildBody(string operation, string prefix)
        => operation switch
        {
            "snapshot" => prefix + "\"domain\":\"orders\",\"aggregateId\":\"order-1\"}",
            "set" => prefix + "\"domain\":\"orders\",\"aggregateType\":\"OrderAggregate\",\"intervalEvents\":100}",
            _ => prefix + "\"domain\":\"orders\",\"aggregateType\":\"OrderAggregate\"}",
        };

    private static HttpRequestMessage CreateMutationRequest(
        string operation,
        string body,
        string signingKey,
        string query = "",
        string mediaType = "application/json",
        Encoding? encoding = null)
    {
        (HttpMethod method, string path) = operation switch
        {
            "snapshot" => (HttpMethod.Post, "/api/v1/admin/storage/snapshot"),
            "set" => (HttpMethod.Put, "/api/v1/admin/storage/snapshot-policy"),
            _ => (HttpMethod.Delete, "/api/v1/admin/storage/snapshot-policy"),
        };

        var request = new HttpRequestMessage(method, path + query)
        {
            Content = new StringContent(body, encoding ?? Encoding.UTF8, mediaType),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateOperatorToken(signingKey));
        return request;
    }

    private static string CreateOperatorToken(string signingKey)
    {
        var token = new JwtSecurityToken(
            TestIssuer,
            TestAudience,
            [
                new Claim("sub", "operator-1"),
                new Claim("eventstore:tenant", "TENANT-A"),
                new Claim("eventstore:permission", "command:replay"),
            ],
            notBefore: DateTime.UtcNow.AddMinutes(-1),
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static void SeedExistingPolicy(RecordingDaprClient state, string tenantId)
    {
        List<SnapshotPolicy> policies =
        [
            new SnapshotPolicy(tenantId, "orders", "OrderAggregate", 50, DateTimeOffset.UtcNow),
        ];
        state.SeedByteStore(
            StorageIndexKeys.TenantSnapshotPolicies(tenantId),
            JsonSerializer.SerializeToUtf8Bytes(ScopedStorageIndex<SnapshotPolicy>.ForTenant(tenantId, policies), JsonSerializerOptions.Web));
        state.SeedByteStore(
            StorageIndexKeys.GlobalSnapshotPolicies,
            JsonSerializer.SerializeToUtf8Bytes(ScopedStorageIndex<SnapshotPolicy>.Global(policies), JsonSerializerOptions.Web));
    }

    private static async Task AssertBoundedForbiddenAsync(
        HttpResponseMessage response,
        string scenario,
        params string[] protectedValues)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, scenario);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json", scenario);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.Length.ShouldBeLessThan(512, scenario);
        foreach (string value in protectedValues)
        {
            body.ShouldNotContain(value, Case.Insensitive, scenario);
        }

        string correlation = response.Headers.GetValues("X-Correlation-ID").ShouldHaveSingleItem();
        CorrelationIdGrammar.IsValid(correlation).ShouldBeTrue(scenario);
        using JsonDocument document = JsonDocument.Parse(body);
        document.RootElement.GetProperty("correlationId").GetString().ShouldBe(correlation, scenario);
        document.RootElement.TryGetProperty("instance", out _).ShouldBeFalse(scenario);
    }

    private static (
        WebApplicationFactory<EventStoreProgram> Factory,
        HttpClient Client,
        RecordingDaprClient State,
        IActorProxyFactory ActorProxyFactory,
        IAggregateActor Actor,
        EventStoreTenantValidator TenantValidator,
        IRbacValidator RbacValidator,
        string SigningKey) CreateHost()
    {
        string signingKey = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        string channelToken = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var state = new RecordingDaprClient { PersistTypedState = true, TrySaveResult = true };

        IAggregateActor actor = Substitute.For<IAggregateActor>();
        _ = actor.CreateManualSnapshotAsync(Arg.Any<string?>())
            .Returns(new ManualSnapshotResult(ManualSnapshotOutcome.Created, 12, "tenant-a:orders:order-1:snapshot", null, null));

        IActorProxyFactory actorProxyFactory = Substitute.For<IActorProxyFactory>();
        _ = actorProxyFactory.CreateActorProxy<IAggregateActor>(Arg.Any<ActorId>(), "AggregateActor")
            .Returns(actor);

        EventStoreTenantValidator tenantValidator = Substitute.For<EventStoreTenantValidator>();
        _ = tenantValidator.ValidateAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<string?>())
            .Returns(TenantValidationResult.Allowed);

        IRbacValidator rbacValidator = Substitute.For<IRbacValidator>();
        _ = rbacValidator.ValidateAsync(
                Arg.Any<ClaimsPrincipal>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<string?>())
            .Returns(RbacValidationResult.Allowed);

        WebApplicationFactory<EventStoreProgram> factory = new WebApplicationFactory<EventStoreProgram>()
            .WithWebHostBuilder(builder =>
            {
                _ = builder.UseEnvironment(Environments.Development);
                _ = builder.ConfigureLogging(logging => logging.ClearProviders());
                _ = builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Authentication:JwtBearer:Issuer"] = TestIssuer,
                        ["Authentication:JwtBearer:Audience"] = TestAudience,
                        ["Authentication:JwtBearer:SigningKey"] = signingKey,
                        ["Authentication:JwtBearer:RequireHttpsMetadata"] = "false",
                        ["Authentication:JwtBearer:AllowInsecureSymmetricKey"] = "true",
                        [DaprAppChannelToken.ConfigurationKey] = channelToken,
                    }));
                _ = builder.ConfigureTestServices(services =>
                {
                    WebApplicationFactoryServiceOverrides.RemoveAdminOperationalIndexHostedService(services);
                    services.RemoveAll<DaprClient>();
                    _ = services.AddSingleton<DaprClient>(state);
                    services.RemoveAll<IActorProxyFactory>();
                    _ = services.AddSingleton(actorProxyFactory);
                    services.RemoveAll<EventStoreTenantValidator>();
                    _ = services.AddSingleton(tenantValidator);
                    services.RemoveAll<IRbacValidator>();
                    _ = services.AddSingleton(rbacValidator);
                });
            });

        HttpClient client = factory.CreateClient();
        return (factory, client, state, actorProxyFactory, actor, tenantValidator, rbacValidator, signingKey);
    }
}
