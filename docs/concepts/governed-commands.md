[<- Back to Command Lifecycle](command-lifecycle.md)

# Governed command owner

Governed commands use a separate opt-in EventStore owner path for a fresh tenant
installation. This is a candidate, not an enabled provider profile, migration,
or Security approval. An owner-exclusive domain has no ordinary command fallback
even when the governed owner or its authority is unavailable.

The caller uses the existing workload assertion and sidecar channel with a
second short-lived signature over the whole request. Submit and lookup signatures
have different scopes. A committed route catalog must declare the exact command,
and independent owner policy must enroll the contract and authorize the actor,
workload, and evidence for the relevant phase.

| Endpoint | Effect |
| --- | --- |
| `POST /api/v1/commands/bound/workload/governed` | Attempts a governed commit, or returns an authorized original receipt. |
| `POST /api/v1/commands/bound/workload/governed/receipt` | Looks up the exact intent. Never invokes the domain or writes governed state. |

`GovernedCommandRequest` carries the addressed command, actor ID and type, immutable
contract ID, opaque operation key, expected domain revision, and current evidence.
Use `BoundGovernedCommandProof` and `IEventStoreGatewayClient.SendGovernedCommandAsync`
for both routes. If submit has an unknown disposition, use the read-only lookup
with freshly authorized evidence and a lookup proof. EventStore-owned transport
does not automatically retry a governed request. Custom transport needs to
retain that behavior. A conflict is not permission
to retry with a changed revision or target.

The operation key is scoped to tenant and contract, not to the aggregate. Replay
equivalence covers the target, actor and type, contract, command type, normalized
input, and declared domain revision. A different currently authorized workload
may look up that same intent. Correlation, command message ID, metadata, evidence
and origin retained in the record always come from the committer.

## Storage and recovery

The candidate supports a dedicated Dapr `state.postgresql` v1 component with
transaction and ETag support. The independently provisioned tenant fence must
already exist. The running owner cannot create or replace a missing fence.
Every commit conditions on the fence's exact backend ETag, including the first
stream write. One transaction advances the fence and authoritative stream tail
and creates the protected operation locator, sealed append, receipt, audit, and
pending publication work. The returned receipt is read back from that commit.
Backend revision, domain revision, audit sequence and stream event count are
independent.

The same storage backs authoritative actor stream reads. Publication is a
downstream, at-least-once outbox drain and does not change a receipt. The audit
predecessor and sequence come from the aggregate's authoritative tail. Governed
receipts and evidence have no ordinary status/admission expiry and are protected
with authenticated encryption and an owner-managed key. Erasure requires
independent retention and hold authorization. It removes the sealed records
from the live store in one conditional transaction and preserves non-executable
protected operation locators and an erased stream fence.

The disposable candidate is bounded to 128 commits and 8 MiB of sealed history
per aggregate, 16 events per accepted command, and 512 pending tenant commits.
It refuses larger work and does not qualify inherited stream migration,
multi-publisher lifecycle, backup erasure, key migration, or downgrade. A
qualified installation must independently establish writer and credential
exclusivity, current fencing, durable key custody, and backup retention and
erasure rather than infer them from the component name or a configuration flag.
No ChatBot commands are registered by this implementation.
