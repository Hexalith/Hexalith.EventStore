---
title: 'Story 8.12 Dapr Kubernetes cryptography successor supplement'
type: 'architecture-amendment-candidate'
created: '2026-11-10'
status: 'approved-authorized'
implementation_authorized: true
approval_date: '2026-12-06'
approval_source: 'Interactive project owner: ratify 1.19.3'
revision: 5
revision_reason: 'Owner-ratified Dapr runtime 1.19.3 (components-contrib 1.19.3, runtime-lock-1.19.3.json); SDK 1.19.1 generated gRPC transport and wire contract unchanged'
previous_approval_source: 'Interactive project owner: approve 1.19.1'
revision_3_approval_source: 'Interactive project owner: Option A, approve revision 3 as drafted'
revision_2_approval_source: 'Interactive project owner: Approve revision 2'
previous_normative_sha256: '3489775e15bdc5b7ffad4a67f37c6372a23d50b213095e26bd45e1514ad285bd'
revision_3_normative_sha256: '14eb081c36c1122b337c75ee1d341afc7db0a01ea107ed83596817ddcfd33881'
revision_2_normative_sha256: 'e31a6b1d147f9e71bcbad97edc39d556e384fa587fdbdd391ce7e290ecff3034'
previous_effective_authority_sha256: '5d11b464555ac1f40fde3eadfd03c2a3f984f0770d594b30062a4cc641e34204'
revision_3_effective_authority_sha256: '29ec85464835a52d3e4548826b1a5495ceb85e70007e1cbefdea042f852d8c44'
revision_2_effective_authority_sha256: '2c7c509921cf611cae5ec394c9ba093951d9e3693e8740f9a5894b6df915c20d'
revision_1_approval_source: 'Interactive project owner: Approve and continue (revision 1)'
revision_1_normative_sha256: '2289212dd2076ebd4a7a6b155f59d2bc05d3da14bff49430c1877c83ea1f0fb0'
revision_1_effective_authority_sha256: 'b11cf7679867f7ab383cb007420ee3e55c22401c1b57452dc81ed5ea8899103f'
approval_assurance: 'single-maintainer-attested'
alpha_posture_decision: 'accepted-for-this-profile-only'
alpha_posture_decision_date: '2026-11-10'
predecessor_effective_authority_sha256: 'eb45653553efe53ba83e6dd6c9796b47dfb6fb0bba0628ff95f6bc1b96b054c9'
candidate_normative_sha256: '0c1bc65cbeea308997922c1bc8374a34c103bd952d1dd53c7940279da4d71f2a'
proposed_effective_authority_sha256: '4263552511dfa994131b17cfe14d070bfd57a90b5e52123e426b49fa0e7b80f5'
paired_spec_frozen_intent_sha256: 'b36bbe08191d0db7bf319f920f8025a3c820e2f27bb0fc5dd3842207321bfee1'
---

# Dapr Kubernetes cryptography successor supplement

This supplement is the "separately identified normative amendment" required by Story 8.12 and by proposal P1–P7 of the [2026-11-08 course correction](../planning-artifacts/sprint-change-proposal-2026-11-08.md). The owning build spec is [spec-8-12-dapr-kubernetes-cryptography.md](spec-8-12-dapr-kubernetes-cryptography.md). On 2026-11-10 the owner accepted the Alpha support posture for this profile only. Approval binds the exact bytes between the markers below. It does not change any predecessor approval.

<!-- HX-PP-DAPR-K8S-BEGIN -->

## 1. Scope and precedence

This supplement adds one selectable backend profile, named `DaprKubernetesCrypto`, for the on-premises path. The Story 8.1 base specification, the 8.5 lifecycle authority, pdenc-v2 event and snapshot bytes, AAD, golden vectors, `WrappedDekV1` and the 8.4 compatibility readers keep their exact meaning. The Azure profile and its exception are retained and stay deferred. The OpenBao supplement `43fc3400…` and authority `835f96ca…` are historical first-phase authority, and this profile does not chain from them.

| Existing subject | This supplement |
|---|---|
| Base 5.2/5.3 closed configuration | Adds only `Backend=DaprKubernetesCrypto` and the closed options in section 4. |
| Base 10/13 key records and lifecycle | Adds `WrappedDekV2` (section 5) for this profile only. Every reservation, completion, rotation, invalidation, restore and quarantine rule is retained. |
| Base 11 production backend | Uses the stock Dapr component in section 2 in place of the Azure or OpenBao provider for this profile. |
| Authority and readers | Adds the profile digest and the reader capability in section 6. No existing root is restamped. |

## 2. Component, runtime and API

- **Component.** The only selected component is `crypto.dapr.kubernetes.secrets`, version `v1`, from the component-inclusive Dapr runtime **1.19.3** (components-contrib **1.19.3**). Its archives and SHA-256 values are those in `deploy/dapr/qualification/runtime-lock-1.19.3.json`. The component's `defaultNamespace` metadata must be unset, so every key name carries its namespace.
- **Alpha posture.** The cryptography API and this component are Alpha. The owner accepted that posture on 2026-11-10 for this profile only. It is a recorded limitation, not a readiness claim.
- **Client calls.** EventStore calls only the generated gRPC client of `Dapr.Protos` **1.19.1**, the package `Dapr.Client` 1.19.1 already depends on. It calls no `Dapr.Client` cryptography method and starts no background task:
  - `EncryptAlpha1`, with the component name, the key address as key name, key wrap `RSA-OAEP-256`, data cipher `aes-gcm` and `omitDecryptionKeyName` set. This is the request that `Dapr.Client` 1.19.1 `EncryptAsync` sends.
  - `DecryptAlpha1`, with the component name and the recorded key address as key name.
  - Each call writes its whole input as one message with sequence 0, completes the request stream, and reads the response stream to its end on the calling task. The call's gRPC status is its outcome. Output received before a non-OK status is discarded and cleared.
  - The sidecar gRPC endpoint and API token are resolved as `Dapr.Client` 1.19.1 resolves them: `DAPR_GRPC_ENDPOINT` or `DAPR_GRPC_PORT`, and `DAPR_API_TOKEN`, sent as `dapr-api-token`. No option field supplies them.
  - Envelopes written through `Dapr.Client` 1.19.0 `EncryptAsync` keep their meaning and decrypt unchanged.
  - No production source suppresses the `DAPR_CRYPTOGRAPHY` diagnostic.
- **Excluded.** Subtle get-key/wrap/unwrap, the `Dapr.Cryptography` package, custom runtimes, provider HTTP, any application Kubernetes client and exported KEKs are excluded.
- **No backend retries.** The backend performs one attempt per call. The existing executor's retry, breaker and budget rules remain the only retry authority.

## 3. Key profile and addresses

- **KEK.** Each KEK is a dedicated RSA-3072 private key in PEM (PKCS#8 or PKCS#1), stored under one data key of one Kubernetes Secret. Every KEK version uses a distinct Secret. A version's key bytes are never replaced, and no mutable `latest` alias exists.
- **Address grammar.** A key address is exactly `namespace/secretName/dataKey`:
  - `namespace` is a DNS-1123 label of 1–63 characters;
  - `secretName` is a DNS-1123 subdomain of 1–128 characters;
  - `dataKey` is 1–63 characters from `[-._a-zA-Z0-9]`;
  - the whole address is 5–256 ASCII characters.
- **Selection.** The address is the trusted key identity. It is persisted as `providerKeyVersionId` and is the only `keyName` passed to decrypt. A key name embedded in an envelope never selects a key.
- **Custody limits.** Kubernetes Secrets, etcd, Kubernetes backups and Dapr sidecar memory hold copies of software KEKs. These limitations are accepted for this profile only. Erasure of all copies is never claimed.

## 4. Options and inventory

Configuration lives under `EventStore:PayloadProtection:DaprKubernetesCrypto`. It has exactly these fields, and unknown fields fail validation:

- `ComponentName`: 1–128 ASCII lowercase letters, digits and hyphens.
- `CurrentWriteKey`: one key address.
- `RetainedKeys`: 0–64 distinct key addresses, none equal to `CurrentWriteKey`.

No field carries credentials, an endpoint or key material.

**Key use.**
- New wraps use only `CurrentWriteKey`.
- WrapExact and Unwrap require the recorded address to be `CurrentWriteKey` or a member of `RetainedKeys`. Any other address is refused before transport with `ConsistencyMismatch`.

**Rollout.** The inventory changes only through a controlled rollout:
1. Add the new address to `RetainedKeys` on every serving member.
2. Only then make it `CurrentWriteKey` and move the old address to `RetainedKeys`.

**Retirement.** An address may be removed only after the existing KEK inventory proves that no record is still bound to it.

**Disabled.** Omitted or Disabled registration never resolves this backend.

## 5. `WrappedDekV2`

`WrappedDekV2` keeps the 19 canonical fields of `WrappedDekV1` with schemaVersion `2`. It is stored at the same state key, and these values differ from V1:

- `backendId` = `dapr-crypto-kubernetes-secrets-v1`;
- `wrapAlgorithmId` = `dapr-enc-v1-rsa-oaep-256-aes-gcm`;
- `providerKeyVersionId` = the key address from section 3;
- `wrappedDek` = canonical unpadded base64url of the complete Dapr encryption-scheme v1 envelope. The envelope must start with the ASCII bytes `dapr.io/enc/v1\n`. Its decoded length is 1–2,048 bytes, and it is never truncated, stripped or reframed.

The canonical field hash uses magic `HXKF 02 11 00 00` with the V1 field identifiers. The 65,536-byte state value bound still applies.

**Decoding.**
- The decoder dispatches on schemaVersion. Version 1 decodes exactly as before.
- Version 2 decodes only under the `DaprKubernetesCrypto` profile. Under any other profile it is a format error, reported as `ConsistencyMismatch`.
- A version-1 record or root met under the new profile is refused with a typed outcome. It is never converted or restamped.
- Backend wrapped output is bounded at 2,048 bytes for this backend and stays at 512 for every other backend.

## 6. Authority, reader capability and downgrade

Let `E` = `eb45653553efe53ba83e6dd6c9796b47dfb6fb0bba0628ff95f6bc1b96b054c9` and `P` = this supplement's normative digest. The profile authority is SHA-256 of ASCII `HXPA`, then byte `03`, then the 32 decoded bytes of `E`, then the 32 decoded bytes of `P`. It becomes a third closed `PayloadProtectionAuthorityProfile` value selected only by `Backend=DaprKubernetesCrypto`. Configuration never supplies a digest.

**Reader capability.** The closed read-format vocabulary gains the token `wrapped-dek-v2`.
- Under this authority, every capability lease must list both `json+pdenc-v2` and `wrapped-dek-v2`.
- Fence advancement requires every serving member to list them.
- Binaries without this supplement reject the token and V2 records as unknown, so they cannot join such a generation.

**Downgrade and rollback.**
- Roots bound to another authority are refused, never rewritten.
- Rolling back to a binary without this profile leaves V2 roots unreadable with typed outcomes. Story 8.10's rollback target must read every written key schema.
- Migrating V1 records or roots into this profile needs separate approval.

**Ownership.** Story 8.12 owns these rules and their codec and admission enforcement. Story 8.7 executes generation rollout and Server activation.

## 7. Failure mapping, buffers and diagnostics

Dapr Encrypt and Decrypt have no provider-side mutation, so no native mutation exists to reconcile. Outcomes are classified only by structural status, never by message text:

| Condition | Outcome |
|---|---|
| Caller cancellation | `OperationCanceledException`, raised after I/O completes and owned buffers are cleared |
| Expiry of the enclosing budget | `Unavailable` |
| gRPC `PermissionDenied` or `Unauthenticated` (directly or inside the SDK exception) | `Denied` |
| gRPC `Unavailable`, `DeadlineExceeded`, `ResourceExhausted`, `Aborted`, or non-caller `Cancelled` | `Unavailable` |
| Any other status or exception (including `NotFound`, `Internal`, `Unknown`, `InvalidArgument`) | `ConsistencyMismatch` |
| Wrap output that is oversized, empty or lacks the scheme prefix | `ConsistencyMismatch` |
| Unwrap output that is not exactly 32 bytes | `ConsistencyMismatch` |

`ReconcileAsync` always returns `Missing`, without transport. Encrypt and Decrypt create no provider-side state, so the exact stable mutation never exists natively, and existing durable state alone decides recovery. Wrap, unwrap and transport outcomes never produce `Missing`, `Invalidated` or deletion. A missing Secret is an operator condition, not proof of absence.

**Buffers.** Owned DEK copies, returned plaintext and envelope arrays (including SDK-returned arrays reachable through `MemoryMarshal.TryGetArray`) are cleared before ownership is released. Copies held by the sidecar, component, Kubernetes or etcd are limitations.

**Diagnostics.** Key addresses, envelopes, key bytes and error text never reach logs, traces, metrics, exceptions or public results.

## 8. Qualification

EventStore owns one isolated lane:
- **Cluster:** a disposable kind cluster (kind 0.31.0, pinned node image) that the lane creates and deletes. The process's ambient kube context and every shared cluster are refused.
- **Runtime:** self-hosted daprd 1.19.3, verified against the runtime lock, with the component's `kubeconfigPath` set to the lane's own kubeconfig. Restricted cases use a ServiceAccount kubeconfig whose Role grants only `get` on the named Secrets.
- **Keys:** RSA-3072 keys generated per run and never committed.
- **State:** PostgreSQL v2 state, as in the existing lifecycle lane.

The lane must pass every selected case with zero skips and assert persisted `WrappedDekV2`, KEK-inventory, lifecycle, fence and index state through the Dapr state boundary. The cases are:
- wrap and unwrap;
- restart with a historical read;
- rotation with retained reads and V2→V2 rewrap equality;
- invalidation, deletion and restore end state;
- a denied ServiceAccount;
- a missing Secret;
- a stopped sidecar;
- cancellation;
- a tampered envelope;
- an envelope-name mismatch;
- a maximum-length address envelope of at most 2,048 bytes;
- no-leak sentinels.

**Platform-blocked limitations.** These are recorded as explicitly blocked, not proven:
- in-cluster sidecar injection and API-token authentication;
- component scopes;
- production workload identity and RBAC separation;
- encryption at rest;
- Secret and etcd backup and restore;
- target-cluster rotation rehearsal;
- the old-key retention policy.

If the lane cannot pass, the profile stays blocked and returns to review. It never falls back to another runtime, provider, format or weaker lifecycle rule. Passing authorizes only the bounded Story 8.7 handoff. Server wiring and Enabled activation, packaging (the manifest stays at 14), release, deployment, Azure 8.6 completion and G5 all remain outside this supplement.

<!-- HX-PP-DAPR-K8S-END -->

## Planning evidence — 2026-11-10 (diagnostic only)

A local self-hosted daprd 1.19.1 used `crypto.dapr.localstorage` with an RSA-3072 key, through the HTTP API. This was not qualification evidence.
- **Envelope size.** A 32-byte DEK produced 675 bytes with a 2-character key name and 928 bytes with a 255-character name, so size = 673 + name length. A 256-character address therefore gives about 929 bytes. Even Kubernetes' 571-character maximum gives about 1,244 bytes, inside the 2,048-byte bound.
- **Name override.** Decrypt with a different caller-supplied key name holding the same key bytes succeeded. A different key failed with a generic 500 status.
- **Envelope format.** The envelope starts with `dapr.io/enc/v1\n`, and its JSON header embeds the key name (`"k"`).

Scratch keys were deleted. Official docs (v1.19) list the component as Alpha, with metadata limited to `defaultNamespace` and `kubeconfigPath`, and key names of the form `[namespace/]secretName/key`.

## Checkpoint 1 approval — 2026-11-10

The finalized spec and this complete supplement were presented. The interactive project owner answered **"Approve and continue."** This approval binds:
- normative SHA-256 `2289212dd2076ebd4a7a6b155f59d2bc05d3da14bff49430c1877c83ea1f0fb0`;
- effective authority SHA-256 `b11cf7679867f7ab383cb007420ee3e55c22401c1b57452dc81ed5ea8899103f`;
- the paired spec's frozen-intent SHA-256 `1c9ef89437b526e8defb3848f03650339586be2b7f130988781286a93977ea4d`.

Approval was recorded at EventStore revision `aa16227bd07f0564a3026d619a5abd973e02656f`. Implementation is authorized only within this supplement. Platform work, Server wiring and Enabled activation (8.7), packaging, release and G5 remain outside it. This is one owner's decision (`single-maintainer-attested`), not independent review or production acceptance.

## Post-qualification note — 2026-11-10 (non-normative)

The real kind lane (daprd 1.19.1, `crypto.dapr.kubernetes.secrets`) refined the planning measurements above. Envelopes written through `Dapr.Client` 1.19.0 embed no key name unless `DecryptionKeyName` is set, so they carry no `"k"` field. They are a fixed 666 bytes for a 32-byte DEK, including at the 256-character maximum address. The 2,048-byte bound therefore has a wide margin. The SDK also hides gRPC failure statuses; the owner's "Accept + track" decision on that is recorded in the build spec and `deferred-work.md`.

## Revision 2 — 2026-11-10 (approved)

Review pass 1 found that an always-`Ambiguous` Reconcile leaves interrupted reservations pending forever and interrupted rewraps `RewrapPending` forever, because the existing 8.5 recovery resolves only on `Missing`. The owner chose **"Return Missing"** and to keep and patch the verified code. Only the §7 Reconcile sentence changed inside the markers.

| Digest | Revision 1 (superseded) | Revision 2 (approved) |
|---|---|---|
| Normative | `2289212dd2076ebd4a7a6b155f59d2bc05d3da14bff49430c1877c83ea1f0fb0` | `e31a6b1d147f9e71bcbad97edc39d556e384fa587fdbdd391ce7e290ecff3034` |
| Effective authority | `b11cf7679867f7ab383cb007420ee3e55c22401c1b57452dc81ed5ea8899103f` | `2c7c509921cf611cae5ec394c9ba093951d9e3693e8740f9a5894b6df915c20d` |
| Paired frozen intent | `1c9ef89437b526e8defb3848f03650339586be2b7f130988781286a93977ea4d` | `b36bbe08191d0db7bf319f920f8025a3c820e2f27bb0fc5dd3842207321bfee1` |

The revision 1 approval does not cover the revision 2 bytes. Affected code waits for explicit approval of revision 2.

The interactive project owner then answered **"Approve revision 2."** The approval binds the revision 2 normative, effective-authority and frozen-intent digests above, recorded while EventStore HEAD was `aa16227bd07f0564a3026d619a5abd973e02656f`. The approved bytes were then uncommitted; the commit that first contains them is recorded in the build spec when it exists. It is `single-maintainer-attested`. Code constants and header comments move to the revision 2 digests.

## Revision 3 — 2026-11-10 (approved)

Dapr.Client 1.19.0 `EncryptAsync`/`DecryptAsync` rethrow gRPC failures on a fire-and-forget task and return empty output, so every provider failure became `ConsistencyMismatch`: outages got no retry, the executor breaker almost never opened, and the rethrown `RpcException` was a latent unobserved task exception. This was gate 2 of Story 8.7 (`deferred-work.md`, "Deferred from: build of spec-8-12-dapr-kubernetes-cryptography.md"). The build spec is [spec-dapr-crypto-error-outcomes.md](spec-dapr-crypto-error-outcomes.md).

The owner chose **Option A** and approved revision 3 as drafted. Only the §2 "Client calls" bullet changed inside the markers: EventStore now calls the generated `Dapr.Protos` 1.19.0 `EncryptAlpha1`/`DecryptAlpha1` client on the calling task, so each call's gRPC status reaches the unchanged §7 mapping. The wire format, key addresses, records, one attempt per call and the excluded-API list are unchanged. Option B (a newer `Dapr.Client`) is recorded only, because no fixed release exists. Option C (`Dapr.Cryptography`) was rejected: it needs a Builds change and reverses the 8.12 exclusion.

| Digest | Revision 2 (superseded) | Revision 3 (approved) |
|---|---|---|
| Normative | `e31a6b1d147f9e71bcbad97edc39d556e384fa587fdbdd391ce7e290ecff3034` | `14eb081c36c1122b337c75ee1d341afc7db0a01ea107ed83596817ddcfd33881` |
| Effective authority | `2c7c509921cf611cae5ec394c9ba093951d9e3693e8740f9a5894b6df915c20d` | `29ec85464835a52d3e4548826b1a5495ceb85e70007e1cbefdea042f852d8c44` |
| Paired frozen intent | `b36bbe08191d0db7bf319f920f8025a3c820e2f27bb0fc5dd3842207321bfee1` | unchanged |

The approval was recorded while EventStore HEAD was `02873c9d4d3da23a53037cb3bda811081d9cd575`. It is `single-maintainer-attested`. Code constants and header comments move to the revision 3 digests. Fences, deployments and leases bound to `2c7c5099…` are refused, as revision 2 refused revision 1 roots; they exist only in disposable lanes. Key records carry no authority.

The owner also accepted one daprd limitation: daprd 1.19.1 returns gRPC `Internal` when Kubernetes refuses a Secret read (403), so a denied ServiceAccount stays `ConsistencyMismatch` under §7. The lane proves `Denied` with an unauthenticated call against a per-run API token, and `deferred-work.md` records the limitation.

Under revision 3, the unchanged §7 phrases "inside the SDK exception" and "SDK-returned arrays" cover the gRPC runtime's exceptions and the buffers it returns, because no `Dapr.Client` cryptography method is called any more. The lane's per-run API token is set on a self-hosted daprd. It proves only that `Unauthenticated` maps to `Denied`. It is not the in-cluster sidecar API-token authentication that §8 keeps as platform-blocked.

## Revision 4 — 2026-11-12 (approved SDK input)

At EventStore HEAD `35131a50028c638321d910f1529d3504b105662c`, the interactive project owner answered **"approve 1.19.1"** to the Story 8.7 audit's Dapr SDK mismatch. This authorizes replacing the section 2 generated-client and SDK input with `Dapr.Protos` and `Dapr.Client` **1.19.1**, already selected by the Builds catalog. The transport stays on generated `EncryptAlpha1`/`DecryptAlpha1` calls on the calling task; this approval does not select the SDK cryptography methods.

Only the four current SDK version references in the section 2 client-calls bullet change. The runtime remains 1.19.1 and components-contrib remains 1.19.0; the legacy-envelope sentence continues to refer to 1.19.0. All request fields, addresses, record schemas, bounds, reader capabilities, failure rules and qualification requirements are unchanged. The revision 3 text and its approvals remain historical evidence in the preceding record and the recorded Git revision.

| Digest | Revision 3 (historical) | Revision 4 (approved) |
|---|---|---|
| Normative | `14eb081c36c1122b337c75ee1d341afc7db0a01ea107ed83596817ddcfd33881` | `3489775e15bdc5b7ffad4a67f37c6372a23d50b213095e26bd45e1514ad285bd` |
| Effective authority | `29ec85464835a52d3e4548826b1a5495ceb85e70007e1cbefdea042f852d8c44` | `5d11b464555ac1f40fde3eadfd03c2a3f984f0770d594b30062a4cc641e34204` |
| Paired frozen intent | `b36bbe08191d0db7bf319f920f8025a3c820e2f27bb0fc5dd3842207321bfee1` | unchanged |

The assurance is `single-maintainer-attested`. Code constants and their bound checks move to revision 4; roots, fences, deployments and leases bound to revision 3 are refused and never restamped. No stored-root migration is authorized. Fresh source/unit and isolated-kind qualification must identify SDK 1.19.1; earlier 1.19.0 results remain historical. Platform custody/cluster, state/fleet/restore/history, Server activation, release and G5 gates remain open.

Revision 4 local verification on 2026-11-12 passed 1,245 core unit tests and all 14 selected isolated-kind crypto cases, with zero failures/skips. The live lane resolved `Dapr.Client/1.19.1` and `Dapr.Protos/1.19.1` and used the lock-verified daprd 1.19.1 binary. No lane cluster or container survived. Commands and limits are recorded in the Story 8.7 SDK approval entry; these results qualify the bounded local handoff only, not the Platform target or Server activation.

## Revision 5 — 2026-12-06 (approved runtime 1.19.3)

At EventStore HEAD `e0ccb00a6`, the interactive project owner answered **"ratify 1.19.3"** after verified `deploy/dapr/qualification/runtime-lock-1.19.3.json` (`SHA-256: b84a92a4d1ce0655ddd7357c1923ff33d28e0f423856e18c6232f20f41037402`) and passing live `daprd 1.19.3` runs. This authorizes updating the section 2 component runtime/components-contrib/lock reference and section 8 lane runtime to Dapr **1.19.3** (components-contrib **1.19.3**, `dapr/dapr@e2d5bfdff0ae1fc04be0ec72a96a195b6564dc70`, `dapr/components-contrib@19e249c945dbbbd187a86ff7b23cd214ba1e1258`, `daprd` binary SHA-256 `eecfb131d22f815492a2e485bc07a2e90031d24dc73c99072d78686618c9ca85`). `Dapr.Client` and `Dapr.Protos` stay on **1.19.1**, generated `EncryptAlpha1`/`DecryptAlpha1` transport, request fields, addresses, record schemas, bounds, reader capabilities, failure rules and qualification requirements are unchanged.

| Digest | Revision 4 (historical) | Revision 5 (approved) |
|---|---|---|
| Normative | `3489775e15bdc5b7ffad4a67f37c6372a23d50b213095e26bd45e1514ad285bd` | `0c1bc65cbeea308997922c1bc8374a34c103bd952d1dd53c7940279da4d71f2a` |
| Effective authority | `5d11b464555ac1f40fde3eadfd03c2a3f984f0770d594b30062a4cc641e34204` | `4263552511dfa994131b17cfe14d070bfd57a90b5e52123e426b49fa0e7b80f5` |
| Paired frozen intent | `b36bbe08191d0db7bf319f920f8025a3c820e2f27bb0fc5dd3842207321bfee1` | unchanged |

The assurance is `single-maintainer-attested`. Code constants and bound checks move to revision 5; roots, fences, deployments and leases bound to revision 4 (`5d11b464…`) or earlier are refused and never restamped. No stored-root migration is authorized. Platform custody/cluster, Story 3.21 Phase B, Story 4.16 Path C1, target PF-02/fleet/restore/history, Server activation, release and G5 gates remain open.
