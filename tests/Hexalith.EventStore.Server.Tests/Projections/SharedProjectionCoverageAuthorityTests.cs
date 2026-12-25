using System.Security.Cryptography;
using System.Text;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Actors.Runtime;

using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.Projections;
using Hexalith.EventStore.Server.Tests.TestUtilities;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using NSubstitute;
using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Projections;

public sealed class SharedProjectionCoverageAuthorityTests
{
    private static readonly SharedProjectionSourceScope Scope = new("tenant-a", "widget");
    private static readonly AggregateIdentity First = new(Scope.TenantId, Scope.Domain, "a");
    private static readonly AggregateIdentity Last = new(Scope.TenantId, Scope.Domain, "z");
    private readonly ISharedProjectionCoverageSource _source = Substitute.For<ISharedProjectionCoverageSource>();
    private readonly IActorProxyFactory _proxies = Substitute.For<IActorProxyFactory>();
    private readonly InMemoryStateManager _state = new();
    private readonly SharedProjectionCoverageAuthority _authority;
    private readonly SharedProjectionSourceRosterActor _actor;
    private SharedProjectionCoverageGrant? _grant = Grant();

    public SharedProjectionCoverageAuthorityTests()
    {
        _source.GetCurrent(Scope).Returns(_ => _grant);
        _authority = new(_source, Options.Create(new SharedProjectionSourceCaptureOptions
            { EnabledDomains = [Scope.Domain] }), TimeProvider.System, "store-a");
        _actor = new(ActorHost.CreateForTest<SharedProjectionSourceRosterActor>(
            new ActorTestOptions { ActorId = new(Scope.ActorId) }), _authority);
        ActorStateManagerTestHelper.SetStateManager(_actor, _state);
        _proxies.CreateActorProxy<ISharedProjectionSourceRosterActor>(Arg.Is<ActorId>(id => id.GetId() == Scope.ActorId),
            SharedProjectionSourceRosterActor.ActorTypeName).Returns(_actor);
    }

    [Fact]
    public async Task CertifiedEmptyInstallSerializesFirstAppendAndCaptureAndChecksTheInstalledReceipts()
    {
        var writer = new DaprSharedProjectionSourceWriteFence(_proxies);
        await Should.ThrowAsync<InvalidOperationException>(() => writer.BeginWriteAsync(First, "append"));
        Scan();
        (await InstallAsync()).ShouldBeTrue();
        await Should.ThrowAsync<InvalidOperationException>(() => writer.BeginWriteAsync(First, "append"));
        (await _actor.BeginCaptureAsync(Scope, "operation")).ShouldBeNull();
        _grant = _grant! with { AllowInstallation = false };
        (await InstallAsync()).ShouldBeFalse();
        (await _actor.BeginCaptureAsync(Scope, "other")).ShouldBeNull();
        _ = (await _actor.BeginCaptureAsync(Scope, "operation")).ShouldNotBeNull();
        await Should.ThrowAsync<InvalidOperationException>(() => writer.BeginWriteAsync(First, "append"));
        (await _actor.AbortUnsealedCaptureAsync(Scope, "operation")).ShouldBeTrue();
        await writer.BeginWriteAsync(First, "append");
        (await _actor.BeginCaptureAsync(Scope, "operation")).ShouldBeNull();
        await writer.CompleteWriteAsync(First, "append");
        _grant = _grant with { CoverageReceipt = "other" };
        await Should.ThrowAsync<InvalidOperationException>(() => _actor.BeginCaptureAsync(Scope, "operation"));
        await Should.ThrowAsync<InvalidOperationException>(() => writer.BeginWriteAsync(Last, "another"));
        _grant = null;
        (await _actor.BeginCaptureAsync(Scope, "operation")).ShouldBeNull();
        await Should.ThrowAsync<InvalidOperationException>(() => writer.BeginWriteAsync(First, "erase", true));
    }

    [Fact]
    public async Task LegacyCensusIsSortedAndIncludesEveryCertifiedMetadataKey()
    {
        _grant = Grant(First, Last);
        Scan(Last.MetadataKey, First.MetadataKey);
        (await InstallAsync()).ShouldBeTrue();
        (await InstallAsync()).ShouldBeTrue();
        _grant = _grant with { AllowInstallation = false };
        _ = (await _actor.BeginCaptureAsync(Scope, "operation")).ShouldNotBeNull();
        List<AggregateIdentity> owners = [];
        for (int partition = 0; partition < 64; partition++)
            owners.AddRange((await _actor.ReadPageAsync(Scope, "operation", partition)).ShouldNotBeNull().Owners);
        owners.OrderBy(owner => owner.ActorId, StringComparer.Ordinal).ShouldBe([First, Last]);
    }

    [Fact]
    public async Task FullRosterAndPendingWriteLimitsKeepExistingOwnersAndIntents()
    {
        AggregateIdentity[] owners = [.. Enumerable.Range(0, 10_000)
            .Select(i => new AggregateIdentity(Scope.TenantId, Scope.Domain, $"owner-{i:D5}"))];
        _grant = Grant(owners);
        Scan([.. owners.Select(owner => owner.MetadataKey)]);
        (await InstallAsync()).ShouldBeTrue();
        _grant = _grant with { AllowInstallation = false };
        (await _actor.BeginWriteAsync(First, "overflow-owner", false)).ShouldBeFalse();
        for (int i = 0; i < 1_000; i++)
            (await _actor.BeginWriteAsync(owners[i], $"write-{i}", false)).ShouldBeTrue();
        (await _actor.BeginWriteAsync(owners[^1], "overflow-intent", false)).ShouldBeFalse();
        (await _actor.ReadPendingWritesAsync(Scope, "operation")).ShouldNotBeNull().Count.ShouldBe(1_000);
        (await _actor.BeginCaptureAsync(Scope, "operation")).ShouldBeNull();
        (await _actor.CompleteWriteAsync(owners[0], "write-0")).ShouldBeTrue();
        (await _actor.BeginWriteAsync(owners[^1], "overflow-intent", false)).ShouldBeFalse();
        (await _actor.AbortUnsealedCaptureAsync(Scope, "operation")).ShouldBeTrue();
        (await _actor.BeginWriteAsync(owners[^1], "overflow-intent", false)).ShouldBeTrue();
    }

    [Fact]
    public async Task InventoryDisagreementOrScopeLeakNeverInstallsARoster()
    {
        _grant = Grant(First, Last);
        foreach (string[] keys in new string[][] {
            [], [First.MetadataKey], [First.MetadataKey, First.MetadataKey], [First.MetadataKey, "tenant-a:widget:b:metadata"],
            [First.MetadataKey, "tenant-b:widget:z:metadata"], [First.MetadataKey, "tenant-a:other:z:metadata"],
            [First.MetadataKey, "tenant-a:widget:z:event"], [First.MetadataKey, "tenant-a:widget::metadata"],
            [First.MetadataKey, Last.MetadataKey, First.MetadataKey] })
        {
            Scan(keys);
            (await InstallAsync()).ShouldBeFalse();
        }
        _state.CommittedState.ShouldBeEmpty();
    }

    [Fact]
    public async Task AuthorityRequiresCurrentScopedIndependentEvidenceAndRejectsOversizeCensusesBeforeScanning()
    {
        var good = Grant();
        foreach (SharedProjectionCoverageGrant? invalid in new SharedProjectionCoverageGrant?[] {
            null, good with { Scope = new("tenant-b", Scope.Domain) }, good with { StorageIdentity = "other" },
            good with { ValidFrom = DateTimeOffset.MaxValue }, good with { ValidUntil = DateTimeOffset.MinValue },
            good with { InitialOwnerCount = 10_001 }, good with { InitialOwnerCount = -1 },
            good with { InitialOwnersDigest = "invalid" }, good with { CoverageReceipt = " " },
            good with { WriterEnforcementReceipt = good.CoverageReceipt } })
        {
            _grant = invalid;
            (await InstallAsync()).ShouldBeFalse();
            (await _authority.AuthorizeCaptureAsync(Scope, "operation")).ShouldBeFalse();
            (await _authority.AuthorizeWriteAsync(Scope, First, "append")).ShouldBeFalse();
        }
        _ = _source.DidNotReceive().ScanMetadataKeysAsync(Arg.Any<SharedProjectionCoverageGrant>(), Arg.Any<CancellationToken>());
        _state.CommittedState.ShouldBeEmpty();
    }

    [Fact]
    public async Task LosingTheInstallationFenceDuringTheScanFailsClosed()
    {
        _grant = Grant(First);
        _source.ScanMetadataKeysAsync(Arg.Any<SharedProjectionCoverageGrant>(), Arg.Any<CancellationToken>())
            .Returns(_ => Keys([First.MetadataKey], () => _grant = _grant! with { AllowInstallation = false }));
        (await InstallAsync()).ShouldBeFalse();
        _state.CommittedState.ShouldBeEmpty();
    }

    [Fact]
    public async Task RegistrationAloneCannotEnableCaptureOrReplaceAnAuthority()
    {
        var services = new ServiceCollection();
        _ = services.AddOptions<SharedProjectionSourceCaptureOptions>();
        _ = services.AddEventStoreSharedProjectionCoverage("store-a", _source);
        Should.Throw<InvalidOperationException>(() => services.AddEventStoreSharedProjectionCoverage("store-a", _source));
        using var provider = services.BuildServiceProvider();
        var authority = provider.GetRequiredService<IInstallationCoverageAuthority>();
        authority.ShouldBeSameAs(provider.GetRequiredService<SharedProjectionCoverageAuthority>());
        (await authority.AuthorizeCaptureAsync(Scope, "operation")).ShouldBeFalse();
    }

    private Task<bool> InstallAsync()
        => _authority.InstallAsync(Scope, _proxies, TestContext.Current.CancellationToken);

    private void Scan(params string[] keys)
        => _source.ScanMetadataKeysAsync(Arg.Any<SharedProjectionCoverageGrant>(), Arg.Any<CancellationToken>())
            .Returns(_ => Keys(keys));

    private static async IAsyncEnumerable<string> Keys(string[] keys, Action? after = null)
    {
        await Task.Yield();
        foreach (string key in keys) yield return key;
        after?.Invoke();
    }

    private static SharedProjectionCoverageGrant Grant(params AggregateIdentity[] owners)
        => new(Scope, "store-a", "coverage", "writers", owners.Length,
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', owners.Select(o => o.ActorId))))),
            DateTimeOffset.MinValue, DateTimeOffset.MaxValue, true, "operation");
}
