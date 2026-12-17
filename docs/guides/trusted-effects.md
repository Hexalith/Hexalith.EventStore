# Trusted effect submission

`Hexalith.EventStore.Contracts` owns the version-one `EffectIdentityCodec` and
`EffectKindCatalog`. The identity tuple is tenant, source domain, source aggregate,
source EventStore envelope sequence, effect kind, target domain, target aggregate,
and immutable ordinal. Each text field is UTF-8 NFC with a four-byte big-endian
length; each integer is signed eight-byte big-endian. SHA-256 is rendered as 52
uppercase Crockford Base32 characters. Submissions use `wrk-<EffectId>` for
both `MessageId` and `IdempotencyKey`. A delegation can bind a different
matching pair solely to address an existing receipt for conflict detection.

The public SDK names are `TrustedEffectSubmission`, `TrustedEffectContext`,
`TrustedEffectResult`, and `ITrustedEffectSubmitter`. The HTTP submitter sends to
`POST /api/v1/trusted-effects`. The gateway derives the workload from its
`DaprInternal` principal, which requires a valid `dapr-api-token` app-channel
header and one short-lived workload assertion in `X-Hexalith-Workload-Assertion`
that names a caller in `Authentication:DaprInternal:AllowedCallers` and grants
`eventstore:trusted-effect`. A `dapr-caller-app-id` header alone, or a bearer
principal carrying a `dapr_caller_app_id` claim, is rejected. The workload
principal carries no tenant or administrator authority. A domain service
obtains that assertion for itself: configure its submitter client with
`AddEventStoreTrustedEffectWorkloadAssertion()` (see
[Typed reminder reconciliation](typed-reminders.md#host-composition)), so every
submission carries an assertion whose caller is the domain service, whose
audience is `eventstore`, and whose only operation is
`eventstore:trusted-effect`. Without it the gateway answers `401` and admits
nothing. See
[Internal Workload Assertions](security-model.md#internal-workload-assertions).
In every environment, missing `APP_API_TOKEN` configuration fails readiness while
`Authentication:DaprInternal:AllowedCallers` is non-empty. Dapr mTLS,
deny-by-default ACLs, and restricted direct gateway access remain required as
defense in depth. The gateway validates the short-lived asymmetric delegation against
the configured OIDC authority. An expired, badly signed, or wrong-audience
delegation is returned as `403 Forbidden`, not a server error. The delegation
must bind the complete identity tuple, command type, server-derived canonical
command digest, workload, purpose, and causation, as listed below.
`EventStore:TrustedEffects:Authority:Rules` is an exact allow-list of workload,
purpose, target domain, and command type. Empty rules deny all.

The HTTP submitter enforces the gateway's 1 MiB UTF-8 JSON body limit before
sending. The limit includes the base64 command payload, escaped metadata, and
delegation credential. Checkpointed processes use separate budgets for copied
command bytes. With the standard HTTP submitter, an effect that cannot fit
with even the smallest delegation is refused before a new plan is written.
A request that exceeds the limit with its actual delegation quarantines the
source as `effect-request-too-large`. Existing plans stay available for
audited revalidation, and local size refusals consume no automatic retries.

### Delegation claim contract

`JwtTrustedEffectDelegationVerifier` enforces this contract. Every binding claim
must appear exactly once and match ordinally.

| Claim or rule | Required value |
| --- | --- |
| `effect_id` | `EffectIdentityCodec.ComputeEffectId` of the submitted tuple (52 Crockford Base32 characters) |
| `tenant` | Identity tenant |
| `source_domain` | Identity source domain |
| `source_aggregate` | Identity source aggregate |
| `source_envelope_sequence` | Source EventStore envelope sequence, invariant-culture decimal |
| `effect_kind` | Identity effect kind from `EffectKindCatalog` |
| `target_domain` | Identity target domain |
| `target_aggregate` | Identity target aggregate |
| `effect_ordinal` | Identity ordinal, invariant-culture decimal |
| `command_type` | Submitted command type |
| `command_digest` | Server-derived semantic digest (see below) |
| `command_payload_digest` | Required for trusted `work/CreateWorkItem`. SHA-256 of exact submitted command bytes, rendered by `EffectIdentityCodec.RenderDigest` |
| `receipt_key` | Required for an alternate address. When present, it must appear once and match both submitted ID fields, including on canonical submissions. All tuple claims and `effect_id` retain their canonical values |
| `workload` | The attested caller app ID, which the gateway takes from Dapr internal authentication, not from the request body |
| `purpose` | Submitted delegated purpose |
| `causation` | Submitted causation identifier |
| `aud` | Must include `eventstore-gateway`; a multi-valued `aud` that contains it is accepted |
| `iss` and signature | Issuer and signing keys from the configured OIDC authority metadata; symmetric keys are refused. An unknown key ID requests a metadata refresh and retries once. With the default background refresh, that retry can still see the cached keys, so the submission is denied; a later submission succeeds once the refresh completes. Refresh requests are throttled by the configuration manager's `RefreshInterval` |
| Algorithm | An `RS*`, `PS*`, or `ES*` algorithm |
| `exp` | Required; validated with a 30-second clock skew |
| `iat` | Required; no later than now plus 30 seconds |
| Lifetime | `exp` minus `iat` at most 15 minutes (`JwtTrustedEffectDelegationVerifier.MaximumLifetime`) |
| Size | At most 16,384 bytes |

The gateway derives `command_digest` itself. It builds the target `SubmitCommand`
with the tuple's tenant, target domain, target aggregate, command type, and
payload, using `wrk-<EffectId>` as the message and correlation identifier, the
attested workload as `UserId`, no extensions, and no `IdempotencyKey`. The
registered `IIdempotencyIntentAdapter` for that command type produces the
canonical intent bytes. The digest is their SHA-256, rendered by
`EffectIdentityCodec.RenderDigest`. Caller-supplied extensions and digests are
never trusted.

The target aggregate actor revalidates admission before reading a receipt. The
gateway also signs its attested caller decision with a domain-separated HMAC;
the actor verifies that proof before reading receipt state. The proof binds the
tuple, command type, receipt address, server semantic digest, workload, purpose,
causation, and delegation-token hash. A trusted child Create proof also binds
the exact payload digest. Retained reader keys permit proof verification during
key rotation. A direct actor call without the gateway proof is denied. The
actor prepares admission without registering retention evidence, then validates
the gateway proof and its own target partition. For canonical submissions, the
gateway registers lifecycle evidence before signing the proof and completes the
registered turn after the target actor returns. This ordering avoids a cycle
when tenant purge waits for the target actor to erase its evidence.
The private receipt is staged in the same actor state batch as the first target
event range, no-op, or denied terminal outcome. Exact replay returns that
receipt without calling the domain handler. A same-key tuple or digest conflict
persists target-scoped quarantine evidence.

An authenticated alternate address can only quarantine an existing receipt in
the signed tenant and target actor. The gateway checks the active tenant
lifecycle, authoritative source floor, and exact retained envelope. This
lookup leaves the erasure inventory untouched and requires no lifecycle
completion for the attempted identity. Hosts with a custom retention gate
must implement `ValidateReceiptLookupAsync` to admit alternate requests.
The target returns the same generic HTTP 409 for a quarantined conflict and
an absent alternate receipt. The addressed actor's deletion fence still
applies. Gateway status records and their expiry do not authorize effect replay.
Ordinary command submission rejects the `wrk-` namespace.

## Registry-authorized child creation

The `works.registry.v1` child Create effect comes from the tenant's
`work-tree/registry` stream. Use the committed `ChildCreateAuthorized` envelope's
EventStore sequence in the tuple and its message ID as `CausationId`. Use ordinal
`0` for the one child target, domain `work`, and the delegated purpose
`works.registry-child-create`. The Works/Reactor workload must be explicitly
allowed for that purpose and the submitted `CreateWorkItem` discriminator.
Keep the tuple and serialized command bytes for retries.

The EventStore actor host registers one Works-owned
`IRegistryChildCreationEvidenceAdapter` from `Hexalith.EventStore.Contracts.Effects`.
Its command decoder derives the tenant,
parent, child, reservation ID, fence and reserved-payload digest from the actual
command bytes. The domain adapter recomputes the reserved digest with the owner
codec and checks any digest carried in the command. Its authorization decoder
reads those same fields from the designated envelope. Its fold reduces the
complete readable Registry history in envelope order and returns the fields and
authorizing sequence for the child's current `Creating` reservation. Works owns
the wire decoder, reserved payload codec and state transitions.

On a receipt miss the SDK reads the Registry in one serialized aggregate actor
turn after the authorizing write returns. It uses the existing bounded
complete-array reader. The legacy stream budget allows up to 64 MiB of stored
payload and 256 MiB of accounted bytes, including an 8 KiB charge per event.
The SDK checks the stream address, the gapless sequence from one, the readable
payloads, the authorization event type and its message ID. It verifies all six
fields and the current authorizing sequence immediately before the child
invoker.

The gateway returns HTTP 403 for a failed retained-floor or exact-envelope
check before routing to the target. Once the target has an admitted
receipt miss, an authorization mismatch records a stable denied receipt.
A missing Works adapter, unreadable Registry history, or a complete-array
limit failure returns HTTP 503 without a terminal receipt. The same effect can
retry once the committed evidence is readable. A guarded Create receipt
persists the exact submitted command payload digest alongside the semantic
digest. Changed bytes quarantine under the same key even when semantic intent
is unchanged. A guarded legacy receipt without the exact digest cannot
authorize replay. An exact replay above the retention floor uses the stored
outcome after Registry attachment and actor restart.

Platform composition uses the exact domain and command discriminator in its
catalog and delegated-purpose allow-list. The EventStore host also needs the
Works adapter and its declared semantic intent adapter, readable Registry
history, retained source floor and joint lifecycle policies, gateway proof key
ring, OIDC delegation metadata and workload authorization, and a privileged
audit sink. Platform owns placement, routing, subscribers and workload
policies. Works owns producer adoption and the Registry protocol, including
the preconditions for attachment and repair.

### Version-one SDK qualification vector

All five synthetic AD-21 legs use tenant `tenant-a`, kind `works.registry.v1`,
and ordinal `0`. Set `CausationId` to the corresponding source envelope's message
ID. These vectors qualify SDK identity for each leg. Works owns the production
wire types and purpose bindings.

| Leg | Source stream | Source sequence | Target stream | CausationId | Effect ID |
| --- | --- | ---: | --- | --- | --- |
| Parent admission → reserve | `work/parent-1` | 17 | `work-tree/registry` | `01ARZ3NDEKTSV4RRFFQ69G5FA1` | `V373BVH3BYN1V5KNV8JFD27KXWA2RTDRPPYCN1HXS5V42NQN0CSG` |
| EdgeReserved → authorize | `work-tree/registry` | 41 | `work-tree/registry` | `01ARZ3NDEKTSV4RRFFQ69G5FA2` | `VJPN6CX0CWBW87R0CFG02MCM3NY6TRCPGRQ2ZKZQBPH9Q6PXS51G` |
| ChildCreateAuthorized → child Create | `work-tree/registry` | 42 | `work/child-1` | `01ARZ3NDEKTSV4RRFFQ69G5FA3` | `ZKR60YKPZEHS0V85HQ50GDD2Y2C9Y9TD0JFR2VNHE0JGBY8QYKYG` |
| WorkItemCreated → attach | `work/child-1` | 1 | `work-tree/registry` | `01ARZ3NDEKTSV4RRFFQ69G5FA4` | `BR3FEBB8BHM15K5BM2SEJ7T50TWEA3TQZW7QV0J7ZHRJ9C44NARG` |
| EdgeAttached → parent bookkeeping | `work-tree/registry` | 43 | `work/parent-1` | `01ARZ3NDEKTSV4RRFFQ69G5FA5` | `XJPEE2XV6VME0HBBDHJY88S7FPSKFTNWFXQGJVPANZPAM6EPTQ50` |

For the child Create leg, use the following UTF-8 bytes with no trailing newline. The fixture's semantic
descriptor uses adapter `works-registry-fixture`, operation `create-work-item`,
version `1`, Mutation retention and policy `registry-proof-v1`. Its canonical
target is `tenant-a/work/child-1`, and the semantic JSON is the command below
with properties sorted ordinally. Its reserved payload is the UTF-8 text
`prepare child`.

```json
{"coordinates":{"Tenant":"tenant-a","Parent":"parent-1","Child":"child-1","ReservationId":"reservation-1","FencingToken":7,"ReservedPayloadDigest":"4H661RF4H52B43QJ43BFBPSY5AJG6728Q6T79F53H4GD1DAHRJSG"},"childPayload":"prepare child"}
```

| Version-one encoding | Expected Crockford digest |
| --- | --- |
| Effect tuple | `ZKR60YKPZEHS0V85HQ50GDD2Y2C9Y9TD0JFR2VNHE0JGBY8QYKYG` |
| Semantic intent (`command_digest`) | `ZPXWA6SYDX1K9A4R007STZADBAC4Z2FE0MNPCY1PAN4WZBFC0BZ0` |
| Exact command bytes (`command_payload_digest`) | `6KNXY8J49JSXCTTN4FFJ5KN19NZBWK4VGR54JQRGW2N1W9H8ZM50` |
| Fixture reserved payload | `4H661RF4H52B43QJ43BFBPSY5AJG6728Q6T79F53H4GD1DAHRJSG` |

Works supplies matching vectors for its production command and Registry codec
before producer adoption. The owner handoff records the exact source identity,
Release package hashes, persisted Dapr and Redis proof, and Platform composition
inputs. Platform's canonical hosted parity requires official producer provenance.

## Production admission gate

`ITrustedEffectRetentionGate` has no default registration. Admission therefore
fails closed until an implementation enforces retained source floors and one
source/target legal-hold and offboarding decision. The accountable data owner
must approve this durable receipt type and a restore drill must prove source
stream, target stream, receipt, collision evidence, audit, and tenant-key order
before non-synthetic shared data or real-data admission. The current actor and
gateway tests use synthetic data. No Works translator is changed by this API.

`ActorTrustedEffectSourceFloorProvider` reads the source aggregate's committed
`AggregateMetadata.RetainedFloor`. Event writes preserve that floor; legacy
untrimmed streams start at sequence one. A missing stream or corrupt floor
fails closed. `TrustedEffectRetentionGate` also reads the exact source envelope
and checks tenant, domain, aggregate, and sequence. EventStore has no partial
stream trim operation; any future trim must advance the floor atomically with
the retained stream evidence.

`ActorTrustedEffectJointRetentionPolicy` uses the tenant lifecycle's persisted
effect inventory to erase each registered source and target aggregate partition.
The target receipt and collision index is staged with those records. Each
aggregate erasure writes a durable progress marker before removing bounded
event batches, then removes stream metadata, snapshot, receipts, and collisions.
A retry resumes from that marker; a completed marker fences a target turn that
was queued before deletion. The terminal erasure batch also removes each
registered effect's `idempotency:wrk-<EffectId>` record, which carries the
recorded result payload. Ordinary-command idempotency records and legacy
redirects in the partition are not erased by this path; they belong to the
broader AD-28 tenant offboarding workflow. Once a partition holds an erasure
cursor, ordinary commands are also rejected, so a resumed erasure cannot orphan
newly appended events. A deletion fence alone does not reject ordinary
commands, because a failed deletion entry can leave a fence on a tenant that is
still `Active`. The lifecycle clears its effect inventory only after every
aggregate erasure completes. Each partition's capability is issued immediately
before its own fence or erasure call, so a large tenant cannot outlive the
capability lifetime of later partitions. Legal hold prevents erasure. A failed
turn leaves the lifecycle purge-eligible for retry. The existing protected
tenant/key admission tombstones, directory aliases, and legacy inventory
entries are purged after the stream evidence and before lifecycle `Purged`.
Those records contain digest-key versions and protected digests. Shared
secret-store digest-key material is not a tenant-owned key and is not deleted
by one tenant's offboarding.

For canonical submissions, the gateway router reports a target result after
lifecycle completion. If deletion and purge finish during an in-flight canonical
turn, the router's later completion fails closed. On deletion entry, the lifecycle first sends a signed,
purpose-separated deletion-fence capability to every registered source and target
partition, then commits its non-active state. The actor persists a deletion fence
before it can read a receipt or execute another trusted effect, and audits the
denial of any later trusted effect. A failed fence leaves deletion entry
uncommitted and any already-fenced partitions closed to trusted effects; retry
can finish the transition. A retry may carry a new approval time or an inventory
that grew after the failure; a validly signed fence capability then replaces the
earlier fence, and the replacement is audited. A deletion approval later than the
lifecycle clock plus 30 seconds is rejected before any partition is fenced. Legal
hold preserves the fence, so a previously signed gateway proof cannot disclose a
receipt during hold. A deletion-fence capability
cannot authorize erasure, and a purge capability cannot install a deletion fence.
A rejected, expired, forged, or already-consumed fence or erasure capability is
audited as a denial against the actor partition's own tenant.
The terminal erasure batch removes the deletion fence together with stream and
receipt evidence; its actor-local erasure marker prevents a queued target turn
from writing afterward. Production trusted-effect admission remains closed until the
Platform mTLS/ACL boundary, audit backend, owner approval, and restore drill
are proved.

These actor policies are available for an explicitly governed host but have no
production registration. `AddEventStoreTrustedEffectRetention()` still installs
only the gate; the host must bind the actor floor and joint policy explicitly.
Aggregate erasure fails before reading state unless the host supplies
`ITrustedEffectErasureAuthority`. EventStore's
`TrustedEffectErasureCapability` signs each partition request inside the
serialized lifecycle purge turn. Its five-minute HMAC binds the tenant,
aggregate partition, complete inventory digest, expected target effect IDs,
persisted deletion decision, and a random one-use nonce. The aggregate actor
validates the signature before any state access. The first durable erasure
progress write consumes the nonce; a failed purge followed by legal hold cannot
reuse that capability to continue an interrupted erasure. An existing receipt
without its actor-local index is rejected during erasure. Before admitting real
data, the rollout must prove no older unindexed receipts or collisions exist,
or migrate them under the same audited retention decision. A capability issued
before the first progress write still needs the production mTLS/ACL boundary to
prevent interception or replay within its short lifetime. The host must also
supply the privileged audit sink, attest the mTLS/ACL caller path, obtain
accountable data-owner approval, and complete the AD-28 restore drill.
The actor inventory covers registered trusted-effect source and target streams;
full tenant offboarding of unrelated streams and other durable catalogs remains
part of the broader AD-28 workflow.

The host must also provide `ITrustedEffectAuditSink`, an append-only privileged
audit implementation. Admission logs payload-free authorization or denial
metadata before any receipt access or target mutation. Evidence registration,
collision quarantine, and offboarding erasure require an audit append before
their writes. A missing
or failed sink closes those paths. The sink belongs outside ordinary application
logs and must retain authorization denial, quarantine, and erasure evidence
under the tenant retention decision. No default audit sink is registered.
These seams do not close the AD-28 owner approval or restore-drill gates.

The first registered producer must lock its effect family, ordinal, and golden
vectors before using this endpoint. Receipts and collision records are private
actor state, never domain events. Do not log command payloads or delegation
tokens. Release validation should record the package version, source SHA, build
and test commands, named public package-only probe, and restore evidence.

Direct domain-service trusted-origin binding and adapter authorization denials (including reflected synchronous denials and absent origin) must be durably audited exactly once before empty HTTP 403. The SDK uses one fixed-size rolling `eventstore:trusted-effect-origin:v1:denials` record in `EventStore:TrustedEffectOrigin:StateStoreName` (default `statestore`), with closed `origin-binding-denied` or `adapter-authorization-denied`, addressed command/origin binding digests, saturating count and timestamp. It never stores command payload, assertions, JWT, credentials or arbitrary exception content. One-second bounded control-worker admission and at most four CAS attempts precede acknowledgment. If audit is unavailable, `/process` returns an empty HTTP 503 with `Retry-After: 1` before acknowledging denial or disclosing receipts. Binding failures deny before domain invocation; an adapter denial is recorded at the common router boundary before acknowledgment. Producer-side trusted-effect receipts and authentication remain unchanged.
