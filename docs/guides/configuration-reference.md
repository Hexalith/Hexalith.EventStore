[<- Back to Hexalith.EventStore](../../README.md)

# Configuration Reference

This is the complete configuration reference for all Hexalith.EventStore settings. It documents every configurable knob — application settings, authentication, the fluent client SDK, environment variables, Aspire orchestration, DAPR infrastructure, and health and observability endpoints. Use this page to understand what each setting does, what its default value is, and how to override it for your environment. Configuration is what enables Hexalith's core promise: swap infrastructure backends with zero code changes.

> **Prerequisites:** [Prerequisites and Local Dev Environment](../getting-started/prerequisites.md), [Quickstart Guide](../getting-started/quickstart.md)

## Application Settings

All application settings live in `appsettings.json` (or environment-specific variants like `appsettings.Production.json`) under the `EventStore` section. They follow the standard .NET configuration hierarchy: `appsettings.json` → `appsettings.{Environment}.json` → environment variables → command-line arguments. Later sources override earlier ones.

### Rate Limiting

Rate limiting protects the Command API from excessive requests using a per-tenant sliding window. Health endpoints (`/health`, `/alive`, `/ready`) are excluded from rate limiting.

Configuration section: `EventStore:RateLimiting`

| Setting | Type | Default | Description |
|---------|------|---------|-------------|
| `PermitLimit` | int | `100` | Maximum requests per window per tenant |
| `WindowSeconds` | int | `60` | Sliding window duration in seconds |
| `SegmentsPerWindow` | int | `6` | Number of segments within the window for smoother rate tracking |
| `QueueLimit` | int | `0` | Queue depth for requests exceeding the limit. `0` means immediate `429 Too Many Requests` rejection |

```json
{
  "EventStore": {
    "RateLimiting": {
      "PermitLimit": 200,
      "WindowSeconds": 30,
      "SegmentsPerWindow": 3,
      "QueueLimit": 10
    }
  }
}
```

> **Tip:** Setting `QueueLimit` to `0` (the default) gives clients immediate feedback when rate limited, which is usually the best choice for API consumers that implement their own retry logic.

### Extension Metadata

Extension metadata allows clients to attach custom key-value pairs to commands. These limits prevent payload abuse.

Configuration section: `EventStore:ExtensionMetadata`

| Setting | Type | Default | Description |
|---------|------|---------|-------------|
| `MaxTotalSizeBytes` | int | `4096` | Maximum total size of all extension metadata in bytes |
| `MaxKeyLength` | int | `128` | Maximum length of a single metadata key in characters |
| `MaxValueLength` | int | `2048` | Maximum length of a single metadata value in characters |
| `MaxExtensionCount` | int | `32` | Maximum number of extension key-value pairs per command |

```json
{
  "EventStore": {
    "ExtensionMetadata": {
      "MaxTotalSizeBytes": 8192,
      "MaxKeyLength": 64,
      "MaxValueLength": 4096,
      "MaxExtensionCount": 16
    }
  }
}
```

### Event Publisher

Controls how events are published to DAPR pub/sub after persistence.

Configuration section: `EventStore:Publisher`

| Setting | Type | Default | Description |
|---------|------|---------|-------------|
| `PubSubName` | string | `"pubsub"` | DAPR pub/sub component name to publish events to |
| `DeadLetterTopicPrefix` | string | `"deadletter"` | Prefix for dead-letter topics. Format: `{prefix}.{tenant}.{domain}.events` |

`DeadLetterTopicPrefix` applies to EventStore command infrastructure dead letters published by `DeadLetterPublisher`. Subscriber delivery failures use no Dapr dead-letter route: the subscriber's application attempt and age limits apply (see [Subscriber Delivery](#subscriber-delivery)), followed by Operations capture. Those records represent subscriber exhaustion, not EventStore command processing failure.

```json
{
  "EventStore": {
    "Publisher": {
      "PubSubName": "eventbus",
      "DeadLetterTopicPrefix": "dlq"
    }
  }
}
```

### Event Drain / Recovery

The event drain mechanism retries publishing events that failed their initial pub/sub delivery using a DAPR actor reminder with a **constant recurring interval** (not exponential backoff). The first drain attempt fires after `InitialDrainDelay`, and every subsequent reminder firing repeats at a fixed `effectivePeriod = min(DrainPeriod, MaxDrainPeriod)` after runtime normalization (negative `InitialDrainDelay` clamps to `00:00:00`; non-positive `DrainPeriod` defaults to `00:01:00`; non-positive `MaxDrainPeriod` defaults to `00:30:00`; `DrainPeriod > MaxDrainPeriod` clamps to `MaxDrainPeriod`).

`MaxDrainAttempts` bounds automatic publish retries before the committed range is permanently dead-lettered. Because the reminder period is constant rather than growing exponentially, drain publish attempts `1..MaxDrainAttempts` run across `InitialDrainDelay + (MaxDrainAttempts - 1) * effectivePeriod` (`00:07:30` on defaults: 1st attempt at `00:00:30`, 8th attempt at `00:07:30`). When the `MaxDrainAttempts`-th attempt fails, advisory command status immediately transitions to `retryable: false` with `recoveryReasonCode: "drain_attempts_exhausted"`. On the next reminder firing — at `InitialDrainDelay + MaxDrainAttempts * effectivePeriod` (`00:08:30` on defaults) — the pre-publish check observes `RetryCount >= MaxDrainAttempts`, skips publication, publishes the reduced dead-letter envelope to the tenant dead-letter topic, clears actor recovery state, and unregisters the reminder. To extend the wall-clock recovery window before dead-lettering, increase `DrainPeriod` (within `MaxDrainPeriod`) and/or `MaxDrainAttempts`.

Configuration section: `EventStore:Drain`

| Setting | Type | Default | Description |
|---------|------|---------|-------------|
| `InitialDrainDelay` | TimeSpan | `00:00:30` | Delay before the first drain attempt after a publish failure (negative values clamp to `00:00:00`) |
| `DrainPeriod` | TimeSpan | `00:01:00` | Constant recurring reminder interval between drain firings (non-positive defaults to `00:01:00`; clamped to `MaxDrainPeriod`) |
| `MaxDrainPeriod` | TimeSpan | `00:30:00` | Upper clamp applied to `DrainPeriod` when registering the constant drain reminder period (non-positive defaults to `00:30:00`) |
| `MaxDrainAttempts` | int | `8` | Drain publish attempts allowed for one committed range before dead-lettering on the following reminder firing. Checked before each publish attempt; non-positive falls back to `8` |
| `MaxOutstandingPublicationEntries` | int | derived | Maximum committed-but-unpublished commands tracked per aggregate for crash recovery. Any non-positive value derives from `EventStore:Backpressure:MaxPendingCommandsPerAggregate`, floored at `1`. See the operator note below |

```json
{
  "EventStore": {
    "Drain": {
      "InitialDrainDelay": "00:00:15",
      "DrainPeriod": "00:02:00",
      "MaxDrainPeriod": "01:00:00",
      "MaxDrainAttempts": 8,
      "MaxOutstandingPublicationEntries": 0
    }
  }
}
```

#### Operator note: `MaxOutstandingPublicationEntries` can reject commands

This bound is enforced fail-closed. When an aggregate already tracks the maximum number of
committed-but-unpublished commands, the next command is **rejected before its events are
committed**, because committing a range that cannot be recorded for recovery would recreate the
crash window the index exists to close. Two consequences are easy to misread:

- **The floor is `1`, not the configured value.** Normalization derives the bound from
  `EventStore:Backpressure:MaxPendingCommandsPerAggregate` for any non-positive value, then applies
  `Math.Max(1, …)`. If that backpressure ceiling is itself zero, negative, or unset, the effective
  bound becomes `1` — so a single outstanding unpublished command on an aggregate rejects the next
  one. If commands are being rejected on a near-idle aggregate, check the backpressure ceiling
  before anything else.
- **The rejection reports `BackpressureExceeded`, and the pending count will not explain it.**
  The pending-command counter and this index are separate: the backpressure read deliberately fails
  open to zero when its state read throws, so an operator can see a pending count far below
  `MaxPendingCommandsPerAggregate` alongside a `BackpressureExceeded` rejection. The count is not
  the number that caused the rejection — the index's outstanding entry count is. A rejection whose
  cause is a malformed index entry rather than capacity is reported separately as
  `PublicationIndexEntryInvalid`.

### Snapshots

Snapshots are folded state checkpoints at a committed event sequence. A valid snapshot lets the system replay only the later events. Legacy snapshots containing `DomainServiceCurrentState` are retained but bypassed; the reader replays the complete event stream until a later qualified write replaces them. If older events are no longer retained, bypass fails with `ReplayRestartRequired` rather than using the legacy snapshot as authority.

Configuration section: `EventStore:Snapshots`

| Setting | Type | Default | Description |
|---------|------|---------|-------------|
| `DefaultInterval` | int | `100` | Number of events between automatic snapshots. Minimum: `10` |
| `DomainIntervals:{domainName}` | int | — | Per-domain override for snapshot interval |

```json
{
  "EventStore": {
    "Snapshots": {
      "DefaultInterval": 50,
      "DomainIntervals": {
        "orders": 25,
        "inventory": 200
      }
    }
  }
}
```

Automatic capture requires deployment-owned enrollment on both hosts. Call `AddEventStoreFoldedSnapshotQualification<TState>` on the domain-service host and `AddEventStoreFoldedSnapshotActorQualification` on the actor host. The actor registration does not require the domain state assembly. Both declarations must identify the same domain, aggregate type, profile ID, reviewed parity evidence, and finite `FoldedSnapshotCaptureLimits`. The domain processor must expose a matching `FoldedSnapshotCaptureProfile<TState>`, and event serialization must pass the bounded V1 response gate.

Enroll the domain host first, then the actor host, after verifying state round-trip and event-replay parity. When withdrawing or changing a qualification, withdraw it from the actor host first, then change the domain deployment. Manual snapshot creation relies on the actor-host declaration and its existing full-prefix replay request; it does not negotiate a capture profile with the domain host. This ordering prevents the actor from authorizing manual writes against an ineligible domain deployment.

Before invoking the domain service, the actor checks whether the existing stream sequence is due under the snapshot policy. It requests folded state only when due. If a command first reaches the interval, capture waits for a later command that emits events. Absent or unqualified evidence skips the automatic snapshot while the valid event batch still commits. Event 2031 ("Optional snapshot skipped") logs skips before staging with a safe `FailureClass`, such as `SnapshotEvidenceAbsent`, `SnapshotStateInvalid`, `SnapshotStateShapeCollision`, `SnapshotPolicyUnavailable`, `SnapshotCaptureUnsupported`, or `SnapshotCaptureLimitExceeded`. When valid evidence cannot be staged, the `SnapshotManager` warning "Snapshot creation failed (advisory, non-blocking)" is logged without an event ID; its `FailureClass` is `SnapshotSerializerUnsupported`, `SnapshotSequenceInvalid`, `SnapshotStateShapeCollision`, `SnapshotStateInvalid`, `SnapshotCaptureLimitExceeded`, `SnapshotEnvelopeBoundExceeded`, `SnapshotStateChangedByNoOpProtection`, or `SnapshotCreateUnavailable`. If no qualification registry is registered on the actor host, startup event 7105 warns with `Stage=FoldedSnapshotQualificationAbsent` and `FailureClass=SnapshotCaptureUnsupported`. Manual snapshot creation fails with a bounded reason when capture is unsupported.

The runnable [capture processor](../../tests/Hexalith.EventStore.DomainService.Tests/SnapshotCaptureTestProcessor.cs), [detached copier](../../tests/Hexalith.EventStore.DomainService.Tests/SnapshotCaptureTestProcessor.cs#L16), [finite limits](../../tests/Hexalith.EventStore.DomainService.Tests/SnapshotCaptureTestLimits.cs), and [bounded event serialization and capture tests](../../tests/Hexalith.EventStore.DomainService.Tests/FoldedSnapshotCaptureTests.cs) illustrate a matched declaration. These fixture declarations are examples; an application must review its own state restore, Apply behavior, serializer scratch, and simultaneous representations before enrollment.

```csharp
// Domain-service host, after reviewing this specific OrderState/profile:
services.AddEventStoreFoldedSnapshotQualification<OrderState>(
    "orders", "OrderAggregate", "orders-fold-v1", "orders-parity-v1", reviewedLimits);

// Actor host: use the same profile, parity evidence, and finite limits.
services.AddEventStoreFoldedSnapshotActorQualification(
    "orders", "OrderAggregate", "orders-fold-v1", "orders-parity-v1", reviewedLimits);
```

The standard actor executable consumes `EventStore:Snapshots:ActorQualifications`
through its existing `AddEventStoreServer(configuration)` startup call. This is
an explicit deployment declaration, with no domain assembly reference or dynamic
type loading. An absent section retains the existing unenrolled behavior. A
present section must be a nonempty, consecutively indexed array. Every entry must
contain exactly `Domain`, `AggregateType`, `ProfileId`, `ParityEvidenceId`, and
`Limits`; identities must be nonempty and have no surrounding whitespace.
`Limits` must explicitly supply all 18 constructor values from
`FoldedSnapshotCaptureLimits`. Unknown fields, missing or nonnumeric limits,
invalid reservations, duplicate domain/aggregate or domain/profile identities,
and collisions with code registrations fail before any configured declaration is
registered, with `SnapshotActorQualificationConfigurationInvalid`. The failure
does not retain private configuration values or inner binder exceptions. Choose
either code or configuration for each declaration; do not register it twice.

The following illustrates a structurally valid declaration, **not a reviewed
profile for any application**. Replace the identities and every resource bound
with the values established by that application's actual parity and serializer
qualification, and use the same values on its domain host:

```json
{
  "EventStore": {
    "Snapshots": {
      "ActorQualifications": [
        {
          "Domain": "orders",
          "AggregateType": "OrderAggregate",
          "ProfileId": "orders-fold-v1",
          "ParityEvidenceId": "orders-parity-v1",
          "Limits": {
            "MaximumCaptureWorkspaceBytes": 4194304,
            "MaximumPreCommandStateGraphBytes": 65536,
            "MaximumWorkingStateGraphBytes": 65536,
            "MaximumDetachedEventGraphBytes": 65536,
            "MaximumEventCount": 8,
            "MaximumEventBytes": 16384,
            "MaximumStateJsonBytes": 16384,
            "MaximumDomainParsedStateGraphBytes": 524288,
            "MaximumEscapedWireStateBytes": 98306,
            "MaximumActorParsedStateBytes": 16384,
            "MaximumActorParsedGraphBytes": 524288,
            "MaximumCanonicalStateMeasurementBytes": 16384,
            "MaximumCanonicalEnvelopeBytes": 20480,
            "MaximumNodeCount": 2048,
            "MaximumDepth": 16,
            "MaximumSerializerScratchBytes": 2097152,
            "MaximumSimultaneousLiveBytes": 4194304,
            "MaximumActorWorkspaceBytes": 4194304
          }
        }
      ]
    }
  }
}
```

Standard configuration providers also support these values, for example
`EventStore__Snapshots__ActorQualifications__0__Domain`. Configuration does not
prove that its parity evidence is true, create a domain-side bounded producer,
enroll a state type, or change snapshot intervals. The deployment owner must
complete the domain qualification first. The actor still checks serializer
support, exact profile identity, state readability/digest, and every finite bound
before staging a snapshot.

Existing `EventStoreAggregate<TState>` subclasses can opt into capture by
overriding the protected `FoldedSnapshotCapture` property with their reviewed
`FoldedSnapshotCaptureProfile<TState>`. They retain convention discovery,
reflection command dispatch, synchronous replay and asynchronous replay. Its
default is `null`; implementing the capture interface does not confer eligibility.
The shared bounded engine is also used by `DomainProcessorBase<TState>`.
Applications still provide their complete detached-state copier and bounded V1
event serializers, and may use the existing `SnapshotCapture` declaration for
typed input isolation. Failed optional capture leaves a valid ordinary event
batch intact, and caller cancellation remains a failure rather than snapshot
evidence. The isolated
[aggregate fixture](../../tests/Hexalith.EventStore.FoldedSnapshotFixture/FoldedOrderAggregate.cs)
and [router/parity controls](../../tests/Hexalith.EventStore.DomainService.Tests/FoldedAggregateCaptureTests.cs)
exercise that API with mutable collections, lifecycle, rejection and no-op paths;
they are SDK examples, not consuming-module qualification.

The declaration must reserve the built-in writer buffer, encoder scratch, and depth stack before optional serialization, including envelope probes and measurements. A positive scratch limit alone is insufficient; limits below the required serializer capacity skip automatic capture and refuse manual creation before reconstruction. Fixed output capacity bounds library-owned serialization growth while trusted callbacks remain part of the reviewed deployment contract.

The actor serializer must write compact JSON and support the version-1 snapshot envelope. Both writers measure the folded state and final envelope before staging; unprotected and legacy no-op envelopes must fit within folded-state bytes plus 4096 bytes. A legacy or malformed snapshot never supplies stream authority on its own.

> **Warning:** Setting `DefaultInterval` below `10` will cause a validation error at startup. Low intervals increase state store write volume.

### Command Status

Command status entries allow clients to poll for the outcome of submitted commands. Entries are ephemeral and expire after the configured TTL.

Configuration section: `EventStore:CommandStatus`

| Setting | Type | Default | Description |
|---------|------|---------|-------------|
| `TtlSeconds` | int | `86400` | Time-to-live for status entries in seconds (default: 24 hours) |
| `StateStoreName` | string | `"statestore"` | DAPR state store component name for status persistence |

```json
{
  "EventStore": {
    "CommandStatus": {
      "TtlSeconds": 43200,
      "StateStoreName": "commandstatus"
    }
  }
}
```

### Command Concurrency

EventStore retries optimistic concurrency conflicts that occur while committing actor state before the `EventsStored` checkpoint. Each retry rehydrates the latest aggregate state and invokes the domain service again. Conflicts after `EventsStored` are not retried because events are already committed and must not be persisted again.

Configuration section: `EventStore:CommandConcurrency`

| Setting | Type | Default | Description |
|---------|------|---------|-------------|
| `MaxPersistenceConflictRetries` | int | `1` | Number of automatic retries after a state-store persistence conflict before the command is rejected with `ConcurrencyConflict` |

```json
{
  "EventStore": {
    "CommandConcurrency": {
      "MaxPersistenceConflictRetries": 2
    }
  }
}
```

> **Warning:** Values must be between `0` and `10`. A value of `0` disables automatic persistence-conflict retries and surfaces the first conflict as HTTP `409`.

### Projection Dispatch Redelivery

Named projection handlers may retain domain-owned dispatch ledgers for the same bounded interval in which
EventStore supports durable redelivery. Configure that shared horizon under
`EventStore:ProjectionDispatch`; the default is 24 hours.

| Setting | Type | Default | Description |
|---------|------|---------|-------------|
| `RedeliveryWindow` | TimeSpan | `1.00:00:00` | Minimum retention horizon for domain-owned ephemeral dispatch ledgers. Must be positive and at least `RetryMaxDelay + RetryLeaseDuration`. |

```json
{
  "EventStore": {
    "ProjectionDispatch": {
      "RedeliveryWindow": "1.00:00:00"
    }
  }
}
```

Handlers can consume the validated `ProjectionDispatchOptions` value and pass this duration to
`IReadModelExpiringStore` or an ephemeral `ReadModelBatchOperation`. Platform delivery receipts remain a
separate correctness boundary and are not expired by this setting.

### Trusted Idempotency Admission

Opaque command idempotency is opt-in per deployment and per command type. Configuration supplies only the protected digest-key boundary; a server-owned adapter supplies operation authority and canonical intent after authentication, current authorization, and validation.

Configuration section: `EventStore:IdempotencyAdmission`

| Setting | Type | Default | Description |
| ------- | ---- | ------- | ----------- |
| `Enabled` | bool | `false` | Enables protected opaque-key admission. Commands without `idempotencyKey` retain the ordinary command path. |
| `RequireLegacyInventory` | bool | `false` | Set `true` for upgrades until every presented legacy key is inventoried. Missing or unsafe evidence then fails closed as `idempotency_unsafe_legacy_state`. Leave `false` only when a clean-install assertion is valid. |
| `ActiveDigestKeyVersion` | string | `""` | Sole writer key version for new protected aliases. Required when enabled. |
| `ReaderDigestKeyVersions` | string[] | `[]` | Ordered retained versions used to discover and promote existing authority before creating active-version state. Must be named, distinct, and exclude the active version. |
| `DigestKeySource` | enum | `Configuration` | `DaprSecret` for deployed environments; `Configuration` is for local development and tests only. |
| `DigestKeySecretStoreName` | string | `""` | Canonical DAPR secret-store component name (`openbao`) used by `DaprSecret`. |
| `DigestKeySecretName` | string | `""` | Store-relative logical secret map (for example `eventstore/idempotency-digest-keys`) containing `generation` plus one Base64 value per configured version. |
| `DigestKeySecretGeneration` | string | `""` | Required non-secret generation marker; a mismatch fails closed without exposing secret data. |
| `DigestKeyCacheMaxAgeSeconds` | int | `300` | Bounded in-memory cache lifetime in seconds (must be positive and strictly shorter than `DigestKeyRotationOverlapSeconds`). |
| `DigestKeyRotationOverlapSeconds` | int | `900` | Planned digest-key rotation overlap window in seconds. |
| `DigestKeys:{version}` | string | — | Base64 key material for the local `Configuration` source. Exactly one key of at least 32 decoded bytes is required per active/reader version. Forbidden with `DaprSecret`. |

Production example (key values live in the OpenBao DAPR secret store, not JSON):

```json
{
  "EventStore": {
    "IdempotencyAdmission": {
      "Enabled": true,
      "RequireLegacyInventory": true,
      "ActiveDigestKeyVersion": "2026-07",
      "ReaderDigestKeyVersions": [ "2026-01" ],
      "DigestKeySource": "DaprSecret",
      "DigestKeySecretStoreName": "openbao",
      "DigestKeySecretName": "eventstore/idempotency-digest-keys",
      "DigestKeySecretGeneration": "generation-12",
      "DigestKeyCacheMaxAgeSeconds": 300,
      "DigestKeyRotationOverlapSeconds": 900
    }
  }
}
```

Register exactly one trusted adapter for every command type that accepts `idempotencyKey`:

```csharp
builder.Services.AddIdempotencyIntentAdapter<IncrementCounterIdempotencyAdapter>();
```

The adapter fixes `CommandType`, adapter ID, operation ID, descriptor version, and `IdempotencyReplayRetentionTier`; callers cannot override them. It returns the canonical target, normalized semantic JSON/options, policy version, and any behavior-affecting delegated or credential scope. It must exclude correlation IDs, bearer/provider tokens, clocks, traces, delivery attempts, and retry metadata. Unknown or duplicate adapters fail closed before admission-state access.

#### Closed legacy inventory operation

An upgrade may set `RequireLegacyInventory=true` only with a tenant-scoped, versioned inventory process. Register every supported self-describing aggregate-local source entry under one `InventoryId` and positive `InventoryVersion`, then close the manifest with the exact entry count, the complete scanned digest-key-version set, and the canonical manifest digest. The digest binds tenant/source identity, source schema and evidence, protected aliases, retention tier, consumption/observation/expiry timestamps, exact logical result, execution identities, and inventory/migration identity; mutable migration phase and target checkpoints are deliberately separate. Closure is immutable: an open, missing, mismatched, unknown-version, corrupt, or unscanned-key-version manifest never proves absence, and admission remains `idempotency_unsafe_legacy_state`. A closed manifest may classify a missing protected alias as `NoLegacy` only when that alias's digest-key version is in the closed scan set; an unclosed manifest may not.

`RequireLegacyInventory=false` is the explicit clean-install policy. Use it only when the deployment has never admitted legacy aggregate-local keys. It is not an emergency bypass for incomplete scans, interrupted upgrades, unavailable state, or reconciliation failures.

Migration is crash-resumable and ordered: prepare a non-executable target, verify its hash-bound acknowledgement, persist the payload-free aggregate-source redirect, establish the pinned target as the tenant directory authority, and finally activate the target. Each checkpoint is durable and bound to the tenant, inventory, migration, source evidence, protected aliases, and pinned target. Before the source redirect, an operator may roll back only the exact unactivated prepared target. The source redirect is the irreversible boundary; after it recovery is forward-only, retains the original source evidence, and must finish the already-pinned target even if digest rotation starts meanwhile. A `Migrated` marker is accepted only after the source redirect, target acknowledgement and activation, and canonical directory are independently reproved.

An exact source whose replay interval already elapsed migrates directly to the fence-free expiry tombstone and never becomes replayable or executable. Tenant deletion serializes against migration and the existing 400-day/legal-hold governance retains inventory and alias references until final bounded purge. Do not retire a digest reader while any migration checkpoint or lifecycle reference names it.

Inventory and reconciliation tooling must emit only bounded classifications and non-secret schema, inventory, migration, and phase identifiers. Never include an opaque key, canonical intent, digest-key material, raw aggregate state key, verification/digest values, or protected result payload in logs, traces, metrics, errors, screenshots, or support evidence.

Retention is policy, not a configuration knob: mutation results remain replayable for 86,400 seconds and commit results use `completion.AddYears(7)`. Inclusive expiry atomically replaces live intent/result data with a metadata-only tombstone. Tombstones remain for the managed tenant lifetime, then for exactly 400 days after approved deletion entry. Legal hold persists the remaining interval and resumes it on release. Final purge is a bounded operator workflow; Story 4.8 adds no admin UI.

Digest-key rotation is additive. Deploy the new active version while retaining every referenced reader, allow the directory's prepare → redirect → pointer flip → activation protocol to converge, and remove a reader only after live records, tombstones, directory aliases, migration inventory, and legal-hold references all report zero. Removing referenced material is an invalid retirement and must be refused.

Invalid enabled configuration fails options validation at startup without printing key material. A missing, malformed, unavailable, or generation-mismatched runtime secret fails admission with support-safe metadata. Never place raw keys, protected digests, intent, fences, or secret-map values in configuration diagnostics or support output.

### Domain Services

Domain services are the aggregate processors that handle commands and produce events. They are resolved by static registrations first, then by an opt-in DAPR configuration store, and finally by convention. The version field in registrations enables running multiple versions of the same domain service simultaneously - see [Event Versioning - Domain Service Version Routing](../concepts/event-versioning.md#domain-service-version-routing) for deployment patterns and rollback strategy.

Configuration section: `EventStore:DomainServices`

| Setting | Type | Default | Description |
|---------|------|---------|-------------|
| `ConfigStoreName` | string? | `null` | Optional DAPR configuration store component name. Config-store routing is opt-in; omit or set `null` to skip DAPR configuration lookup. |
| `InvocationTimeoutSeconds` | int | `5` | Timeout in seconds for DAPR sidecar service invocation calls |
| `MaxEventsPerResult` | int | `1000` | Maximum number of events a single domain operation can produce |
| `MaxEventSizeBytes` | int | `1048576` | Maximum size of a single event in bytes (default: 1 MB) |
| `Registrations:{key}` | object | - | Static domain service registrations keyed by one of the supported exact or wildcard formats below |

Resolver precedence is a documented runtime contract:

1. exact static registration keyed by `tenant:domain:version`
2. exact static registration keyed by `tenant|domain|version`
3. pipe wildcard static registration keyed by `*|domain|version`
4. sanitized wildcard static registration keyed by `wildcard_{domain}_{version}`
5. opt-in DAPR config-store lookup when `ConfigStoreName` is non-empty
6. convention fallback: `AppId = domain`, `MethodName = "process"`

Supported static registration key formats:

- Canonical exact: `tenant:domain:version`. This is the resolver's canonical key, but `:` is a hierarchy separator in .NET configuration sources, so it is not recommended for JSON or environment-variable configuration.
- Config-friendly exact: `tenant|domain|version`. This is the recommended exact-registration key for JSON, in-memory, and dictionary-backed configuration sources where colons split sections.
- Pipe wildcard: `*|domain|version`. This registers one service for every tenant of a domain/version. Use it in JSON, in-memory, or dictionary-backed configuration sources; `*` and `|` are not portable environment-variable name characters. Example: `*|party|v1`.
- Sanitized wildcard: `wildcard_{domain}_{version}`. This Kubernetes ConfigMap data-key-friendly wildcard form is safe while domains exclude `_` and versions match `^v[0-9]+$`. It is portable as an environment variable name only when the domain itself contains no hyphen. Example: `wildcard_party_v1`.

Each registration entry has:

| Field | Type | Description |
|-------|------|-------------|
| `AppId` | string | DAPR app-id of the service hosting this domain |
| `MethodName` | string | Method name to invoke on the service |
| `TenantId` | string | Tenant identifier |
| `Domain` | string | Domain name |
| `Version` | string | Domain version |

```json
{
  "EventStore": {
    "DomainServices": {
      "InvocationTimeoutSeconds": 10,
      "MaxEventsPerResult": 500,
      "MaxEventSizeBytes": 524288,
      "Registrations": {
        "tenant-a|orders|v1": {
          "AppId": "order-service",
          "MethodName": "process",
          "TenantId": "tenant-a",
          "Domain": "orders",
          "Version": "v1"
        }
      }
    }
  }
}
```

To enable dynamic config-store routing, add `ConfigStoreName` explicitly and deploy a matching DAPR configuration component. If the component is absent or unavailable, the resolver falls through to convention routing only after static registrations miss.

### Typed Reminders

A domain service that calls `AddEventStoreReminders<TSource>()` binds `EventStore:Reminders`. The contract, callback admission, readiness, and operator runbook are described in [Typed reminder reconciliation](typed-reminders.md).

Configuration section: `EventStore:Reminders`

| Setting | Type | Default | Description |
|---------|------|---------|-------------|
| `ActorTypeName` | string | none; required | Dapr actor type of the reminder actor. It must be unique to one application, because actor types are global under Dapr placement, and it scopes every persisted reminder key |
| `StateStoreName` | string | `"statestore"` | State store for reminder witnesses, index, and dispositions |
| `Workload` | string? | `DAPR_APP_ID`, then the application name | Workload named in trusted-effect submissions. Set it explicitly to the submitting assertion's caller identity when `EventStore:DomainService:AppId` or `Authentication:WorkloadIssuer:Workload` is set, because this default reads neither setting. `AddEventStoreDomainModule` sets `EventStore:DomainService:AppId` but not `DAPR_APP_ID`, so an Aspire-composed reminder host must set `EventStore__Reminders__Workload` to its Dapr app ID |
| `Purposes:{kind}` | string | none | Named delegated purpose for `works.date-resume.v1` or `works.expiry.v1`. A kind without a purpose is denied at callback admission |
| `ReconciliationEnabled` | bool | `true` | Runs the periodic reconciler |
| `ReconciliationInterval` | TimeSpan | `00:05:00` | Normal interval, including capacity-only incompleteness and retained unresolved outcomes |
| `RetryInitialDelay` | TimeSpan | `00:00:30` | First submission retry delay; incomplete scans or failed candidate convergence wait the minimum of this and `ReconciliationInterval` |
| `RetryMaxDelay` | TimeSpan | `00:15:00` | Longest retry delay, and the period of every armed reminder. It and the two delays above must not exceed 4294967294 milliseconds |
| `MaxCandidatesPerTenant` | int | `10000` | A full tenant index fails registration closed and degrades readiness while scans keep the normal interval |
| `IndexWriteAttempts` | int | `8` | Compare-and-swap budget for one index update |

Validation requires `ActorTypeName` to match `[A-Za-z][A-Za-z0-9_-]{0,63}` and
`StateStoreName` to be non-blank. `IndexWriteAttempts` must be 1–100 and
`MaxCandidatesPerTenant` at least 1. `ReconciliationInterval` and
`RetryInitialDelay` must be positive; `RetryInitialDelay` must not exceed
`RetryMaxDelay`. All three delays are bounded to 4294967294 milliseconds.
Every configured purpose must be non-blank and belong to one of the two
reminder kinds above.

Incomplete scans or candidate convergence that throws shorten the next pass
delay to the minimum of `RetryInitialDelay` and `ReconciliationInterval`.
Capacity alone keeps the normal interval. Retained `Unresolved` or
`Quarantined` convergence outcomes degrade readiness without making the scan
incomplete; a null stream fold with durable work retains its witnesses and
discovery and keeps the normal interval.

### Subscriber Delivery

A domain service that consumes events through `AddEventStoreDomainEvents` binds `EventStoreDomainEventsOptions` from `EventStore:SubscriberDelivery`. The application limits decide exhaustion; Dapr inbound retries stay unbounded and no broker dead-letter route is used.

Register domains from one contract assembly in a single consumer. Each callback uses the same registered handlers and policy with an independent marker store. A multi-domain registration requires conventional topic and callback names, the sidecar channel, matching CloudEvent headers and an envelope from that exact domain, including during Development.

```csharp
services.AddEventStoreDomainEvents(typeof(WorkItemCreated).Assembly, options =>
{
    options.TopicName = "work.events";
    options.SubscriptionRoute = "/work/events";
    options.AddDomainSubscription("work-tree");
});
services.AddDaprEventStoreDomainEventMarkerStore();
```

The example binds `work.events` to `/work/events` and `work-tree.events` to `/work-tree/events`. `AddDomainSubscription` is code-only (not bound from `EventStore:SubscriberDelivery`) and admits at most 16 additional domains. Enroll both callbacks in the route catalog. When using declarative subscriptions, provision both broker routes. For tenant-scoped publishers, configure matching `EventStore:Publisher:TopicOverrides`. Keep the existing single-domain registration for custom route names or custom marker providers. A multi-domain host must map the entire SDK subscription set together. Startup rejects conflicting callbacks before adding any routes. Because all enrolled domains share one event-type registry, handler set and `PayloadAggregateIdPropertyName`, handlers that can receive the same event type from multiple domains must inspect `context.Domain`, and enabling `PayloadAggregateIdPropertyName` requires every subscribed domain's events to expose that property. When using the built-in Development poison sink, enroll every additional domain on the same Operations host.

A confirmed no-effect failure can release the delivery fence for retry only if no earlier handler completed. An ambiguous handler failure keeps the fence. Preserve the existing component, app ID, topic, route and marker prefix on upgrade so retained primary deliveries keep their marker identity.

After the handler and marker complete for an admitted live CloudEvent during the current request, middleware can read `context.Features.Get<EventStoreSubscriptionProcessed>()` after awaiting the next delegate. The request feature is at-most-once and carries only `Topic`, `Route` and `Tenant`. Duplicate acknowledgements (including retries that finish a previously dispatched marker after a crash), unwrapped Development deliveries, poison capture, skips, retries that fail, and operator replays leave it absent.

Configuration section: `EventStore:SubscriberDelivery`

| Setting | Type | Default | Description |
|---------|------|---------|-------------|
| `MaximumDeliveryAttempts` | int | `10` | Failed deliveries recorded before a bound poison sink captures the event. Must be 1–1000 and equal the Operations `MaximumDeliveryAttempts` |
| `MaximumDeliveryAge` | TimeSpan? | none | Age after the event timestamp beyond which handlers no longer run; a bound poison sink then captures the delivery. Must be positive and at most 365 days |
| `AcknowledgedSkips` | flags | `None` | Skips acknowledged without capture: `UnknownEventType`, `NoHandlers`, `AggregateMismatch`. Each also needs the matching entry in the committed route catalog |
| `DevelopmentMarkerCapacity` | int | `10000` | Maximum in-memory markers per configured subscription, including active and ambiguous attempts. The oldest completed marker is evicted first under pressure. Development and tests only |
| `DevelopmentMarkerRetention` | TimeSpan | `1.00:00:00` | Maximum age of a completed in-memory marker. Capacity pressure can evict it sooner. Development and tests only |
| `DevelopmentOperationsAppId` | string? | none | Development only: binds the isolated Operations poison sink to this Dapr app ID |

Outside Development a delivery needs a durable marker store and the forwarded `cloudevent.*` headers that `UseEventStoreDomainService()` configures.

> **Operator note (broker-qualification fixture):** The hash-pinned Story 3.21 broker-qualification catalog (`deploy/dapr/qualification/subscriptions.yaml`, scoped exclusively to the disposable `qualification-consumer` probe app-id) intentionally retains `deadLetterTopic: qualification.quarantine` (on `qualification-poison`) and `deadLetterTopic: qualification.quarantine-denied` (on `qualification-failed-diversion`). The qualification runner (`tools/qualify-dapr-brokers.py`) generates a bounded inbound resiliency policy (`maxRetries: 2`, `200ms` constant) specifically to prove broker quarantine durability and denied-diversion fail-closed recovery; do not copy those `deadLetterTopic` routes or bounded inbound retry policies into runtime EventStore subscriber topologies.

### Operations Dead-Letter Recovery

`Hexalith.EventStore.Operations` binds `EventStoreOperations`. Subscriber recovery is isolated and non-production until the AD-31 gates are met.

| Setting | Type | Default | Description |
|---------|------|---------|-------------|
| `IsolatedSubscriberRecovery` | bool | `false` | Development only: maps the subscriber observation route and enables retry, skip and archive |
| `LiveTopicName` | string | `"work.events"` | The primary live topic admitted by this workload |
| `AdditionalSubscriberDomains` | string[] | `[]` | Up to 16 distinct additional domains on the same isolated Development subscriber. Each receives its own drain actor and replay method |
| `MaximumDeliveryAttempts` | int | `10` | Attempt budget agreed with the subscriber; a different subscriber value is refused. Must be 1–1000 |

For the example above, enable isolated recovery on one Development Operations host and configure `EventStoreOperations:AdditionalSubscriberDomains:0` as `work-tree`. Keep the primary drain at `deadletter.work.events`. The additional actor `deadletter.work-tree.events` retains failed deliveries observed over the authenticated subscriber channel and replays only to `work-tree/events` on the configured subscriber. Grant both replay methods to the same Operations caller. This adds no raw capture endpoint or broker dead-letter topic. On existing authenticated Operations count, list and action requests, `?liveTopic=work-tree.events` selects the additional drain (the Admin API does not forward `liveTopic`). Omitting it selects the primary drain. Tenant authorization and cursor scopes still apply. Keep the same topic selector across list pages and action retries. The primary drain retains its existing operation IDs. Additional drains return distinct operation IDs even for identical tenant, operator and message IDs. Removing a domain from `AdditionalSubscriberDomains` prevents its drain actor from activating until re-added. Custom `IDeadLetterReplayTransport` implementations must implement `DeliverScopedAsync` to replay additional drains (the built-in Operations host transport supports it).

The Admin `GET api/v1/admin/dead-letters/count` endpoint requires the ReadOnly role. A caller without the Admin role sees only its single tenant grant or a named granted tenant, and `detailed=true` returns the count with the oldest failure age.

### OpenAPI

Controls the Swagger UI endpoint for exploring the Command API interactively.

Configuration section: `EventStore:OpenApi`

| Setting | Type | Default | Description |
|---------|------|---------|-------------|
| `Enabled` | bool | `true` | Enable the `/swagger` endpoint. Set to `false` in production if you do not want API documentation exposed |

```json
{
  "EventStore": {
    "OpenApi": {
      "Enabled": false
    }
  }
}
```

This public Command API setting does not control Admin discovery. The Admin host uses a separate, fail-closed gate.

### Admin OpenAPI

Controls whether the Admin host maps OpenAPI and Swagger UI. Discovery is a local-development aid and is independent from `EventStore:OpenApi`.

Configuration section: `EventStore:Admin:OpenApi`

| Setting | Type | Default | Description |
|---------|------|---------|-------------|
| `Enabled` | bool | `false` | Maps `/openapi/v1.json` and `/swagger/*` only when the Admin host environment is `Development` **and** this value is `true`. Production never maps those routes, even when the setting is `true`. Development `appsettings.Development.json` sets it `true` for local use. |

```json
{
  "EventStore": {
    "Admin": {
      "OpenApi": {
        "Enabled": true
      }
    }
  }
}
```

Anonymous callers outside Development can reach only `/health`, `/alive`, and `/ready`. Validate Admin discovery with those probes plus the unmapped `/openapi/v1.json` and `/swagger` 404s; do not treat a configured `true` value as a Production surface.

## Authentication and JWT

Authentication settings configure how the Command API validates incoming JWT tokens. You must provide either an OIDC `Authority` (for production) or a `SigningKey` (for development and testing). `Issuer` and at least one audience across `Audience` and `ValidAudiences` are always required.

Configuration section: `Authentication:JwtBearer`

| Setting | Type | Default | Description |
|---------|------|---------|-------------|
| `Authority` | string | `""` | OIDC authority URL (e.g., `https://keycloak.example.com/realms/hexalith`). Used in production for automatic key discovery |
| `Audience` | string | `""` | Primary accepted JWT audience. Optional when `ValidAudiences` supplies at least one non-blank value |
| `ValidAudiences` | string[] | `[]` | Alternative or additional accepted audiences. Every entry must be non-blank; when `Audience` is empty, the first entry becomes the primary audience |
| `Issuer` | string | `""` | Expected JWT issuer claim. **Required** |
| `AllowedAlgorithms` | string[] | `[]` | Explicit signing-algorithm allow-list. Authority mode requires a non-empty asymmetric subset (for example, `RS256`); symmetric mode accepts an empty list or exactly `HS256` |
| `SigningKey` | string | `""` | Symmetric signing key for development/testing. Must be at least 32 UTF-8 bytes for HS256 |
| `RequireHttpsMetadata` | bool | `true` | Require HTTPS when fetching OIDC metadata. Set to `false` only for local development |
| `AllowInsecureSymmetricKey` | bool | `false` | Explicit legacy exception for symmetric validation outside Production and Development; emits a redacted warning. Production always rejects symmetric mode |

```json
{
  "Authentication": {
    "JwtBearer": {
      "Authority": "https://keycloak.example.com/realms/hexalith",
      "Audience": "hexalith-eventstore",
      "Issuer": "https://keycloak.example.com/realms/hexalith",
      "AllowedAlgorithms": [ "RS256" ],
      "RequireHttpsMetadata": true
    }
  }
}
```

> **Warning:** Never commit a `SigningKey` to source control. Use environment variables or a secret manager for production deployments. See the [Security Model](security-model.md) for the full authentication flow.

**Validation rules:**

- Exactly one of `Authority` or `SigningKey` must be set
- `Issuer` and at least one non-blank primary/additional audience are always required
- When `Authority` is set, the system uses OIDC discovery to fetch signing keys automatically
- Authority mode requires a non-empty `AllowedAlgorithms` subset of the supported asymmetric algorithms; there is no production default
- Symmetric mode accepts an empty `AllowedAlgorithms` list or exactly `HS256`; all other values are rejected
- Authority URIs must be absolute and contain no user information, query, or fragment. Explicit and discovered token endpoints must be absolute URIs without user information or fragment; a standards-compliant fixed query is allowed. An HTTP authority or token endpoint is accepted only in Development and only when `RequireHttpsMetadata=false`; outside Development all endpoints must use HTTPS and HTTPS metadata cannot be disabled
- When `SigningKey` is set, it must be at least 32 UTF-8 bytes. Production always rejects symmetric mode; outside Production and Development it additionally requires `AllowInsecureSymmetricKey=true`

### Internal Dapr callers

Configuration section: `Authentication:DaprInternal`

| Setting | Type | Default | Description |
|---------|------|---------|-------------|
| `AllowedCallers` | string[] | `[]` | Exact, case-sensitive workload identities admitted by the `DaprInternal` scheme from the signed `azp` claim of the `X-Hexalith-Workload-Assertion` JWT. The `dapr-caller-app-id` header is only cross-checked and never authenticates. Empty admits no internal caller |
| `Audience` | string | `"eventstore"` | Audience the workload assertion must target |
| `MaximumLifetimeSeconds` | int | `300` | Longest accepted `iat`-to-`exp` assertion lifetime |

An internal caller also needs a valid `dapr-api-token` header that matches `APP_API_TOKEN` (see [Environment Variables](#dapr)), and its assertion must grant the requested operation. The assertion is validated with the `Authentication:JwtBearer` issuer, keys, and algorithms. This is a breaking upgrade step for existing Staging and Production deployments. The trusted-effect endpoint `POST /api/v1/trusted-effects` accepts only this scheme with the `eventstore:trusted-effect` operation; its delegation and authority rules are described in [Trusted effect submission](trusted-effects.md). See [Internal Workload Assertions](security-model.md#internal-workload-assertions).

Domain services bind the same settings from `Authentication:Workload`. There, `Audience` defaults to `EventStore:DomainService:AppId` and `AllowedCallers` defaults to `["eventstore"]`.

### Outbound workload assertions

Configuration section: `Authentication:WorkloadIssuer` (EventStore gateway, and any domain service that submits trusted effects)

| Setting | Type | Default | Description |
|---------|------|---------|-------------|
| `Workload` | string | `"eventstore"` on EventStore; `EventStore:DomainService:AppId` on a domain service | Workload identity (`azp`) placed in symmetric-mode assertions. On a symmetric-mode reminder host, it must equal `EventStore:Reminders:Workload`; in authority mode, `EventStore:Reminders:Workload` must equal the client token's `azp` |
| `ClientId` | string | (none) | Confidential, service-account-only OIDC client used with the client-credentials grant in authority mode. Its `azp` must be the workload identity the receivers allow-list. Required on EventStore in authority mode: EventStore fails startup without it |
| `ClientSecret` | string | (none) | Client secret for Development/Aspire configuration channels; forbidden inline when `ClientSecretStoreName` is set |
| `ClientSecretStoreName` | string | (none) | Canonical DAPR secret-store component name (`openbao`) for production OIDC workload credentials (AD-24/AD-36) |
| `ClientSecretName` | string | (none) | Store-relative logical secret name (for example `eventstore/oidc-workload-client`) containing `generation`, `clientId`, and `clientSecret` |
| `ClientSecretGeneration` | string | (none) | Optional pinned non-secret generation marker validated on retrieval |
| `ClientSecretCacheMaxAgeSeconds` | int | `300` | Bounded in-memory cache lifetime in seconds (must be strictly shorter than `ClientSecretRotationOverlapSeconds`) |
| `ClientSecretRotationOverlapSeconds` | int | `1800` | Planned OIDC client credential overlap window in seconds |
| `TokenEndpoint` | string | (discovered) | Explicit token endpoint; otherwise discovered from `Authentication:JwtBearer:Authority`. Must be HTTPS outside `Development`. A discovered endpoint is reused only after it passes the same check |
| `AudienceScopePrefix` | string | `"eventstore-audience."` | Prefix of the scope that grants one receiving audience; the audience follows it |
| `OperationScopePrefix` | string | `"eventstore-operation."` | Prefix of the scope that grants one operation; the operation follows it with each `:` replaced by `.` |
| `LifetimeSeconds` | int | `120` | Lifetime of locally signed symmetric-mode assertions, capped at 300 |

In authority mode, every (audience, operation) pair is its own token, requested with `scope=<AudienceScopePrefix><audience> <OperationScopePrefix><operation>` and cached per pair until shortly before it expires. A token whose `aud` is not exactly the requested audience, or whose `eventstore:operation` is not exactly the requested operation, is discarded (event `5511`, reasons `token-audience-mismatch` or `token-operation-mismatch`); the call then leaves without an assertion and its receiver denies it. The authority must therefore grant no audience or operation by default; see [External identity provider constraints](security-model.md#external-identity-provider-constraints).

When no assertion can be obtained, EventStore logs event `5541` and the domain service denies the unasserted call.

### Projection notification transport

`EventStore:ProjectionChanges:Transport=Direct` is the default and only supported value. EventStore uses the canonical public tenant to invoke the ETag actor via its Dapr proxy and then broadcasts a bounded SignalR hint. Invalid and reserved tenant IDs are rejected before the actor call or broadcast.

`PubSub` fails startup with a migration message in every environment, regardless of signing mode or custom issuers. Set the value to `Direct` (environment variable `EventStore__ProjectionChanges__Transport`) and remove any stale projection notification subscription resources, including exact-topic subscriptions that target `/projections/changed`. Legacy `PubSubName`, `ProvenanceAudience`, and `AllowedPublishers` settings remain for compatibility but do not participate in Direct delivery. Keep your domain-event pub/sub resources. The optional [SignalR Redis backplane](../operations/redis-signalr-channel-isolation.md) remains available for supported multi-instance use.

`EventStore:ProjectionChanges:PubSubName` and `EventStore:ProjectionChanges:ProvenanceAudience` must still be nonblank if configured. Omit those overrides to use their defaults (`pubsub` and `eventstore`, respectively) instead of setting them to empty strings.

### Published UI token acquisition

The AppHost configures the sample and Admin UIs as distinct external service identities. Each UI
requires an explicit grant profile and scope:

| AppHost input | Required values |
|---------------|-----------------|
| `Authentication:JwtBearer:SampleUi:GrantType` | Exactly `password` or `client_credentials` |
| `Authentication:JwtBearer:SampleUi:Scope` | Non-blank provider scope |
| `Authentication:JwtBearer:AdminUi:GrantType` | Exactly `password` or `client_credentials` |
| `Authentication:JwtBearer:AdminUi:Scope` | Non-blank provider scope |
| `Authentication:JwtBearer:TokenEndpoint` | Optional explicit HTTPS endpoint (HTTP only in Development); a fixed query is allowed. When absent, OIDC discovery is used and its `issuer` must match `Authority` |
| `Authentication:JwtBearer:AudienceParameterName` / `AudienceParameterValue` | Optional pair; the name is exactly `audience` or `resource`. Omit both when the provider does not require this non-standard field |

Each profile always receives its own `Parameters__external-*-auth-client-id`. A `password` profile
also receives the matching `username` and `password` secret parameters; a `client_credentials`
profile receives only its matching `client-secret` parameter. Supply those values from deployment
secrets or an ephemeral publisher environment. The token request sends only fields valid for the
selected profile, preserves opaque password/secret bytes, rejects blank token responses, and never
shares the Admin credential resource with the sample UI.

## Fluent Client SDK Configuration

The fluent client SDK provides a programmatic API for registering domain services. Configuration follows a 5-layer cascade where each layer can override the previous one. This cascade is what enables zero-code-change backend swapping — convention defaults handle the common case, and you only override what differs per environment.

### 5-Layer Configuration Cascade

Settings are resolved in this order (lowest to highest priority):

| Priority | Layer | Source | Example |
|----------|-------|--------|---------|
| 1 (lowest) | Convention defaults | `NamingConventionEngine` | State store: `{domain}-eventstore`, topic: `{domain}.events` |
| 2 | Global code options | `EventStoreOptions` in `AddEventStore()` | `options.DefaultStateStoreSuffix = "store"` |
| 3 | Domain self-config | `OnConfiguring()` override in aggregate | Per-aggregate resource naming |
| 4 | External config | `appsettings.json` section | Environment-specific overrides without code changes |
| 5 (highest) | Explicit override | `ConfigureDomain()` callback | Test or special-case overrides |

This means you can define sensible defaults in code (layers 1-3) and override them per environment using external configuration (layer 4) — no rebuild required.

### EventStoreOptions (Global)

These options apply to all domains unless overridden at the domain level.

| Setting | Type | Default | Description |
|---------|------|---------|-------------|
| `EnableRegistrationDiagnostics` | bool | `false` | Log detailed registration information at startup for debugging discovery issues |
| `DefaultStateStoreSuffix` | string | `"eventstore"` | Suffix appended to domain name for state store names. Produces `{domain}-eventstore` |
| `DefaultTopicSuffix` | string | `"events"` | Suffix appended to domain name for topic names. Produces `{domain}.events` |

```csharp
builder.Services.AddEventStore(options =>
{
    options.EnableRegistrationDiagnostics = true;
    options.DefaultStateStoreSuffix = "store";
    options.DefaultTopicSuffix = "evt";
});
```

### EventStoreDomainOptions (Per-Domain)

Per-domain options override the convention-based resource naming for a specific domain. All properties are nullable — `null` means "use convention default."

| Setting | Type | Default | Description |
|---------|------|---------|-------------|
| `StateStoreName` | string? | `null` | Override the state store component name for this domain |
| `TopicPattern` | string? | `null` | Override the topic naming pattern for this domain |
| `DeadLetterTopicPattern` | string? | `null` | Override the dead-letter topic naming pattern for this domain |

### External Configuration (Layer 4): `EventStore:Domains:{domain}`

Layer 4 lets you override per-domain settings from external configuration without recompiling. The section key is the resolved domain name from conventions/attributes.

Configuration section pattern: `EventStore:Domains:{domain}`

| Setting | Type | Default | Valid Values | Description |
|---------|------|---------|--------------|-------------|
| `StateStoreName` | string? | `null` | `null` or non-empty component name | Per-domain state store component override |
| `TopicPattern` | string? | `null` | `null` or non-empty topic pattern | Per-domain topic naming override |
| `DeadLetterTopicPattern` | string? | `null` | `null` or non-empty dead-letter topic pattern | Per-domain dead-letter topic override |

```json
{
  "EventStore": {
    "Domains": {
      "counter": {
        "StateStoreName": "counter-postgresql",
        "TopicPattern": "counter.v2.events",
        "DeadLetterTopicPattern": "deadletter.tenant-a.counter.v2.events"
      }
    }
  }
}
```

> **Note:** `EventStore:Domains:{domain}` is Layer 4 in the five-layer cascade, between `OnConfiguring()` (Layer 3) and `ConfigureDomain()` explicit overrides (Layer 5).

```csharp
builder.Services.AddEventStore(options =>
{
    options.ConfigureDomain<OrderAggregate>(domain =>
    {
        domain.StateStoreName = "orders-postgresql";
        domain.TopicPattern = "orders.v2.events";
    });
});
```

### Convention Engine Resource Names

The `NamingConventionEngine` generates resource names from domain metadata. Understanding these conventions helps you know when to override and when the defaults are sufficient.

| Resource | Convention | Example (domain: `counter`) |
|----------|-----------|------|
| State Store | `{domain}-{DefaultStateStoreSuffix}` | `counter-eventstore` |
| Topic | `{domain}.{DefaultTopicSuffix}` | `counter.events` |
| Dead-Letter Topic | `{DeadLetterTopicPrefix}.{tenant}.{domain}.{DefaultTopicSuffix}` | `deadletter.tenant-a.counter.events` |

## DAPR Infrastructure

Hexalith.EventStore uses five DAPR building blocks to abstract infrastructure concerns. DAPR component configuration is done through YAML files — not application settings — which is what enables zero-code-change backend swapping.

| Building Block | Purpose in Hexalith | Component Types |
|----------------|---------------------|-----------------|
| State Store | Actor state, event snapshots, command status tracking | `state.redis`, `state.postgresql`, `state.azure.cosmosdb` |
| Pub/Sub | Event distribution with per-tenant-per-domain topics | `pubsub.redis`, `pubsub.rabbitmq`, `pubsub.kafka`, `pubsub.azure.servicebus.topics` |
| Actors | Aggregate lifecycle management (turn-based concurrency) | Enabled via `actorStateStore: "true"` on the state store |
| Configuration | Optional domain service registration and dynamic config | `configuration.redis` |
| Resiliency | Retry, timeout, and circuit breaker policies | `Resiliency` resource |

> **Note:** DAPR component YAML is documented in full in the [DAPR Component Configuration Reference](dapr-component-reference.md). This section provides an overview — refer to that page for complete, copy-pasteable YAML examples per backend.

### Backend Compatibility by Environment

| Environment | State Store | Pub/Sub | Configuration |
|-------------|-------------|---------|---------------|
| Local development | Redis | Redis | Optional Redis |
| On-premise production | PostgreSQL | RabbitMQ or Kafka | Optional Redis |
| Azure cloud | Cosmos DB | Azure Service Bus | Optional Redis |

To swap backends, you change the DAPR component YAML files and (optionally) set environment variables for connection strings. No application code changes are needed. See the [Deployment Progression Guide](deployment-progression.md) for a detailed walkthrough.

The pub/sub backend matrix in [DAPR Component Configuration Reference](dapr-component-reference.md#pubsub-backends) labels each Redis, RabbitMQ, Kafka, and Azure Service Bus claim as proven, configured, documented-only, unsupported, or not proven. Do not infer live ordering, session, partition, or subscriber dead-letter proof from the presence of YAML alone.

## Environment Variables

Environment variables configure infrastructure connections and operational behavior. They are the primary mechanism for injecting secrets and environment-specific values in containerized deployments.

### OpenTelemetry

| Variable | Default | Description |
|----------|---------|-------------|
| `OTEL_EXPORTER_OTLP_ENDPOINT` | (empty) | OpenTelemetry OTLP exporter endpoint (e.g., `http://localhost:4317`). When set, metrics and traces are exported to the configured collector |

### DAPR

| Variable | Default | Description |
|----------|---------|-------------|
| `DAPR_HTTP_PORT` | (auto) | Override the DAPR sidecar HTTP port. Normally auto-assigned by DAPR |
| `DAPR_TRUST_DOMAIN` | `"hexalith.io"` | SPIFFE trust domain for mTLS between services |
| `DAPR_NAMESPACE` | `"hexalith"` | Kubernetes namespace used in DAPR access control policies |
| `APP_API_TOKEN` | (empty) | App-channel secret compared with the inbound `dapr-api-token` header. It proves only the sidecar channel; internal callers also need a workload assertion (see [Internal Dapr callers](#internal-dapr-callers)). **Breaking upgrade step:** on EventStore, required in every environment whenever `Authentication:DaprInternal:AllowedCallers` is non-empty. Otherwise internal callers receive `401` and `dapr-app-channel-token` readiness is Unhealthy. A domain service composed with `AddEventStoreDomainService()` also requires it outside `Development` and fails startup without it, before readiness is reported. The `eventstore-reminders-unresolved` check reports Unhealthy without the token outside `Development` as defense in depth for another composition that registers [typed reminders](typed-reminders.md). The receiving sidecar must hold the same token: `dapr.io/app-token-secret` on Kubernetes, or `APP_API_TOKEN` on self-hosted `daprd`. The value is compared in every environment; with no token configured, channel-protected routes are denied (`channel-unconfigured`), including in `Development` |

### Infrastructure

| Variable | Default | Description |
|----------|---------|-------------|
| `REDIS_HOST` | `"127.0.0.1:6379"` | Redis host and port for local Aspire DAPR components; use `"redis:6379"` inside Docker Compose |
| `REDIS_PASSWORD` | (empty) | Redis password. Leave empty for local development without auth |
| `EVENTSTORE_SIGNALR_REDIS` | (empty) | Optional SignalR Redis backplane connection string. Used as the fallback for `EventStore:SignalR:BackplaneRedisConnectionString` only when that option is `null` (see [SignalR Redis Backplane](#signalr-redis-backplane) for the full resolution order). Use `channelPrefix=...` here only for approved shared-Redis SignalR backplane exceptions; prefer a dedicated Redis per isolation boundary. |
| `POSTGRES_CONNECTION_STRING` | (N/A) | PostgreSQL connection string for production state store |
| `RABBITMQ_CONNECTION_STRING` | (N/A) | RabbitMQ connection string for production pub/sub |
| `SUBSCRIBER_APP_ID` | (N/A) | DAPR app-id of the event subscriber service (production pub/sub routing) |
| `OPS_MONITOR_APP_ID` | (N/A) | DAPR app-id of the operations monitor service (dead-letter routing) |

```bash
# Local development (Docker Compose)
export REDIS_HOST="redis:6379"
export REDIS_PASSWORD=""

# Production (Kubernetes)
export POSTGRES_CONNECTION_STRING="Host=db.internal;Database=eventstore;Username=<username>;Password=<password>"
export RABBITMQ_CONNECTION_STRING="amqp://<username>:<password>@rabbitmq.internal:5672"
export DAPR_TRUST_DOMAIN="mycompany.io"
export DAPR_NAMESPACE="production"
```

> **Warning:** Never hardcode secrets in environment variable files committed to source control. Use Kubernetes secrets, Azure Key Vault references, or your platform's secret management for production.

### SignalR Redis Backplane

Configuration section: `EventStore:SignalR`

| Setting | Type | Default | Description |
|---------|------|---------|-------------|
| `Enabled` | bool | `false` | Enables the `/hubs/projection-changes` SignalR hub and the SignalR projection-change broadcaster. |
| `BackplaneRedisConnectionString` | string? | `null` | Optional Redis connection string for the SignalR backplane. Must be either `null` (omit the key) or a non-empty value; an empty or whitespace-only value is rejected at startup by `ValidateSignalROptions`. |
| `MaxGroupsPerConnection` | int (>0) | `50` | Maximum SignalR projection groups a single client connection can join. Must be greater than zero; otherwise startup fails. |

**Resolution order for the SignalR Redis backplane endpoint:**

1. `EventStore:SignalR:BackplaneRedisConnectionString` is bound from any
   registered `IConfiguration` provider — `appsettings.json`, command-line,
   user-secrets, and environment variables of the form
   `EventStore__SignalR__BackplaneRedisConnectionString` (note the double
   underscores). Standard ASP.NET Core provider precedence applies.
2. If the bound value is `null`, the server falls back to the
   `EVENTSTORE_SIGNALR_REDIS` process environment variable, read directly via
   `Environment.GetEnvironmentVariable`.
3. If both inputs in step 1 and step 2 are `null`/unset, the SignalR backplane
   is disabled (single-instance mode).

There is no startup validation of the parsed StackExchange.Redis
`channelPrefix=...` value beyond what StackExchange.Redis itself parses. An
empty `channelPrefix=` segment in a connection string is silently treated as
no prefix.

For production, prefer a dedicated Redis deployment per SignalR isolation
boundary. If an approved shared-Redis exception is used, set
`channelPrefix=...` in the existing Redis connection string:

```bash
EventStore__SignalR__Enabled=true
EventStore__SignalR__BackplaneRedisConnectionString="redis-shared:6379,channelPrefix=hesr.test.eventstore.blue"
```

The connection string is parsed by StackExchange.Redis, so `channelPrefix` is
available without a separate EventStore option. See [Redis SignalR Channel Isolation](../operations/redis-signalr-channel-isolation.md) for the production policy, prefix format, redaction rules, and evidence requirements.

## Aspire Orchestration

The .NET Aspire AppHost orchestrates the full local development topology — the Command API, DAPR sidecars, Redis, Keycloak, and the sample application. Configuration is done through environment variables and Aspire's resource builder API.

| Setting | Default | Description |
|---------|---------|-------------|
| `EnableKeycloak` | `"true"` | Set to `"false"` to disable Keycloak in the local Aspire topology while retaining authenticated validation through a generated per-run symmetric key |
| `PUBLISH_TARGET` | (empty) | Aspire publisher target for deployment manifest generation: `"docker"`, `"k8s"`, or `"aca"` |

```bash
# Run without Keycloak, using authenticated per-run symmetric local mode
EnableKeycloak=false aspire start --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --non-interactive

# Generate Kubernetes manifests after exporting the required external OIDC/UI inputs above
PUBLISH_TARGET=k8s aspire publish --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj -o ./publish-output/k8s
```

The Aspire AppHost also configures:

- **DAPR sidecar injection** for all services (auto-provisioned)
- **Redis** as the default state store and pub/sub backend for local development; the DAPR configuration store is opt-in
- **Keycloak** as the OIDC provider (when enabled)
- **OpenTelemetry** collection through the Aspire dashboard

> **Tip:** Run `aspire start --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj` to start the complete local topology. Use the dashboard URL reported by Aspire to inspect resources, logs, traces, and metrics.

## Health and Observability

### Health Check Endpoints

The Command API exposes three health check endpoints. All are excluded from authentication and rate limiting.

| Endpoint | Purpose | Checks | Status Codes |
|----------|---------|--------|--------------|
| `/health` | Full health check | All registered health checks | `200` (Healthy/Degraded), `503` (Unhealthy) |
| `/alive` | Liveness probe | Only checks tagged `"live"` | `200` (Healthy/Degraded), `503` (Unhealthy) |
| `/ready` | Readiness probe | Only checks tagged `"ready"` | `200` (Healthy/Degraded), `503` (Unhealthy) |

Use `/alive` for Kubernetes liveness probes (restart on failure) and `/ready` for readiness probes (stop routing traffic until ready).

### OpenTelemetry

Hexalith.EventStore exports metrics and traces via the OpenTelemetry Protocol (OTLP) when `OTEL_EXPORTER_OTLP_ENDPOINT` is set.

**Metrics instrumentation:**

| Source | What It Measures |
|--------|-----------------|
| ASP.NET Core | Request duration, request count, response size |
| HttpClient | Outbound HTTP call duration and status |
| .NET Runtime | GC collections, thread pool, memory usage |

**Trace instrumentation:**

| Source | What It Traces |
|--------|----------------|
| Custom activity sources | Command processing, event persistence, event publishing, actor activation |
| ASP.NET Core | Inbound HTTP request spans |
| HttpClient | Outbound HTTP call spans |

**Structured logging:**

All log output uses JSON format with UTC timestamps via the .NET console logger. Log levels are configured in `appsettings.json`:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  }
}
```

## Quick-Reference Summary Table

This table lists every configurable setting for quick scanning, including explicit valid values.

| Setting | Type | Default | Valid Values | Category |
|---------|------|---------|--------------|----------|
| `EventStore:RateLimiting:PermitLimit` | int | `100` | Integer `> 0` | Application |
| `EventStore:RateLimiting:WindowSeconds` | int | `60` | Integer `> 0` | Application |
| `EventStore:RateLimiting:SegmentsPerWindow` | int | `6` | Integer `>= 1` | Application |
| `EventStore:RateLimiting:QueueLimit` | int | `0` | Integer `>= 0` | Application |
| `EventStore:ExtensionMetadata:MaxTotalSizeBytes` | int | `4096` | Integer `> 0` | Application |
| `EventStore:ExtensionMetadata:MaxKeyLength` | int | `128` | Integer `> 0` | Application |
| `EventStore:ExtensionMetadata:MaxValueLength` | int | `2048` | Integer `> 0` | Application |
| `EventStore:ExtensionMetadata:MaxExtensionCount` | int | `32` | Integer `> 0` | Application |
| `EventStore:Publisher:PubSubName` | string | `"pubsub"` | Non-empty string | Application |
| `EventStore:Publisher:DeadLetterTopicPrefix` | string | `"deadletter"` | Non-empty string | Application |
| `EventStore:Drain:InitialDrainDelay` | TimeSpan | `00:00:30` | TimeSpan `>= 00:00:00` (negative clamps to `00:00:00`) | Application |
| `EventStore:Drain:DrainPeriod` | TimeSpan | `00:01:00` | TimeSpan `> 00:00:00` (non-positive defaults to `00:01:00`; clamped to `MaxDrainPeriod`) | Application |
| `EventStore:Drain:MaxDrainPeriod` | TimeSpan | `00:30:00` | TimeSpan `> 00:00:00` (non-positive defaults to `00:30:00`; clamps `DrainPeriod`) | Application |
| `EventStore:Drain:MaxDrainAttempts` | int | `8` | Integer `> 0` (non-positive falls back to `8`) | Application |
| `EventStore:Drain:MaxOutstandingPublicationEntries` | int | `0` (derive) | Integer `> 0`; ANY non-positive value derives from `EventStore:Backpressure:MaxPendingCommandsPerAggregate`, floored at `1` | Application |
| `EventStore:Snapshots:DefaultInterval` | int | `100` | Integer `>= 10` | Application |
| `EventStore:Snapshots:DomainIntervals:{name}` | int | — | Integer `>= 10` | Application |
| `EventStore:CommandStatus:TtlSeconds` | int | `86400` | Integer `> 0` | Application |
| `EventStore:CommandStatus:StateStoreName` | string | `"statestore"` | Non-empty string | Application |
| `EventStore:CommandConcurrency:MaxPersistenceConflictRetries` | int | `1` | Integer `0`-`10` | Application |
| `EventStore:IdempotencyAdmission:Enabled` | bool | `false` | `true` or `false` | Application |
| `EventStore:IdempotencyAdmission:RequireLegacyInventory` | bool | `false` | `true` for upgrades until inventory is complete | Application |
| `EventStore:IdempotencyAdmission:ActiveDigestKeyVersion` | string | `""` | Non-empty when enabled | Application |
| `EventStore:IdempotencyAdmission:ReaderDigestKeyVersions` | string[] | `[]` | Ordered distinct versions excluding active | Application |
| `EventStore:IdempotencyAdmission:DigestKeySource` | enum | `Configuration` | `Configuration`, `DaprSecret` | Application |
| `EventStore:IdempotencyAdmission:DigestKeySecretStoreName` | string | `""` | Non-empty for `DaprSecret` | Application |
| `EventStore:IdempotencyAdmission:DigestKeySecretName` | string | `""` | Non-empty for `DaprSecret` | Application |
| `EventStore:IdempotencyAdmission:DigestKeySecretGeneration` | string | `""` | Non-empty for `DaprSecret` | Application |
| `EventStore:IdempotencyAdmission:DigestKeys:{version}` | string | — | Base64, decoded length `>= 32`; local configuration source only | Application |
| `EventStore:DomainServices:ConfigStoreName` | string? | `null` | `null` or non-empty string | Application |
| `EventStore:DomainServices:InvocationTimeoutSeconds` | int | `5` | Integer `1`-`3600` | Application |
| `EventStore:DomainServices:MaxEventsPerResult` | int | `1000` | Integer `> 0` | Application |
| `EventStore:DomainServices:MaxEventSizeBytes` | int | `1048576` | Integer `> 0` | Application |
| `EventStore:DomainServices:Registrations:{key}` | object | - | Object keyed by `tenant\|domain\|version`, `tenant:domain:version`, `*\|domain\|version`, or `wildcard_{domain}_{version}` | Application |
| `EventStore:OpenApi:Enabled` | bool | `true` | `true` or `false` | Application |
| `EventStore:Admin:OpenApi:Enabled` | bool | `false` | `true` maps Admin discovery only in Development; Production always omits it | Application |
| `Authentication:JwtBearer:Authority` | string | `""` | Empty string or absolute OIDC URL | Authentication |
| `Authentication:JwtBearer:Audience` | string | `""` | Optional non-empty primary audience; at least one audience is required across this setting and `ValidAudiences` | Authentication |
| `Authentication:JwtBearer:ValidAudiences:{index}` | string | — | Non-empty alternative or additional audience; supplies the primary audience when `Audience` is empty | Authentication |
| `Authentication:JwtBearer:Issuer` | string | `""` | Non-empty string | Authentication |
| `Authentication:JwtBearer:AllowedAlgorithms:{index}` | string | — | Supported asymmetric algorithm in authority mode; symmetric mode permits only `HS256` when supplied | Authentication |
| `Authentication:JwtBearer:SigningKey` | string | `""` | Empty string or at least 32 UTF-8 bytes | Authentication |
| `Authentication:JwtBearer:RequireHttpsMetadata` | bool | `true` | `true` or `false` | Authentication |
| `Authentication:JwtBearer:AllowInsecureSymmetricKey` | bool | `false` | `true` or `false`; never permits symmetric validation in Production | Authentication |
| `Authentication:JwtBearer:SampleUi:GrantType` | string | — | `password` or `client_credentials` in publish mode | Authentication |
| `Authentication:JwtBearer:SampleUi:Scope` | string | — | Non-empty external-provider scope | Authentication |
| `Authentication:JwtBearer:AdminUi:GrantType` | string | — | `password` or `client_credentials` in publish mode | Authentication |
| `Authentication:JwtBearer:AdminUi:Scope` | string | — | Non-empty external-provider scope | Authentication |
| `EventStoreOptions.EnableRegistrationDiagnostics` | bool | `false` | `true` or `false` | Fluent SDK |
| `EventStoreOptions.DefaultStateStoreSuffix` | string | `"eventstore"` | `null` or non-empty string | Fluent SDK |
| `EventStoreOptions.DefaultTopicSuffix` | string | `"events"` | `null` or non-empty string | Fluent SDK |
| `EventStore:Domains:{domain}:StateStoreName` | string? | `null` | `null` or non-empty string | Fluent SDK |
| `EventStore:Domains:{domain}:TopicPattern` | string? | `null` | `null` or non-empty string | Fluent SDK |
| `EventStore:Domains:{domain}:DeadLetterTopicPattern` | string? | `null` | `null` or non-empty string | Fluent SDK |
| `EventStoreDomainOptions.StateStoreName` | string? | `null` | `null` or non-empty string | Fluent SDK |
| `EventStoreDomainOptions.TopicPattern` | string? | `null` | `null` or non-empty string | Fluent SDK |
| `EventStoreDomainOptions.DeadLetterTopicPattern` | string? | `null` | `null` or non-empty string | Fluent SDK |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | string | (empty) | Empty string or valid OTLP endpoint URL | Environment |
| `DAPR_HTTP_PORT` | int | (auto) | Integer `1-65535` | Environment |
| `DAPR_TRUST_DOMAIN` | string | `"hexalith.io"` | DNS-like trust domain string | Environment |
| `DAPR_NAMESPACE` | string | `"hexalith"` | Valid Kubernetes namespace string | Environment |
| `REDIS_HOST` | string | `"127.0.0.1:6379"` | `<host>:<port>` | Environment |
| `REDIS_PASSWORD` | string | (empty) | Empty string or secret value | Environment |
| `EVENTSTORE_SIGNALR_REDIS` | string | (empty) | Empty or StackExchange.Redis connection string, optionally with `channelPrefix=...` | Environment |
| `POSTGRES_CONNECTION_STRING` | string | (N/A) | Valid PostgreSQL connection string | Environment |
| `RABBITMQ_CONNECTION_STRING` | string | (N/A) | Valid RabbitMQ connection string/URI | Environment |
| `SUBSCRIBER_APP_ID` | string | (N/A) | Non-empty DAPR app-id string | Environment |
| `OPS_MONITOR_APP_ID` | string | (N/A) | Non-empty DAPR app-id string | Environment |
| `EnableKeycloak` | string | `"true"` | `"true"` or `"false"` (case-insensitive) | Aspire |
| `PUBLISH_TARGET` | string | (empty) | Empty, `docker`, `k8s`, or `aca` | Aspire |
| `/health` | endpoint | — | Fixed path `/health` | Health |
| `/alive` | endpoint | — | Fixed path `/alive` | Health |
| `/ready` | endpoint | — | Fixed path `/ready` | Health |

## Next Steps

### OQ8 deployment and handoff limit

Story 4.15 recorded the reviewed source-only OQ8 handoff for EventStore source commit `5e8f175b2ced4715f7c6f765386812cc1001dbb4`; the [Story 4.15 spec](../../_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md) keeps that record. The handoff grants no release approval, Folders final closure, package or registry authority, deployment authority, runtime-pin authority, consumer-migration authority, external-repository authority, or final-consumer authority. Consumers obtain the approved design bytes from Folders; current behaviour is proven by this repository's tests and CI.

- **Next:** [Deployment Progression](deployment-progression.md) — Choose your deployment target and see how configuration changes per environment
- **Related:** [DAPR Component Reference](dapr-component-reference.md) — Complete YAML examples for every supported backend
- **Related:** [Security Model](security-model.md) — Authentication flow, authorization, and secrets management
- **Related:** [Troubleshooting](troubleshooting.md) — Common errors and resolution steps
