# Restricted archive qualification inventory

Use this inventory for EventStore owner review. Offline tests and Release
compilation establish no provider, deployment or writer qualification.
Provider execution requires its own infrastructure authorization and cleanup
owner. Keep the Works caller, race, Story 13.2 and Step 5b on hold.

## Observe the gateway

1. The dedicated host creates one `RestrictedGatewayRun` from the protected
   run ID, independent observer subject and a callback that authenticates the
   operator channel and rechecks the current run decision on every read.
   Keep the collector in the run owner across starts. Expose no route to the UI.
2. On each isolated start, call `RestrictedHumanGateway.EnableObservation`
   once with that collector, the start number, fixed ordered cases and the
   selected actor proxy factory. The gateway supplies its enrolled addresses.
   Use the same ordered cases for both starts, one writer and quiescent targets.
   Supply neither cases nor addresses
   from request data. Each start permits 1–16 targets and 3–256 requests.
3. Surround each request, including authentication, with `MeasureAsync`.
   Supply the one-based case number independently. Begin with a new accepted
   submit that advances the target head, a poll of that execution, then an
   authorized page on the submitted target. Poll and replay the most recent
   submission. The host checks individual control inputs and subsequent page
   targets. The observer requires five metadata, two payload and one status
   read per new submission or exact replay and three metadata, one payload
   and one status read per poll. Use separate
   cases for each page, replay or denial. A local refusal never counts as a
   gateway request. Lost outcomes require owner reconciliation without retry.
4. An authorized observer can call `ReadStart` after the last case for a
   provisional report. Use `Read` for the whole run only after both starts.
   Missing controls, overlapping requests, inaccessible or regressing heads,
   unconfirmed acceptance or unexpected effects withhold the run. Appends
   count the sum of committed sequence advances. Head comparisons use the
   selected stream order. Retain only the returned bounded records.

## Select the component check

The explicit xUnit class is
`Hexalith.EventStore.Server.LiveSidecar.Tests.Commands.RestrictedArchiveComponentTests`.
It starts no sidecar and provisions no infrastructure. The protected Linux
operator service must separately authorize the test, validate the signed
infrastructure decision and revocation register, and independently measure
the running component. It must keep the selection isolated and immutable,
cancel the job upon withdrawal or configuration change, reserve sufficient
time for the configured TTL and verify cleanup independently.

Only an explicitly selected test with `HEXALITH_ARCHIVE_COMPONENT_RUN` set
to the approved run UUID in lowercase N format can attach. This value selects
an existing run and confers no authority. The operator supplies these
read-only JSON files under `/run/hexalith/archive/<run>/` on a protected
mount. Neither the runner nor the application may write or replace the
files or their parent directories. Use a separate unprivileged runner. The
fixture checks Linux ownership with `statx` up to the filesystem root and
rejects runner-owned paths even when read-only. The runner receives no signing key.

| Protected input | Required content |
| --- | --- |
| `infrastructure.json` | Verified projection with `schemaVersion` 1, `purpose` infrastructure, UUIDs `decisionId` and `runId`, `validFromUtc`, `expiresAtUtc`, `disposition` APPROVED, `allowedActions` including RestrictedArchiveComponentTests, and `scope` |
| `measurement.json` | Independent operator readback with matching UUIDs, `measuredAtUtc` in the authorization window and the observed `scope` |
| `statestore.json` | Exact component bytes measured at deployment, Dapr Component `statestore`, `state.redis` v1, only the approved app ID in scopes. Keep secret values outside the descriptor |

Both scope objects must match in full. Include `environment` Development,
`isolated` true, `stateScopeId` UUID, `appId`, loopback `grpcPort`,
`ttlSeconds`, `runtime` version and lowercase SHA-256 digests with the
`sha256:` prefix for `configurationDigest`, `runtimeDigest`,
`daprImageDigest` and `redisImageDigest`. The fixture compares the descriptor
bytes and both records before connecting. It checks the live Dapr app,
runtime and loaded state component before touching disposable keys.
Dapr metadata alone cannot attest an image or the loaded configuration.

## G1 and AD-26 gates

| Evidence | Required checks |
| --- | --- |
| Offline gateway and stores | `RestrictedHumanGatewayTests`, `DaprCommandArchiveStoreTests`, `DaprCommandStatusStoreTests` cover calibrated counters, head comparisons, operator isolation, replay, replacement, interruption and strong readback |
| Development component, separately authorized | `RestrictedArchiveTransactionAndExpiry` checks cancellation before dispatch, interruption during a real transaction upload with both-or-neither readback, and lost acknowledgments after enrolled and ordinary transactions. Require the exact receipt and version together, immediate strong payload and status reads, version isolation across replacement, receipt deletion, unavailable storage refusal and physical expiry of the current pair, superseded versions and status |
| G1 owner evidence | `EffectIdentityCodecTests` for stable identity and digest vectors, `TrustedEffectReceiptTests` for purpose-bound dispatch, atomic target events, metadata, receipts, exact replay and collision quarantine, and `TrustedEffectRetentionGateTests` for retained-floor refusal |
| Trusted effect persistence, separate live authorization | `Events.TrustedEffectPersistenceTests.EffectReceiptAndEventPersistTogether` and `RegistryCreationAndConflictEvidenceSurvivesRestart` require their own authorized actor topology, persisted state inspection and cleanup. The archive test grants no authority for these calls |
| AD-26 owner evidence | Require the selected production profile, exact Dapr runtime and component inventory, PostgreSQL v1 append protection and role isolation, Kafka qualification, catalog and issuer binding, restore evidence, exact-source CI and maintainer approval. Redis is Development only |

Requalify changed source, runtime, configuration or provider selections.
Keep provider diagnostics outside the observation report. Never include a
subject, receipt, access material, private path, payload or event body.
