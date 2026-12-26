using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Admin.Server.Authorization;
using Hexalith.EventStore.Admin.Server.Configuration;
using Hexalith.EventStore.Admin.Server.Controllers;
using Hexalith.EventStore.Admin.Server.Services;
using Hexalith.EventStore.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.Indexes;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.Services;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Indexes;

/// <summary>
/// End-to-end Story 5.15 verification exercising real Admin HTTP endpoints, authorization filter,
/// DaprStorageQueryService, DaprStreamActivityTracker, DaprSnapshotPolicyRepository, and AdminStorageIndexRebuilder
/// over a shared persisted DAPR state store for two tenants including literal <c>all</c>.
/// </summary>
public sealed class AdminStorageIndexIsolationEndToEndTests : IAsyncDisposable
{
    private const string StoreName = "statestore";
    private static readonly DateTimeOffset BaseTime = DateTimeOffset.Parse("2026-12-26T12:00:00Z", CultureInfo.InvariantCulture);

    private readonly byte[] _ephemeralKeyMaterial = RandomNumberGenerator.GetBytes(32);

    private readonly Dictionary<string, (byte[] Bytes, string ETag)> _state = new(StringComparer.Ordinal);
    private readonly HashSet<string> _readKeys = new(StringComparer.Ordinal);
    private readonly Dictionary<string, AggregateStreamMetadata> _actorMetadata = new(StringComparer.Ordinal);
    private readonly DaprClient _daprClient = Substitute.For<DaprClient>();
    private readonly IActorProxyFactory _actorProxyFactory = Substitute.For<IActorProxyFactory>();
    private readonly WebApplication _app;
    private readonly HttpClient _client;
    private int _revision;
    private Func<string, bool>? _failSavePredicate;

    public AdminStorageIndexIsolationEndToEndTests()
    {
        WireSharedStateStore();
        _ = _actorProxyFactory.CreateActorProxy<IAggregateActor>(Arg.Any<ActorId>(), "AggregateActor")
            .Returns(call =>
            {
                string actorId = call.ArgAt<ActorId>(0).GetId();
                IAggregateActor actor = Substitute.For<IAggregateActor>();
                _ = actor.GetStreamMetadataAsync().Returns(_ =>
                    _actorMetadata.TryGetValue(actorId, out AggregateStreamMetadata metadata)
                        ? metadata
                        : new AggregateStreamMetadata(false, 0));
                return actor;
            });

        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        _ = builder.Services.AddEventStoreHttpHostSecurity();
        _ = builder.Services.AddAdminApi(builder.Configuration);
        _ = builder.Services.AddHttpContextAccessor();
        _ = builder.Services.AddScoped<IAdminAuthContext, HttpContextAdminAuthContext>();
        _ = builder.Services.Configure<AdminServerOptions>(opts => opts.StateStoreName = StoreName);
        _ = builder.Services.AddSingleton(_daprClient);
        _ = builder.Services.AddSingleton(_ => Substitute.For<IHttpClientFactory>());
        _ = builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = "hexalith-test",
                    ValidateAudience = true,
                    ValidAudience = "hexalith-eventstore",
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(_ephemeralKeyMaterial),
                    ValidateLifetime = true,
                };
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = HumanClaimsNormalization.OnHumanTokenValidatedAsync,
                };
            });
        _ = builder.Services.AddControllers()
            .ConfigureApplicationPartManager(manager =>
            {
                manager.ApplicationParts.Clear();
                manager.ApplicationParts.Add(new AssemblyPart(typeof(AdminStorageController).Assembly));
            });
        _ = builder.WebHost.UseTestServer();

        _app = builder.Build();
        _ = _app.UseRouting();
        _ = _app.UseAuthentication();
        _ = _app.UseEventStoreHttpHostSecurity();
        _ = _app.UseAuthorization();
        _ = _app.MapControllers();
        _app.StartAsync().GetAwaiter().GetResult();
        _client = _app.GetTestClient();
    }

    [Fact]
    public async Task EndToEnd_TwoTenantsIncludingAll_ScopedAndGlobalReadsAndPersistedStateMatchWithoutDoubleCounting()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        DaprStreamActivityTracker tracker = CreateTracker();
        DaprSnapshotPolicyRepository policyRepo = CreatePolicyRepository();

        // Seed poisoned legacy ":all" buckets BEFORE live versioned writes to prove complete containment.
        SeedPoisonedLegacyBuckets();

        // Missing versioned data BEFORE any versioned writes -> truthful missing/unavailable contracts!
        using (HttpResponseMessage missingOverview = await SendTenantRequestAsync("/api/v1/admin/storage/overview?tenantId=all", "all", ct))
        {
            missingOverview.StatusCode.ShouldBe(HttpStatusCode.OK);
            StorageOverview overview = (await missingOverview.Content.ReadFromJsonAsync<StorageOverview>(ct))!;
            overview.IndexStatus.ShouldBe(StorageIndexStatus.MissingWriter);
            overview.TotalEventCount.ShouldBe(0);
            overview.TotalStreamCount.ShouldBeNull();
        }

        using (HttpResponseMessage missingHot = await SendTenantRequestAsync("/api/v1/admin/storage/hot-streams?tenantId=all", "all", ct))
        {
            missingHot.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await missingHot.Content.ReadFromJsonAsync<List<StreamStorageInfo>>(ct))!.ShouldBeEmpty();
        }

        using (HttpResponseMessage missingPolicies = await SendTenantRequestAsync("/api/v1/admin/storage/snapshot-policies?tenantId=all", "all", ct))
        {
            missingPolicies.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        }

        using (HttpResponseMessage missingCompaction = await SendTenantRequestAsync("/api/v1/admin/storage/compaction-jobs?tenantId=all", "all", ct))
        {
            missingCompaction.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        }

        // Seed two tenants including literal "all" via real EventStore writers.
        await TrackCommittedAsync(tracker, "ALL", "orders", "all-stream-1", 4, ct);
        await TrackCommittedAsync(tracker, "all", "orders", "all-stream-2", 6, ct);
        await TrackCommittedAsync(tracker, "tenant-a", "orders", "a-stream-1", 15, ct);
        (await policyRepo.SetPolicyAsync(new SnapshotPolicySetRequest("ALL", "orders", "OrderAggregate", 25), ct)).Success.ShouldBeTrue();
        (await policyRepo.SetPolicyAsync(new SnapshotPolicySetRequest("tenant-a", "orders", "OrderAggregate", 100), ct)).Success.ShouldBeTrue();

        // Verify persisted state keys are strictly disjoint and legacy ":all" keys remain untouched.
        _state.ContainsKey(StorageIndexKeys.TenantVerifiedStorageScope("all")).ShouldBeTrue();
        _state.ContainsKey(StorageIndexKeys.TenantVerifiedStorageScope("tenant-a")).ShouldBeTrue();
        _state.ContainsKey(StorageIndexKeys.GlobalVerifiedStorageScope).ShouldBeTrue();
        _state.ContainsKey(StorageIndexKeys.TenantSnapshotPolicies("all")).ShouldBeTrue();
        _state.ContainsKey(StorageIndexKeys.TenantSnapshotPolicies("tenant-a")).ShouldBeTrue();
        _state.ContainsKey(StorageIndexKeys.GlobalSnapshotPolicies).ShouldBeTrue();
        Read<StorageOverview>("admin:storage-overview:all")!.TotalEventCount.ShouldBe(99999);

        // Issue scoped HTTP requests for literal tenant "all" (and mixed-case "ALL").
        StorageOverview allOverview = await GetJsonAsync<StorageOverview>(
            await SendTenantRequestAsync("/api/v1/admin/storage/overview?tenantId=ALL", "all", ct), ct);
        allOverview.IndexStatus.ShouldBe(StorageIndexStatus.Populated);
        allOverview.TotalEventCount.ShouldBe(10);
        allOverview.TotalStreamCount.ShouldBe(2);
        allOverview.TenantBreakdown.ShouldHaveSingleItem().ShouldBe(new TenantStorageInfo("all", 10, null, null));

        List<StreamStorageInfo> allHot = await GetJsonAsync<List<StreamStorageInfo>>(
            await SendTenantRequestAsync("/api/v1/admin/storage/hot-streams?tenantId=all&count=10", "all", ct), ct);
        allHot.Select(s => (s.TenantId, s.AggregateId, s.EventCount)).ShouldBe([("all", "all-stream-2", 6L), ("all", "all-stream-1", 4L)]);

        List<SnapshotPolicy> allPolicies = await GetJsonAsync<List<SnapshotPolicy>>(
            await SendTenantRequestAsync("/api/v1/admin/storage/snapshot-policies?tenantId=all", "all", ct), ct);
        allPolicies.ShouldHaveSingleItem().IntervalEvents.ShouldBe(25);
        allPolicies[0].TenantId.ShouldBe("all");

        // Issue scoped HTTP requests for "tenant-a".
        StorageOverview tenantAOverview = await GetJsonAsync<StorageOverview>(
            await SendTenantRequestAsync("/api/v1/admin/storage/overview?tenantId=tenant-a", "tenant-a", ct), ct);
        tenantAOverview.TotalEventCount.ShouldBe(15);
        tenantAOverview.TotalStreamCount.ShouldBe(1);
        tenantAOverview.TenantBreakdown.ShouldHaveSingleItem().TenantId.ShouldBe("tenant-a");

        List<SnapshotPolicy> tenantAPolicies = await GetJsonAsync<List<SnapshotPolicy>>(
            await SendTenantRequestAsync("/api/v1/admin/storage/snapshot-policies?tenantId=tenant-a", "tenant-a", ct), ct);
        tenantAPolicies.ShouldHaveSingleItem().IntervalEvents.ShouldBe(100);

        // Issue authorized global HTTP requests (explicit platform:eventstore-admin scope).
        StorageOverview globalOverview = await GetJsonAsync<StorageOverview>(
            await SendGlobalRequestAsync("/api/v1/admin/storage/overview", ct), ct);
        globalOverview.TotalEventCount.ShouldBe(25); // 10 + 15, zero double counting!
        globalOverview.TotalStreamCount.ShouldBe(3);
        globalOverview.TenantBreakdown.Select(t => (t.TenantId, t.EventCount)).ShouldBe([("all", 10L), ("tenant-a", 15L)]);

        List<StreamStorageInfo> globalHot = await GetJsonAsync<List<StreamStorageInfo>>(
            await SendGlobalRequestAsync("/api/v1/admin/storage/hot-streams?count=10", ct), ct);
        globalHot.Select(s => (s.TenantId, s.AggregateId, s.EventCount))
            .ShouldBe([("tenant-a", "a-stream-1", 15L), ("all", "all-stream-2", 6L), ("all", "all-stream-1", 4L)]);

        List<SnapshotPolicy> globalPolicies = await GetJsonAsync<List<SnapshotPolicy>>(
            await SendGlobalRequestAsync("/api/v1/admin/storage/snapshot-policies", ct), ct);
        globalPolicies.Select(p => (p.TenantId, p.IntervalEvents)).ShouldBe([("all", 25), ("tenant-a", 100)]);

        // Compaction jobs remain unavailable (503) for both scoped and global because no authoritative writer exists.
        using (HttpResponseMessage globalCompaction = await SendGlobalRequestAsync("/api/v1/admin/storage/compaction-jobs", ct))
        {
            globalCompaction.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        }

        // Now simulate missing versioned scopes + interrupted migration + resume via AdminStorageIndexRebuilder!
        _ = _state.Remove(StorageIndexKeys.TenantVerifiedStorageScope("all"));
        _ = _state.Remove(StorageIndexKeys.TenantVerifiedStorageScope("tenant-a"));
        _ = _state.Remove(StorageIndexKeys.GlobalVerifiedStorageScope);

        _failSavePredicate = key => key == StorageIndexKeys.TenantVerifiedStorageScope("tenant-a");
        AdminStorageIndexRebuilder rebuilder = CreateRebuilder();
        var rebuildRequest = new StorageIndexRebuildRequest(["all", "tenant-a"]);
        _ = await Should.ThrowAsync<IOException>(() => rebuilder.RebuildAsync(rebuildRequest, ct));

        // During interruption, global overview withholds unverifiable data (MissingWriter), while already-committed "all" is valid.
        StorageOverview interruptedGlobal = await GetJsonAsync<StorageOverview>(
            await SendGlobalRequestAsync("/api/v1/admin/storage/overview", ct), ct);
        interruptedGlobal.IndexStatus.ShouldBe(StorageIndexStatus.MissingWriter);
        interruptedGlobal.TotalEventCount.ShouldBe(0);

        // Resume migration and verify exact per-tenant counts and global union without double counting!
        _failSavePredicate = null;
        StorageIndexRebuildResult resumed = await rebuilder.RebuildAsync(rebuildRequest, ct);
        resumed.ResumedFromCheckpoint.ShouldBeTrue();
        resumed.Completed.ShouldBeTrue();

        StorageOverview afterResumeAll = await GetJsonAsync<StorageOverview>(
            await SendTenantRequestAsync("/api/v1/admin/storage/overview?tenantId=all", "all", ct), ct);
        afterResumeAll.TotalEventCount.ShouldBe(10);
        afterResumeAll.TotalStreamCount.ShouldBe(2);

        StorageOverview afterResumeGlobal = await GetJsonAsync<StorageOverview>(
            await SendGlobalRequestAsync("/api/v1/admin/storage/overview", ct), ct);
        afterResumeGlobal.TotalEventCount.ShouldBe(25);
        afterResumeGlobal.TotalStreamCount.ShouldBe(3);
        afterResumeGlobal.TenantBreakdown.Select(t => (t.TenantId, t.EventCount)).ShouldBe([("all", 10L), ("tenant-a", 15L)]);

        // Poisoned versioned tenant "all" bucket (foreign tenant row) is rejected fail-closed!
        Seed(StorageIndexKeys.TenantVerifiedStorageScope("all"), new VerifiedStreamStorageScope(
            new StorageOverview(99, null, [new TenantStorageInfo("tenant-a", 99, null, null)], 1, StorageIndexStatus.Populated),
            [new StreamStorageInfo("tenant-a", "orders", "leaked", "OrdersAggregate", 99, null, false, null)])
        {
            ScopeKind = StorageIndexKeys.TenantScopeKind,
            ScopeTenantId = "all",
        });
        StorageOverview poisonedOverview = await GetJsonAsync<StorageOverview>(
            await SendTenantRequestAsync("/api/v1/admin/storage/overview?tenantId=all", "all", ct), ct);
        poisonedOverview.IndexStatus.ShouldBe(StorageIndexStatus.Unavailable);
        poisonedOverview.TotalEventCount.ShouldBe(0);
        poisonedOverview.TenantBreakdown.ShouldBeEmpty();

        using (HttpResponseMessage poisonedHot = await SendTenantRequestAsync("/api/v1/admin/storage/hot-streams?tenantId=all", "all", ct))
        {
            poisonedHot.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        }

        // Legacy ambiguous keys were never read during the entire test!
        _readKeys.ShouldNotContain("admin:storage-overview:all");
        _readKeys.ShouldNotContain("admin:storage-hot-streams:all");
        _readKeys.ShouldNotContain("admin:storage-stream-count:all");
        _readKeys.ShouldNotContain(StreamActivityIndexKeys.VerifiedStorageScope("all"));
        _readKeys.ShouldNotContain("admin:storage-snapshot-policies:all");
        _readKeys.ShouldNotContain("admin:storage-compaction-jobs:all");
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync().ConfigureAwait(false);
    }

    private async Task TrackCommittedAsync(
        DaprStreamActivityTracker tracker,
        string tenantId,
        string domain,
        string aggregateId,
        long sequence,
        CancellationToken ct)
    {
        var identity = new AggregateIdentity(tenantId, domain, aggregateId);
        _actorMetadata[identity.ActorId] = new AggregateStreamMetadata(true, sequence);
        await tracker.TrackCommittedAsync(identity, sequence, sequence, BaseTime.AddMinutes(sequence), ct);
    }

    private void SeedPoisonedLegacyBuckets()
    {
        var poisonedOverview = new StorageOverview(99999, null, [new TenantStorageInfo("poison", 99999, null, null)], 999);
        List<StreamStorageInfo> poisonedHot = [new("poison", "orders", "poison-stream", "OrdersAggregate", 99999, null, false, null)];
        Seed("admin:storage-overview:all", poisonedOverview);
        Seed("admin:storage-hot-streams:all", poisonedHot);
        Seed("admin:storage-stream-count:all", 999L);
        Seed(StreamActivityIndexKeys.VerifiedStorageScope("all"), new VerifiedStreamStorageScope(poisonedOverview, poisonedHot));
        Seed("admin:storage-snapshot-policies:all", new List<SnapshotPolicy> { new("poison", "orders", "PoisonAggregate", 999, BaseTime) });
        Seed("admin:storage-compaction-jobs:all", new List<CompactionJob> { new("op-poison", "poison", null, CompactionJobStatus.Completed, BaseTime, BaseTime, 999, null, null) });
    }

    private async Task<HttpResponseMessage> SendTenantRequestAsync(string path, string tenantGrant, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken(
            new Claim("sub", "tenant-admin"),
            new Claim(AdminClaimTypes.Tenant, tenantGrant),
            new Claim("eventstore:permission", AdminPlatformScopeCatalog.ReadPermission)));
        return await _client.SendAsync(request, ct);
    }

    private async Task<HttpResponseMessage> SendGlobalRequestAsync(string path, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken(
            new Claim("sub", "global-admin"),
            new Claim("global_admin", "true", ClaimValueTypes.Boolean),
            new Claim("eventstore:permission", AdminPlatformScopeCatalog.ReadPermission)));
        request.Headers.Add("X-Hexalith-Scope", AdminPlatformScopeCatalog.Namespace);
        return await _client.SendAsync(request, ct);
    }

    private static async Task<T> GetJsonAsync<T>(HttpResponseMessage response, CancellationToken ct)
        where T : class
    {
        using (response)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            return (await response.Content.ReadFromJsonAsync<T>(ct)).ShouldNotBeNull();
        }
    }

    private string CreateToken(params Claim[] claims)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = "hexalith-test",
            Audience = "hexalith-eventstore",
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddMinutes(30),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(_ephemeralKeyMaterial),
                SecurityAlgorithms.HmacSha256Signature),
        };
        var handler = new JwtSecurityTokenHandler();
        return handler.WriteToken(handler.CreateToken(descriptor));
    }

    private DaprStreamActivityTracker CreateTracker()
        => new(_daprClient, Options.Create(new CommandStatusOptions { StateStoreName = StoreName }), NullLogger<DaprStreamActivityTracker>.Instance);

    private DaprSnapshotPolicyRepository CreatePolicyRepository()
        => new(_daprClient, Options.Create(new CommandStatusOptions { StateStoreName = StoreName }), NullLogger<DaprSnapshotPolicyRepository>.Instance);

    private AdminStorageIndexRebuilder CreateRebuilder()
        => new(_daprClient, Options.Create(new CommandStatusOptions { StateStoreName = StoreName }), NullLogger<AdminStorageIndexRebuilder>.Instance, _actorProxyFactory);

    private void Seed<T>(string key, T value)
        => _state[key] = (JsonSerializer.SerializeToUtf8Bytes(value), (++_revision).ToString(CultureInfo.InvariantCulture));

    private T? Read<T>(string key)
        => _state.TryGetValue(key, out var entry) ? JsonSerializer.Deserialize<T>(entry.Bytes) : default;

    private void WireSharedStateStore()
    {
        WireGet<long?>();
        WireGet<List<StreamSummary>>();
        WireGet<VerifiedStreamStorageScope>();
        WireGet<StreamStorageInfo>();
        WireGet<ScopedStorageIndex<SnapshotPolicy>>();
        WireGet<ScopedStorageIndex<CompactionJob>>();
        WireGet<ScopedStorageIndex<SnapshotJob>>();
        WireGet<List<SnapshotPolicy>>();
        WireGet<List<SnapshotJob>>();
        WireGet<StorageIndexRebuildCheckpoint>();

        WireGetETag<long?>();
        WireGetETag<List<StreamSummary>>();
        WireGetETag<VerifiedStreamStorageScope>();
        WireGetETag<ScopedStorageIndex<SnapshotPolicy>>();
        WireGetETag<ScopedStorageIndex<SnapshotJob>>();

        WireSave<StorageIndexRebuildCheckpoint>();
        WireSave<ScopedStorageIndex<SnapshotPolicy>>();
        WireSave<ScopedStorageIndex<SnapshotJob>>();

        WireTrySave<ScopedStorageIndex<SnapshotPolicy>>();
        WireTrySave<ScopedStorageIndex<SnapshotJob>>();

        _ = _daprClient.ExecuteStateTransactionAsync(
                StoreName, Arg.Any<IReadOnlyList<StateTransactionRequest>>(), cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                IReadOnlyList<StateTransactionRequest> ops = call.ArgAt<IReadOnlyList<StateTransactionRequest>>(1);
                foreach (StateTransactionRequest op in ops)
                {
                    if (_failSavePredicate is not null && _failSavePredicate(op.Key))
                    {
                        throw new IOException($"Injected interruption on '{op.Key}'.");
                    }
                }

                foreach (StateTransactionRequest op in ops)
                {
                    _state[op.Key] = (op.Value!, (++_revision).ToString(CultureInfo.InvariantCulture));
                }

                return Task.CompletedTask;
            });
    }

    private void WireGet<T>()
        => _ = _daprClient.GetStateAsync<T>(
                StoreName, Arg.Any<string>(), consistencyMode: Arg.Any<ConsistencyMode?>(),
                metadata: Arg.Any<IReadOnlyDictionary<string, string>>(), cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                string key = call.ArgAt<string>(1);
                _ = _readKeys.Add(key);
                return Read<T>(key)!;
            });

    private void WireGetETag<T>()
        => _ = _daprClient.GetStateAndETagAsync<T>(
                StoreName, Arg.Any<string>(), consistencyMode: Arg.Any<ConsistencyMode?>(),
                metadata: Arg.Any<IReadOnlyDictionary<string, string>>(), cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                string key = call.ArgAt<string>(1);
                _ = _readKeys.Add(key);
                return (Read<T>(key)!, _state.TryGetValue(key, out var item) ? item.ETag : string.Empty);
            });

    private void WireSave<T>()
        => _ = _daprClient.SaveStateAsync(
                StoreName, Arg.Any<string>(), Arg.Any<T>(), cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                string key = call.ArgAt<string>(1);
                if (_failSavePredicate is not null && _failSavePredicate(key))
                {
                    throw new IOException($"Injected interruption on '{key}'.");
                }

                Seed(key, call.ArgAt<T>(2));
                return Task.CompletedTask;
            });

    private void WireTrySave<T>()
        => _ = _daprClient.TrySaveStateAsync(
                StoreName, Arg.Any<string>(), Arg.Any<T>(), Arg.Any<string>(),
                stateOptions: Arg.Any<StateOptions?>(), metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                string key = call.ArgAt<string>(1);
                Seed(key, call.ArgAt<T>(2));
                return true;
            });
}
