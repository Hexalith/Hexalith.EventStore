# Publication authority v2

Story 3.19 validates publication records under the GitHub PR, CI and maintainer
approval process adopted on 2026-11-29. These tools validate evidence and grant
no release, deployment or story-completion authority.

`tools/publication-authority.schema.json` defines closed records with
`schema: hexalith.eventstore.publication-authority.v2` and `version: 2`.
The Python validator also checks linked digests, validity, state-specific roles
and assurance. Bounds include five records per chain, 1 MiB per document,
depth 32, up to 100 packages or extensions and 512 characters per identifier.
Duplicate or unknown fields, nonfinite numbers, unsafe paths, symlinks and
oversized files refuse with stable codes.

The lifecycle is `built` → `evidence-candidate-published` →
`evidence-validated` → `release-available` → `production-promoted`.
The structural command checks each prefix and reports `authority: unevaluated`
on success. Malformed input exits 2. An unproven prerequisite or invalid chain
exits 1. Structural success exits 0.

Each record binds its ID, state, immutable subject and source, package identities
and OCI index digest, candidate, validator identity and result, receipt-set digest,
predecessor, issuer and role, PR and CI evidence, matching outcome, issuance and
expiry, revocation and invalidation, publisher and gitlink identities, and
required, achieved and input assurance levels. Each successor binds its
predecessor's full digest. Assurance cannot exceed the weakest input or
predecessor. Expired, future, revoked and invalidated records fail.

An `eventstore-package` subject belongs to `Hexalith/Hexalith.EventStore`.
A `platform-composed-host` subject belongs to `Hexalith/Hexalith.Platform`.
Its eligible EventStore package, extensions, catalog and runtime are part of
the exact subject. Changing the subject or candidate starts a new chain at
`built`. Platform issuer and extension API approvals apply separately to the
composed host. EventStore package receipts stay on their original subject.

The issuer roles in state order are `eventstore-owner`, `release-owner`,
`test-owner`, `release-owner` and `deployment-owner`. A Platform `built`
record uses `deployment-owner`. The numeric GitHub issuer ID matches the
approver's ID.

## Canonical record and PR approval identities

Canonical JSON uses ASCII UTF-8, sorted object keys, compact separators,
`ensure_ascii=true`, decimal integers and ordered arrays. It excludes nonfinite
values, a BOM and a final LF. The lowercase SHA-256 record digest hashes the
canonical object `{"purpose":"publication-authority-record","schemaVersion":2,"record":R}`.
The full preimage includes the approval object. Profile and Builds evidence
use their own encodings.

Each approval binds `repository`, `pr_number`, `head_sha`,
`merge_commit_sha`, `ci_run_id`, `ci_conclusion: success`,
`approver_github_id` and `approved_at`. The PR targets `main` in the
source repository and must be merged. The PR head equals the record's source
SHA and the merge SHA matches GitHub's response. The referenced Actions run
must be completed and successful on one of those exact SHAs. Required checks
are governed through GitHub PR policy. Each predecessor's approval is checked
and the same approval cannot be replayed for another state.

The approver must be a human GitHub user with `admin` or `maintain` permission
in the repository. At `single-maintainer-attested`, an exact-head approval
review or explicit human merge attribution can satisfy the approval. At
`independent`, the approver must have submitted an `APPROVED` review on the
exact PR head and have a different GitHub ID from the author. GitHub peer
review is required once there are at least two human maintainers. The approval
timestamp must match the attributed review or merge and fall within the
record's validity interval.

## Profile and deployment

Only `deploy/dapr/production-profile.yaml` supplies profile bytes. The bounded
read-only `tools/ProductionProfileBridge/Program.cs` bridge calls the genuine Contracts
`ProductionProfileCodec.Decode` and `ProductionProfileValidator.Validate` for v1,
or explicitly selected `ProductionProfileV2Codec.Decode` and
`ProductionProfileV2Validator.Validate` for v2.
It accepts no alternate profile path or generation mode. `tools/profile_bridge_build.py`
captures bounded regular files with safe paths and no symbolic ancestors: the owner
`global.json`, closed bridge project/configuration and fixed observation target, unchanged bridge body, all 38
explicit owner profile sources and separately validated profile/inventory/source
bytes (plus rendered bytes when present). Capture requires complete fixed source and
bridge membership. Before each child, the private snapshot must have exactly the
captured files/directories and SHA-256 hashes; changed, missing, extra or symbolic
members refuse. Checkout edits after capture cannot change compiled or decoded bytes.
These local hashes detect copying/mutation; they authenticate no source.

The SDK-only project has explicit compile items and no project/package references.
Unrelated Contracts sources, Builds imports and Commons dependencies are unnecessary.
Restore, build and execution use fixed arguments, the existing bounded child with
filtered credentials/environment and descendant reaping, private outputs and an
empty private package cache. Cleared package sources/fallback folders and disabled
targeting/runtime pack downloads refuse package fallback; a missing installed SDK
or targeting pack cannot be repaired by fetching. Ancestor build/central-package
imports and build servers/shared compilation are disabled. SDK generators remain
enabled. Exact owner SDK selection is retained; local builds use Debug and CI uses
Release. A zero-exit child must still produce a fresh assembly and a closed genuine
owner result. No checkout project is built directly.

The fixed verifier proves one invocation's input closure inside the existing
installed SDK/runtime/OS trust boundary. Hashes authenticate no source or binary.
Authenticated evaluation first compares all captured/control bytes with the
request's exact-head input and subject bindings and current authenticated file
bytes. It rechecks head before preflight and after owner validation.
Unbound or changed controls cannot launch SDK preflight. Comparison uses raw
bytes without EOL normalization: a verification checkout must preserve exact
Git-blob bytes for bound controls, including `global.json`, even when a normal
working checkout applies an EOL filter. The owner SDK selection policy is unchanged.

Each invocation has a fresh private snapshot, nonce, outputs, home, package caches
and stage contracts binding its captured membership, fixed arguments, exact
filtered environment, installed file identities and preceding generated inputs.
The unchanged owner `global.json`, including `latestPatch`, selects the SDK;
the resolved SDK version is recorded rather than replacing its selection policy.
Preprocessing observes imported files, and target-free MSBuild evaluation resolves
declared task assemblies into that selected SDK before restore. Only the fixed
`BuildProof.targets` is explicitly imported by the bridge. Ancestor build/package
imports, user import wildcards, project-extension imports and workload resolution
are disabled. Caller resolver properties, startup hooks and credentials are not
inherited. The supported SDK workload advertising opt-out
`DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=true` and telemetry opt-out also apply
on first use with a fresh home. Microsoft documents the advertising opt-out in
[.NET CLI environment variables](https://learn.microsoft.com/dotnet/core/tools/dotnet-environment-variables#dotnet_cli_workload_update_notify_disable).

Offline restore precedes a fixed generation/reference-resolution plan. The plan
observes every owner/generated source, reference assembly, analyzer, additional
file, analyzer configuration and task/import input. Inputs must be captured
snapshot bytes, files within the selected installed SDK/pack/runtime roots, or
private outputs with an observed completed SDK producer. Installed identity and
generated-byte checks run again before each stage. The native csc launch is
stopped before exec: its actual SDK-produced response file must contain exactly
the planned source/reference/analyzer/configuration/additional-file sets and
supported compiler option names. Planned file inputs are closed; scalar settings
come from the fixed project/CLI and trusted selected SDK. The verifier does not
add a separate scalar-value configuration policy. Nested or uncontrolled response
files refuse. SDK
analyzers and source generators remain enabled; their private generated files and
fresh assembly/runtime files are checked before owner execution. Post-build
observations must agree with the plan. Preprocessing or exit zero alone cannot
establish proof.

Process and network observation currently requires Linux x86-64 with `/proc`,
`ptrace` descendant tracing, seccomp observation filters and `PTRACE_GET_SYSCALL_INFO`. Temporary and SDK paths must be plain absolute paths without MSBuild property/list
metacharacters. The supported SDK execution shape uses the selected SDK's native `Roslyn/bincore/csc` apphost.
The observer follows every thread/fork/exec through termination; unexpected
executables, Internet socket attempts, execveat and io_uring refuse. Only the
fixed SDK command, csc and SDK first-use OS permission probes (`sh -c umask`,
`ls -ld` on private paths) are supported. Runtime mappings identify installed
shared-runtime roots. This observes the trusted toolchain; it is not a sandbox
or binary attestation. Unsupported resolution/observation shapes, missing packs,
unavailable tracing, incomplete receipts, mutations and no-op children retain
`PROFILE_BUILD_INPUT_PROOF_UNAVAILABLE` before the affected SDK stage or its
successor. The existing bounded child still controls time, output and descendant
reaping unchanged.

A successful genuine owner result carries an in-memory capability created only
by that fresh verifier invocation. Caller JSON and saved results cannot supply
it. Only this build-input prerequisite is discharged; structural validation
remains non-authorizing and the remaining authority verifiers still refuse.
`tools/tests/check_production_profile_bridge.py` exercises the real bridge and
Python child in disposable source copies, with poisoned unrelated Contracts and
ancestor build/package configuration and without Builds/Commons/Tenants sources;
fixture success grants no authority. Both infrastructure and
resolved digest domains remain exactly as documented in
[production profile v1](production-profile-v1.md) and
[production profile v2](production-profile-v2.md), respectively.
It refuses noncanonical bytes and uses external expected app/component coverage.

The separate `deploy/dapr/production-composing-inventory.json` has exactly
`schema: hexalith.eventstore.production-composing-inventory.v1` or explicit
`schema: hexalith.eventstore.production-composing-inventory.v2`, `source`
(`path`, `sha256`), `expectedApplicationIds`, `expectedComponentIds`. Its source
must be a separately bound composition inventory, never the profile or itself.
Its schema selects the owner decoder without fallback; mismatched versions refuse.
V2 expected component coverage includes every infrastructure and Dapr instance.
The snapshot helper, bridge project/configuration/body, both version contracts and
every owner `ProductionProfile*.cs` source, including
the shared canonical writer and binding checks, remain required execution and
lifecycle subject bindings. No production coverage file is published by this
construction. Declared coverage
alone does not establish exhaustive authenticated Platform composition.

Promotion additionally binds environment, both profile digests, inventory bytes,
rendered deployment bytes and deployment SHA-256. The latter preimage is canonical
`{"purpose":"publication-rendered-deployment","schemaVersion":1,"oci_index_sha256":O,"profile_sha256":P,"rendered_sha256":D}`.
The closed structured owner result must report structural success, no issues,
unevaluated authorization/qualification and both matching digest domains. Ordinary
SDK diagnostics may precede that result; empty or no-op output refuses. The
validated profile's environment/rendered digest and composed-host digest agree
with the promotion/subject bindings. Package IDs, versions and digests match the
profile's package artifacts; the server package digest belongs to that set.
Extensions, catalog content and runtime image digests also agree exactly. These
are declaration associations, with qualification and build-input proofs separate. Changing a deployment, profile,
source, workflow, inputs, registry or revocation state invalidates consumption.

## Fixed authority boundary

Version 2 uses approval invalidation in the record rules for changes to the
approval evidence. Each transition verifies its whole predecessor chain and
authenticated PR and CI evidence. The validator also requires exact current-head
bindings for implementation and schema, architecture and release workflow,
owner profile sources, records, profile, composing inventory and its source,
and rendered deployment inputs where applicable.

The AD-26 status check reads the bound `architecture.md`. A single
`[ADOPTED]` heading passes the status check. `[ASSUMPTION]` reports
`AD26_NOT_ADOPTED`. A missing, duplicate or unrecognized heading reports
`AD26_STATUS_INVALID`. The adopted production target still requires separate
qualification proof. Offline `evaluate` reports
`PR_APPROVAL_VERIFICATION_REQUIRED` and returns
`hexalith.eventstore.publication-authority-result.v2` with `result: FAIL`
and `authority: unproven`.

The tracked release workflow pins the Builds publisher revision. The EventStore
Git tree pins the Builds gitlink. Both revisions must match the record.
`RELEASE_EVIDENCE_CODEC_UNAVAILABLE` remains until the approved Builds
`ReleaseEvidenceCodec` is integrated. Fresh verified profile bridge execution
is required to clear `PROFILE_BUILD_INPUT_PROOF_UNAVAILABLE`.

The remaining fixed verifiers cover G-RUNTIME-PARITY (Story 3.15), exact runtime
and broker qualification (3.21), production components and physical-target
isolation (5.7), activated catalogs (5.13), scheduler and placement restore (7.22),
append protection (4.16) and workload issuer approval (AD-36). Composed hosts
also require Platform issuer and extension API verifiers. Planning status,
package availability and saved or synthetic results cannot satisfy those gates.
