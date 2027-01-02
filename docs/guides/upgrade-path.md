[← Back to Hexalith.EventStore](../../README.md)

# Upgrade Path

This guide documents the general procedure for upgrading between Hexalith.EventStore versions. It covers pre-upgrade checks, the step-by-step upgrade process, dependency compatibility, testing strategy, and rollback planning. For version-specific breaking changes and migration steps, see the [CHANGELOG](../../CHANGELOG.md). For event payload schema evolution strategies, see [Event Versioning & Schema Evolution](../concepts/event-versioning.md).

> **Prerequisites:**
>
> - [CHANGELOG](../../CHANGELOG.md) — version-specific breaking changes and migration steps
> - [Event Versioning & Schema Evolution](../concepts/event-versioning.md) — event payload evolution strategies
> - [Configuration Reference](configuration-reference.md) — all configurable settings

## TL;DR Quick Reference

For most upgrades, follow these five steps:

1. **Check your current Hexalith package versions:**
    - PowerShell: `dotnet list package --include-transitive | Select-String '^\s*>\s+Hexalith\.EventStore\.'`
    - Bash: `dotnet list package --include-transitive | grep -E '^\s*>\s+Hexalith\.EventStore\.'`

2. **Read the CHANGELOG** for your target version's breaking changes (if any)
3. **Update all installed Hexalith.EventStore packages together** in `Directory.Packages.props` — never mix versions
4. **Check `global.json`** SDK pin matches the [dependency compatibility matrix](#dependency-compatibility-matrix)
5. **Run tests:** `dotnet test` across all tiers and deploy

Each step is explained in detail in the sections below. For patch and minor upgrades, this is typically all you need. For major upgrades, read the [full upgrade path](#general-upgrade-procedure).

## Before You Upgrade

Run through this checklist before changing any package versions:

- [ ] **Check current versions:**

    ```bash
    dotnet --version
    dapr --version

    # PowerShell
    dotnet list package --include-transitive | Select-String '^\s*>\s+Hexalith\.EventStore\.'

    # Bash
    dotnet list package --include-transitive | grep -E '^\s*>\s+Hexalith\.EventStore\.'
    ```

- [ ] **Read the CHANGELOG** for your target version's breaking changes and migration steps
- [ ] **Check .NET SDK compatibility** — verify the `global.json` pin matches the target version's requirements (see [dependency matrix](#dependency-compatibility-matrix))
- [ ] **Verify DAPR SDK and runtime compatibility** — check whether the target Hexalith version requires a newer DAPR SDK or runtime
- [ ] **Review event envelope schema changes** — check the target release notes for envelope changes and migration steps; [Event Versioning](../concepts/event-versioning.md) covers additive payload versions and upcasters
- [ ] **Ensure all tests pass** on your current version before changing anything
- [ ] **Back up production state stores** before upgrading — see [Disaster Recovery](disaster-recovery.md) for backup procedures
- [ ] **Provision the internal app-channel token (breaking deployment step).** In every environment, allow-listed internal Dapr callers in `Authentication:DaprInternal:AllowedCallers` are no longer admitted from the `dapr-caller-app-id` header alone. Supply a random per-gateway secret to the EventStore container as `APP_API_TOKEN`, and give its receiving sidecar the same token (`dapr.io/app-token-secret` on Kubernetes, `APP_API_TOKEN` on self-hosted `daprd`). Until both are deployed, internal callers receive `401 Unauthorized`, and readiness reports `dapr-app-channel-token` Unhealthy while callers are allow-listed. See [Troubleshooting](troubleshooting.md#internal-callers-receive-401-or-readiness-reports-dapr-app-channel-token-unhealthy).
- [ ] **Provision internal workload credentials (breaking deployment step).** Every internal workload call (EventStore invoking a domain service, or a domain service submitting a trusted effect) now also needs a short-lived workload assertion from the trusted JWT issuer; delegated-human calls keep sending only the user's bearer token. Every domain-service route except `/health`, `/alive`, and `/ready` requires one. Give each domain service its own `APP_API_TOKEN` (shared with its sidecar) and the `Authentication:JwtBearer` contract; outside `Development` it fails startup without them. Give EventStore an `Authentication:WorkloadIssuer` confidential, service-account-only client (`azp=eventstore`); in authority mode EventStore fails startup without it. The client must grant no audience or operation by default and may request one optional `eventstore-audience.<app-id>` scope per domain service and one `eventstore-operation.<operation>` scope per operation; EventStore discards any token broader than the pair it requested. Every domain service that submits trusted effects needs its own client (`azp` = its Dapr app id), `.AddEventStoreTrustedEffectWorkloadAssertion()` on its submitter client, and an `Authentication:DaprInternal:AllowedCallers` entry on EventStore. Domain services that map their own `/project` must call `.RequireEventStoreDomainServicePolicy("/project")`, and hosts that map `MapSubscribeHandler`, a pub/sub subscription, or `MapActorsHandlers` themselves must call `.RequireEventStoreSidecarChannel()`; otherwise startup fails. Wire administrator flags are honored only when every registered `IDomainServiceAdministratorVerifier` confirms them, and the Tenants global-administrator bootstrap now needs the configured administrator's own credential (see [Global-administrator bootstrap credential](security-model.md#global-administrator-bootstrap-credential)). See [Internal Workload Assertions](security-model.md#internal-workload-assertions).
- [ ] **Migrate projection notifications to Direct.** Before upgrading, set `EventStore:ProjectionChanges:Transport=Direct` or remove the setting to use the default. Remove the old `projection-changed` Dapr subscription resource and any custom wildcard or exact-topic subscriptions to `/projections/changed` from both deployment inputs and the deployed sidecars. Configuring `PubSub` now prevents startup. The legacy callback responds with `404` to authenticated stale deliveries without scheduling any work. Keep domain-event pub/sub resources. If you already use the optional SignalR Redis backplane, it remains available for cross-replica hub messages where supported.

If you compose a gateway with the `Hexalith.EventStore.Gateway` package, keep your normal EventStore service and security registration. Add `UseRetiredProjectionNotificationRefusal()` from `Hexalith.EventStore.Extensions` after routing, authentication, and authorization, but before catalog admission, `UseCloudEvents()`, or other middleware that reads request bodies. The built-in gateway already does this. The guard preserves the channel policy and returns an empty `404` for an authorized callback before the body is read. Keep `UseCloudEvents()` for domain-event subscriptions.

```csharp
using Hexalith.EventStore.Extensions;
using Hexalith.EventStore.ServiceDefaults.Authentication;

// After registering EventStore services and building the gateway application:
app.UseRouting();
app.UseAuthentication();
app.UseRateLimiter();
app.UseEventStoreHttpHostSecurity();
app.UseAuthorization();
app.UseRetiredProjectionNotificationRefusal();
app.UseCloudEvents();
app.MapControllers();
```

## General Upgrade Procedure

Hexalith follows [Semantic Versioning](https://semver.org/): MAJOR for breaking changes, MINOR for backward-compatible features, PATCH for bug fixes. The upgrade procedure depends on the version bump type.

```mermaid
flowchart TD
    Start([Check version bump type]) --> Decision{Patch or Minor?}
    Decision -->|Yes| Fast[Fast Path: 3 steps]
    Decision -->|No — Major| Full[Full Path: 9 steps]
    Fast --> FStep1[1. Update packages in\nDirectory.Packages.props]
    FStep1 --> FStep2[2. Run all test tiers]
    FStep2 --> FStep3[3. Deploy]
    Full --> FullStep0[0. Back up state stores]
    FullStep0 --> FullStep1[1. Read CHANGELOG for ALL\nversions between current and target]
    FullStep1 --> FullStep2[2. Update .NET SDK in global.json\nif required]
    FullStep2 --> FullStep3[3. Update DAPR runtime\nif required]
    FullStep3 --> FullStep4[4. Update Hexalith NuGet packages\nin Directory.Packages.props]
    FullStep4 --> FullStep5[5. Handle breaking API changes\nper CHANGELOG]
    FullStep5 --> FullStep6[6. Audit custom code]
    FullStep6 --> FullStep7[7. Run all 3 test tiers]
    FullStep7 --> FullStep8[8. Deploy to staging]
    FullStep8 --> FullStep9[9. Deploy to production]
```

### Fast Path (Patch and Minor Upgrades)

No breaking changes by SemVer contract. Three steps:

1. Update all installed Hexalith package versions in `Directory.Packages.props`
2. Run all test tiers (see [Testing Your Upgrade](#testing-your-upgrade))
3. Deploy

If you serve queries from a custom projection, also read [Conditional Queries from Custom Projections](#conditional-queries-from-custom-projections). The gateway no longer attaches an ETag that the projection did not supply, so those queries return `200 OK` without HTTP revalidation until the projection sets its own validator.

### Full Path (Major Upgrades)

Major version bumps may introduce breaking changes in three categories:

- **Binary compatibility** — compiled assemblies may fail to load (requires recompilation)
- **Source compatibility** — code may fail to compile (requires code changes)
- **Behavioral compatibility** — code compiles and runs but produces different results (requires logic review)

Follow these steps in order:

0. **Back up state stores** per [Disaster Recovery](disaster-recovery.md)
1. **Read the CHANGELOG** for ALL versions between your current and target version — do not skip intermediate versions even when jumping multiple majors
2. **Update .NET SDK** in `global.json` if the target version requires a newer SDK
3. **Update DAPR runtime** if the target version requires a newer DAPR SDK (see [DAPR compatibility](#dapr-compatibility))
4. **Update Hexalith NuGet packages** in `Directory.Packages.props` — keep every installed Hexalith package on the same version
5. **Handle breaking API changes** per the CHANGELOG migration steps
6. **Audit custom code** (see [Auditing Custom Code](#auditing-custom-code))
7. **Run all 3 test tiers** (see [Testing Your Upgrade](#testing-your-upgrade))
8. **Deploy to staging** and verify end-to-end behavior
9. **Deploy to production**

> **Upgrade order matters.** Always upgrade in dependency order: .NET SDK first, then DAPR runtime, then Hexalith NuGet packages. Hexalith depends on DAPR SDK which depends on .NET — upgrading in reverse order may cause build failures (new Hexalith targets newer SDK) or runtime failures (new DAPR SDK calls APIs unavailable on older runtimes).

### Auditing Custom Code

For major upgrades, review these areas of your codebase for compatibility:

- [ ] Custom `ISerializedEventPayload` implementations — serialization behavior may have changed
- [ ] Custom `IDomainProcessor` implementations — the processor contract may have new requirements
- [ ] Custom validators extending Hexalith base classes — base class signatures may have changed
- [ ] Any code using internal or non-public types — these have no stability guarantee between major versions

> **Warning:** Custom implementations may rely on behavior that changed between major versions. The CHANGELOG documents public API changes, but behavioral changes in base classes may also affect derived types.

### Conditional Queries from Custom Projections

If your projection relied on the gateway's post-read ETag lookup, set `QueryResponseMetadata.ETag` on the `ProjectionBacked` result to retain HTTP revalidation. This applies to custom `CachingProjectionActor` subclasses and other projection-backed query producers. Include the projection type on the result and bind the validator to the exact representation selected by that read. If you supply an opaque revision token, account for different entities that can share a revision number while returning different payloads.

The `Hexalith.EventStore.Contracts` package adds `Hexalith.EventStore.Contracts.Queries.ProjectionQueryETag.Create(projectionType, representationBytes)` to derive a strong, unquoted validator from those bytes without requiring a reference to `Hexalith.EventStore.Server`. Assign the returned value to `QueryResponseMetadata.ETag` before returning the result. Built-in replay projections already do this with the persisted state bytes.

The helper returns `null` if the projection name is missing, consists entirely of whitespace, contains a colon, or exceeds 100 UTF-16 code units. For a named projection that falls outside the helper's requirements, projection-backed producers that do not inherit from `CachingProjectionActor` can supply their own strong opaque token bound to the returned representation (`CachingProjectionActor` clears out-of-range projection names to `null`, which causes the gateway to omit the ETag). A successful read without a valid producer validator returns `200 OK` with its payload and other metadata. See [Conditional Requests with ETag](../reference/query-api.md#conditional-requests-with-etag).

## NuGet Package Updates

Hexalith.EventStore publishes the NuGet packages listed in `tools/release-packages.json`, all versioned as a single unit via semantic-release using Conventional Commits. Each release is published under a `v`-prefixed Git tag:

| Package | Purpose |
| --- | --- |
| `Hexalith.EventStore.Contracts` | Domain types, gateway DTOs, REST contract metadata |
| `Hexalith.EventStore.Client` | Client abstractions, DI registration, gateway client |
| `Hexalith.EventStore.Server` | Server-side domain processors, DAPR integration |
| `Hexalith.EventStore.SignalR` | SignalR client helper for projection change signals |
| `Hexalith.EventStore.Testing` | Testing utilities and helpers |
| `Hexalith.EventStore.Testing.Integration` | DAPR/Aspire integration-test harness |
| `Hexalith.EventStore.Aspire` | .NET Aspire hosting extensions |
| `Hexalith.EventStore.ServiceDefaults` | Shared observability, resilience, and health defaults |
| `Hexalith.EventStore.DomainService` | Domain-service host SDK |
| `Hexalith.EventStore.RestApi.Generators` | Roslyn source-generator/analyzer for external typed REST API hosts |
| `Hexalith.EventStore.Admin.Abstractions` | Admin service DTOs and interfaces |
| `Hexalith.EventStore.Admin.Cli` | `eventstore-admin` .NET tool |
| `Hexalith.EventStore.Admin.Server` | DAPR-backed admin service implementations |

All packages use centralized version management via [`Directory.Packages.props`](../../Directory.Packages.props). To update, change the version in that single file.

> **Warning:** All installed Hexalith packages **MUST** be updated together — mixed versions are unsupported and **WILL** cause runtime type mismatches. The packages are versioned as a single release unit. Mixing versions (for example, v1 Contracts with v2 Server) means serialized types will not match because packages share contract types such as `EventEnvelope`, `AggregateIdentity`, and `DomainResult` across Client, Server, SignalR, and Testing.

## Dependency Compatibility Matrix

The following table shows which dependency versions are required for each Hexalith major version. For the authoritative version pins for any release, check [`Directory.Packages.props`](../../Directory.Packages.props) at the corresponding release tag.

| Hexalith Version | .NET SDK | DAPR SDK | .NET Aspire | MediatR | FluentValidation |
| ---------------- | -------- | -------- | ----------- | ------- | ---------------- |
| v1 (current)     | 10.0.x   | 1.17.x+  | 17.0.x      | 14.x    | 12.x             |

> **Note:** This table currently has one row (v1) and is forward-looking — it will grow with each major release.

### DAPR Compatibility

When upgrading Hexalith, check whether the DAPR SDK version changed. If so, update the DAPR runtime **before** updating Hexalith packages — newer DAPR SDKs may call APIs not available on older runtimes.

- Check the DAPR SDK version in `Directory.Packages.props` (look for `Dapr.Client`, `Dapr.AspNetCore`, `Dapr.Actors`)
- If the SDK version increased, update the DAPR runtime first: see the [DAPR migration guides](https://docs.dapr.io/operations/support/support-release-policy/)
- See [DAPR Component Reference](dapr-component-reference.md) for component configuration details

## Event Envelope Schema Changes

Hexalith guarantees backward-compatible reading of all previously persisted event envelopes. Envelope schema changes between Hexalith major versions are treated as **major version bumps**.

> **Upgrading Hexalith does NOT require migrating existing event streams.** Old events are always readable by newer versions. Event sourcing is append-only: the existing stream is never modified.

For event _payload_ schema evolution (adding fields, renaming types, upcasting), see [Event Versioning & Schema Evolution](../concepts/event-versioning.md). This page covers the Hexalith _framework_ upgrade, not individual event schema changes within your domain.

### Snapshot Compatibility

Version-1 snapshots contain folded aggregate state at one committed sequence. Legacy automatic snapshots that contain `DomainServiceCurrentState` are retained but bypassed, so the next command replays the full event prefix. A later qualified folded write replaces the same snapshot key. If the prefix is no longer retained, reconstruction fails with `ReplayRestartRequired`; the legacy snapshot cannot substitute for missing history. Legacy manual snapshots containing folded objects remain readable when their identity and sequence match the addressed stream.

An interval configuration alone no longer enables automatic snapshots after an upgrade. Enroll each reviewed profile on the domain-service host with `AddEventStoreFoldedSnapshotQualification<TState>` and on the actor host with `AddEventStoreFoldedSnapshotActorQualification`. The actor host does not need the domain state assembly. Use matching profile IDs, parity evidence, and finite capture limits, a matching processor capture profile, bounded V1 event serialization, and a compact compatible actor serializer. Without enrollment, ordinary command processing continues through event replay, automatic snapshots skip, and manual snapshot creation returns `SnapshotCaptureUnsupported`. Startup event 7105 warns when the actor host has no qualification registry; event 2031 reports optional capture skips, and the advisory `SnapshotManager` warning reports staging failures.

Deploy and verify the domain-host qualification first, then enroll the actor host. Withdraw the actor-host qualification first before changing or removing the domain-host qualification. Manual creation trusts the actor-host declaration and does not negotiate a profile during its full-prefix replay request. Qualify changed state schemas again against the existing public-property JSON restore path; field-backed, get-only, or constructor-only state must not be assumed to round-trip.

An existing `EventStoreAggregate<TState>` no longer needs to change its base or
replace its command/replay registrations to expose a reviewed capture profile.
Override `FoldedSnapshotCapture` with the complete module-owned profile, then
register the matching typed domain qualification and bounded V1 serializers.
Unenrolled aggregates keep their ordinary behavior and both replay contracts.
Capture uses the same bounded engine as the typed processor base; no profile is
invented from discovery or from an interval setting.

The standard actor executable now accepts explicit deployment declarations under
`EventStore:Snapshots:ActorQualifications` through `AddEventStoreServer`. No
domain assembly is loaded. Absent configuration stays unenrolled; present empty,
malformed, incomplete or duplicate declarations fail safely at registration.
Each identity and all 18 finite capture limits are required. Do not register the
same profile in both code and configuration. See the
[configuration contract](configuration-reference.md#snapshots) for the complete
shape, deployment ordering and support-safe failure tag. This seam does not
qualify the application's state/serializers or retune its snapshot interval.

The runnable [capture processor](../../tests/Hexalith.EventStore.DomainService.Tests/SnapshotCaptureTestProcessor.cs), [detached copier](../../tests/Hexalith.EventStore.DomainService.Tests/SnapshotCaptureTestProcessor.cs#L16), [finite limits](../../tests/Hexalith.EventStore.DomainService.Tests/SnapshotCaptureTestLimits.cs), and [bounded event serialization and capture tests](../../tests/Hexalith.EventStore.DomainService.Tests/FoldedSnapshotCaptureTests.cs) illustrate a matched declaration. These fixture declarations are examples; an application must review its own state restore, Apply behavior, serializer scratch, and simultaneous representations before enrollment.

See [Configuration Reference — Snapshots](configuration-reference.md#snapshots) for enrollment, limits, safe skip reasons, and the 4096-byte envelope bound. No event rewrite or background snapshot migration is required.

## Testing Your Upgrade

Hexalith uses a 3-tier test strategy. Run all tiers before deploying an upgrade to production:

**Tier 1 — Unit tests (no external dependencies):**

```bash
dotnet test tests/Hexalith.EventStore.Contracts.Tests/
dotnet test tests/Hexalith.EventStore.Client.Tests/
dotnet test tests/Hexalith.EventStore.Sample.Tests/
dotnet test tests/Hexalith.EventStore.Testing.Tests/
```

**Tier 2 — Integration tests (requires DAPR slim init):**

```bash
dapr init --slim
dotnet test tests/Hexalith.EventStore.Server.Tests/
```

**Tier 3 — Aspire end-to-end contract tests (requires full DAPR init + Docker):**

```bash
dapr init
dotnet test tests/Hexalith.EventStore.IntegrationTests/
```

> **Warning:** Never skip Tier 2 tests, even for seemingly minor upgrades. Event stream and DAPR integration issues often only manifest with actual DAPR sidecars.

### What Test Failures Signal

| Failure Type       | Likely Cause                     | Action                                                          |
| ------------------ | -------------------------------- | --------------------------------------------------------------- |
| Compilation errors | API breaking change              | Check CHANGELOG migration steps, update calling code            |
| Tier 1 failures    | Logic or behavioral change       | Review CHANGELOG behavioral changes, update assertions or logic |
| Tier 2 failures    | DAPR or integration change       | Check DAPR SDK/runtime compatibility, review component configs  |
| Tier 3 failures    | Topology or orchestration change | Check Aspire hosting version, review AppHost configuration      |

## Rollback Strategy

If an upgrade fails after deployment:

1. **Select a previously validated immutable digest** (`repository@sha256:<64 lowercase hex>`) and its unmodified canonical `ReleaseIdentity` — never retag, delete, overwrite, or re-resolve a historical release tag, and never roll back to permanently rejected `v3.94.1` or `v3.75.0`.
2. **Verify compatibility posture before rollout** — confirm retained compatible configuration (`configurationDigest`) and verified schema/downgrade evidence (`schemaDowngradeEvidence`). Do not claim rollback safety when downgrade compatibility evidence is absent.
3. **Create a new attributable deployment record and redeploy the prior immutable digest** — validate the rollback request and post-rollout runtime image-ID readback with `python3 deploy/images.py rollback` (see [Pin immutable production container images](../operations/immutable-production-images.md#roll-back-without-tag-mutation)).
4. **Revert NuGet packages** in `Directory.Packages.props` to the previous release version only if rebuilding a downstream business module.
5. **Existing event streams remain intact** — event sourcing is append-only, so no data is lost.

Domain service version routing via the DAPR configuration store enables zero-downtime rollback: update the config store mapping back to the previous version without redeployment. See [Configuration Reference — Domain Services](configuration-reference.md) for the routing configuration format.

> **Note:** Events written by the newer version remain in the stream but are safe. The error-first philosophy (`UnknownEventException`) will surface them explicitly during rehydration rather than silently corrupting state. Redeploy the newer version to process those events, or add backward-compatible deserializers to the older version.

For full backup and restore procedures, see [Disaster Recovery](disaster-recovery.md).

## Next Steps

- **Related:** [CHANGELOG](../../CHANGELOG.md) — version-specific breaking changes and migration steps
- **Related:** [Event Versioning & Schema Evolution](../concepts/event-versioning.md) — event payload evolution strategies
- **Related:** [Configuration Reference](configuration-reference.md) — all configurable settings
- **Related:** [Troubleshooting](troubleshooting.md) — common issues and solutions
- **Related:** [Disaster Recovery](disaster-recovery.md) — backup and restore procedures
