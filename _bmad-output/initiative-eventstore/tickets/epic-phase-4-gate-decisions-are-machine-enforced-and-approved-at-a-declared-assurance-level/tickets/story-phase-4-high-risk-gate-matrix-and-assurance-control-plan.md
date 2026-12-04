---
title: Story 9.2 authenticated command status-link gate
type: feature
created: '2026-11-22'
status: done
route: dispatch
review_loop_iteration: 0
story_key: 9-2-phase-4-high-risk-gate-matrix-and-assurance-control
baseline_commit: 8319318850530d756db5b8b7555d0b9f804361e9
context:
- '{project-root}/AGENTS.md'
ticket: 2
v6_key: 9-2-phase-4-high-risk-gate-matrix-and-assurance-control
---

<frozen-after-approval reason="EventStore API and Test owner gate scope">

## Intent

Let the Phase 4 gate and readiness workflows verify Story 2.15’s evidence that a generated command status link uses a MessageId valid for the declared grammar. The matrix already identifies the subjects, CI jobs, required tests and approving roles for G-STATUS-ID. Enroll that binding in the existing assurance control.

## Boundaries & Constraints

Qualify the exact EventStore revision, workflow bytes and current completed attempt. Require successful results from the two jobs named by the matrix, including their actual checkouts, authenticated Actions checks and artifact uploads. Separately require a successful dedicated Phase 4 evaluation and the registered owner’s time-separated attestation to issue a decision. Recheck the inputs when consuming both the gate and readiness decisions.

Give the ambiguous numeric arguments and truncated length boundaries in the existing generator theories a stable identity derived from the actual runtime type or length. Preserve the inputs and behavioral assertions. The acceptance scope covers the generated Location, both declared grammars and the owner’s existing case inventory. Story 2.15 retains the gateway GET fallback decision and its own completion process.

| Scenario | Expected outcome |
| --- | --- |
| Verified jobs and required cases, matching subjects, approval and completed seal | Issue a G-STATUS-ID decision and accept it as one readiness prerequisite. |
| Wrong checkout, workflow, attempt, job, producer or archive | Refuse and identify the failed check. |
| Required case omitted, duplicated, skipped, failed or indistinguishable from another | Refuse even if the summary reports the expected total. |
| Changed gate result, superseded attempt or withdrawn approval at consumption | Refuse the affected decision and attribute a readiness refusal to G-STATUS-ID. |

</frozen-after-approval>

## Code Map

- `_bmad-output/implementation-artifacts/phase-4-gate-risk-matrix.json` declares 19 subject paths and the EventStore API and Test evaluator roles. `spec-2-15-messageid-only-command-status-identity.md` records the approved cases.
- `.github/workflows/ci.yml` and its pinned Builds workflow publish `contracts-test-results` and `blocking-test-results` from `ci / contracts` and `ci / build-and-test`. The existing jobs supply the four Release TRXs.
- `tools/phase_4_tenant_gate.py` verifies Actions jobs, checkout and upload logs, artifact provenance, archive bytes and compiled TRX identities. Its existing consumers require overall successful owner runs. G-STATUS-ID credits the two jobs its matrix declares.
- `tools/phase_4_transition.py`, `tools/phase_4_gate_decision.py` and `tools/phase_4_readiness.py` control request binding, sealed consumption and readiness rechecks. The OQ8 availability entry point accepts only its own gate.

## Tasks & Acceptance

- [x] Update `tests/Hexalith.EventStore.RestApi.Generators.Tests/RestApiGeneratedControllerErrorSemanticsTests.StatusIdentity.cs` and verify that the actual Release TRX distinguishes the five typed numeric cases and the 128/129-character boundaries.
- [x] Add the fixed G-STATUS-ID verifier under `tools/`. Check the declared grammar cases, generator source assertions, every runtime status theory, Sample runtime cases and Server catalog declarations. Bind the verifier, full declaration and authenticated result to the decision.
- [x] Wire the closed claim and result through `tools/phase-4-transition.schema.json`, the three controls above and `.github/workflows/phase-4-high-risk-gate-pass.yml`. Enroll the gate in readiness with the existing late approval and attempt checks.
- [x] Extend `tools/tests/test_phase_4_transition.py`, `tools/tests/test_phase_4_gate_decision.py` and the readiness schema fixture. Exercise the normal CLI paths with a positive control, evidence substitutions and late revocation.

Given a qualifying current run, when a sealed gate decision is consumed, then its evidence identifies the actual CI attempt, producers, artifacts and passing cases. Given a valid status-link decision alongside an unavailable readiness prerequisite, when readiness is evaluated, then that other prerequisite still blocks READY.

## Implementation Notes

The status-link verifier checks the two producing jobs and both archives on the exact CI attempt. It credits 166 named cases across four Release reports. The dedicated workflow can issue the gate decision after its separate successful seal and owner approval. Readiness now has three enrolled owner verifiers. Its acceptance still requires all 15 prerequisites.

## Spec Change Log

## Review Triage Log

| Finding | Verdict and disposition |
| --- | --- |
| Blind 1 · Producer archives at issuance | High. A current attempt can outlive either archive. Recheck the pinned archives at both decision boundaries. |
| Blind 2 · Execution ID collision | Medium. Only scoped results participated in the uniqueness check. Account for unrelated rows sharing a credited execution ID. |
| Blind 3 · XML namespace | Medium. Wildcard element queries admitted other report formats. Require the namespace emitted by the Microsoft TRX reporter. |
| Blind 4 · Encoded document declaration | Medium. The byte-level scan and XML decoder handled alternate encodings differently. Enforce the supported reporter format at the parser boundary. |
| Blind 5 · Reporter and fixture coupling | Medium. Synthetic reports derive names from the adapter and cannot detect a reporter-format change. Exercise the real Release report in automated verification. |
| Blind 6 · Report cardinality | Medium. The schema permitted a single entry for any assembly. Encode and test the four fixed cardinalities. |
| Blind 7 · Gate identity on refusal | Medium. Wrong-transition validation preceded gate selection. Preserve the recognized gate in the dedicated CLI diagnostic. |
| Blind 8 · New passing cases | False as a qualification defect. The owner binding covers a fixed inventory. Unknown cases in the covered classes require an inventory update before qualification. Document this condition. |
| Blind 9 · Verification record | Low. Intake results preceded the implementation run. The final verification below records the new Release results and case identities. |
| Blind 10 · Repository updates in review diff | False as a product change. The operator requested the repository updates before the build. The BMAD epic-context refresh records current dependencies. |
| Edge 1 · Readiness inventory limit | Medium. A legal request with 100 subjects and 100 evidence files can produce 212 input records after the extra verifier. Correct the previous limit of 211. |
| Edge 2 · Late archive expiry | High. The earlier readiness lookup checked the attempt alone. Verify archive availability again before issuing the aggregate. |
| Edge 3 · Assembly identity across rows | Medium. Different framework versions and assembly locations individually matched the original expression. Enforce a common .NET 11 Release assembly for each report. |
| Edge 4 · Unrelated execution identity | Medium. An unrelated result could share a credited execution ID. Include these collisions in the report check. |
| Edge 5 · Alternate XML encoding | Medium. An encoded declaration could reach the XML parser. Align supported encoding and declaration checks. |
| Verification 1 · Reporter integration | Medium. The original positive fixtures stayed green when C# display labels diverged. Exercise the real generator report in the fixture workflow. |
| Verification 2 · Hosted schema checks | Medium. Local Draft 2020-12 assertions were absent from the Phase 4 fixture workflow. Run them there. |
| Verification 3 · Misplaced archive member | Medium. Changed archive bytes and assembly paths exercised different checks. Repin an intact report in the wrong directory and require refusal. |
| Verification 4 · Maximum readiness input count | Medium. The reviewer reproduced a runtime result with 212 inputs that the schema rejected. Cover the boundary and the matching runtime contract. |

## Verification

Intake at the baseline above passed all 147 matrix fixtures and the readiness schema test. The live matrix exited 1. All five standard rows passed their structural checks and all twelve high-risk rows reported insufficient assurance.

The two archive SHA-256 values matched the GitHub artifact metadata for historical run 44780281320 at `db5db24707a2468e69cf86016c3bba2f3fb5d516`. Its reports contained 65 grammar, 71 runtime status, 20 Sample and 8 Server results. Three numeric theory rows displayed the same value of 1, and two displayed the same value of 2. The report omitted their CLR types. This run informs the test design. [Historical CI run](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/44780281320)

The local Release generator project passed all 276 tests with zero skips. Its TRX reproduced the same five numeric rows under two names. All five execution IDs differed from the historical run, so the IDs cannot identify those cases across runs.

For implementation, run the changed Release test project and inspect the emitted TRX, then run the Phase 4 transition, gate-decision, risk-matrix and story-completion suites and the readiness schema check. Report the live matrix separately. The intake AppHost built with zero warnings and errors, then Aspire exited 2 while creating its connection directory under the read-only user profile. `aspire describe` found no running AppHost.

### Post-review verification on 22 November 2026

The reviewed working tree is based on EventStore `8319318850530d756db5b8b7555d0b9f804361e9`. A clean local clone with only the pinned Builds submodule initialized ran the new generator fixture step in package-reference mode. All 276 Release tests passed with zero skips. The reporter check verified 73 generator cases, including **Int16 1, Int64 1, Int64 2, Double 1, Byte 2** and the **128- and 129-character** boundaries. The actual generator TRX contained 71 distinct runtime rows for 71 cases.

The gate workflow evaluated and consumed four locally emitted Release TRXs against synthetic GitHub responses. It credited 65 Contracts, 73 Generator, 20 Sample and 8 Server cases. The previous generator report and a same-count typed-case substitution both failed. The changed fixture workflow also runs the Draft 2020-12 checks. Its exact schema setup and test commands passed locally.

| Post-review checks | Local result |
| --- | --- |
| `test_phase_4_transition.py` | 67 passed across three isolated unittest processes |
| `test_phase_4_gate_decision.py` | 19 passed |
| `test_phase_4_gate_risk_matrix.py` | 147 passed |
| `test_phase_4_story_completion.py` | 32 passed |
| `tools/tests/check_phase_4_readiness_schema.py` | 2 passed |
| Live matrix | Exit 1. Five standard rows passed their structural checks. All twelve high-risk gates reported insufficient assurance. G-STATUS-ID requires a live seal and a registered owner’s attestation. |

The separate Story 5.3 scanner suite passed 36 of 38 tests. Two tests required a fresh NuGet restore in an isolated process. The probe failed at restore with NU1301 because it could not reach `api.nuget.org:443`. The scoped 9.2 checks above ran successfully. Hosted execution and owner attestation remain outstanding for the new gate.


## Migrated epic acceptance criteria

**Given** `_bmad-output/implementation-artifacts/phase-4-gate-risk-matrix.json`
**When** `python3 tools/validate-phase-4-gate-risk-matrix.py _bmad-output/implementation-artifacts/phase-4-gate-risk-matrix.json` runs
**Then** the matrix enumerates exactly the 17 gates PRD G-HIGH-RISK lists, each `high-risk` or a reason-coded `standard-control`
**And** omissions, unknown gates, new unclassified gates, and reasonless classifications are rejected.

**Given** a high-risk entry
**When** it is validated
**Then** it binds its exact command, trigger, subject and evidence identities, pass condition, author and evaluator roles, required and achieved assurance level, and guarded transition
**And** the assurance check rejects `independent` labels backed by fewer than two distinct human identities, self-approval or identity aliasing (one account in two roles, as in the Story 3.15 registry) labelled `independent`, tool-persona (such as `bmad:*`) or CI identities counted as human approvers, attestations less than 24 hours after the authenticated latest subject-changing push to `main`, a level below the required one, and missing seals, each proven by an observed failing fixture.

**Given** an owner-role registry fixture naming one human and another naming two
**When** the required level is computed
**Then** it is `single-maintainer-attested` for the first and `independent` for the second, with fixtures proving the switch
**And** a downstream record (`READY`, `release-available`, `production-promoted`, consumer removal) carries the lowest assurance level of its inputs.

**Given** the matrix, validator, and CI fixture suite
**When** CI runs
**Then** a required fixture job blocks merges and proves every rejection path with an observed failing negative fixture beside a positive control
**And** a separate, non-required live-evaluation job runs on every push to `main` and publishes a retrievable, content-bound PASS or FAIL without blocking merges; its result is evidence only and never a seal
**And** the matrix inputs are content-hashed so that edits invalidate the result, and the jobs use a new workflow file under the Epic 9 truthful-FAIL CI rule.

**Given** a high-risk gate result to PASS, a story recorded against a high-risk NFR to `done`, readiness, `release-available`, `production-promoted`, or consumer removal is attempted
**When** its dedicated transition workflow, owned by this story beside the matrix validator, runs for that one guarded transition
**Then** the transition is effective only when its validator retrieves a passing result from the CI platform for a required run of that workflow on the exact head SHA and workflow-file digest, under the platform's authenticated CI identity, bound to that transition and its subject and evidence identities
**And** it requires approval at the registry-computed Assurance Control level (OR10, OR13); a missing or failing seal blocks only that transition and never `main`
**And** required means enforcement by the guarded transition's validator, never a branch-protection or ruleset check on `main` that a bypass push can skip.

**Given** an owner attestation or ratification, including an AD-26 record, is consumed by a guarded transition
**When** that transition's sealed run validates the record
**Then** the record binds its required assurance level, subject digest, and authenticated attestation evidence, and the consuming run checks the required level and 24-hour separation from the authenticated latest subject-changing main push and computes and labels the achieved level
**And** the seal attaches to the transition rather than the owner record; the record never seals itself, and every downstream record carries the lowest assurance level of its inputs.

**Given** a guarded transition consumes a predecessor validator result, such as `evidence-validated`
**When** its sealed run checks that predecessor
**Then** it retrieves the validator from the pinned commit bound by the predecessor record and re-runs it inside the consuming transition's sealed run
**And** a validator-identity mismatch or failing re-validation voids the predecessor and blocks the consuming transition.

**Given** the transition seal and predecessor rejection paths
**When** their fixtures run
**Then** a missing or failing seal, a non-required live result offered as a seal, an author-supplied result file, an unauthenticated CI identity, a wrong transition, stale head SHA, changed workflow-file digest, changed subject or evidence identity, and mismatched or failing predecessor validation are each proven rejected by an observed failing negative fixture beside a positive control
**And** a truthful live FAIL leaves merges unblocked while the attempted guarded transition remains blocked; no guard is green by construction.

**Readiness and tenant handoff (21 November 2026).** For G-TENANT, consume the exact EventStore/Tenants workflow subjects and fresh-backend receipts recorded by Story 2.14. Exercise the NFR2 story-completion adapter for both spec and tracker, including a mismatched subject and missing attestation. For G-READINESS, the Product and Test owners must define the first sealable request and the subsequent authenticated consumption under PRD §11.4. Specify the 15 business and coverage inputs, subject identities, approvals, and the order for computing G-HIGH-RISK, G-READINESS and `READY`. A missing predecessor, approval or successful authenticated run must refuse the transition.

**Given** G-RUNTIME-PARITY is evaluated under this control
**When** the Assurance Control evaluation completes
**Then** that evaluation is follow-on work that reopens Story 3.15 only if it rejects the evidence
**And** any new receipt set follows the G-RUNTIME-PARITY re-mint rule.

**Audit acceptance addition (2026-11-20).** Separate the fixture inputs for a genuinely unbound gate, the G-RUNTIME-PARITY follow-on and a bound G-TENANT request missing required subjects. Assert the applicable refusal for each, including `GATE_UNBOUND` and `SUBJECT_MISMATCH`, and prove refusal precedes command execution. Run the complete transition fixture suite and report the live matrix separately. A passing fixture suite supplies no seal or attestation.

**Readiness binding order (2026-11-25).** The readiness request enrolls owner verifiers for G-OQ8, G-TENANT and G-STATUS-ID. Twelve prerequisites still refuse:

- the standard controls G-BASELINE (9.3), G-CLAUSE (9.4), G-NFR8 (6.3), G-NFR18 (6.7) and G-NFR-OWNERSHIP (9.5 owner result) enroll as artifact approvals;
- the unbound rows G-COMPAT (3.18), G-AUTH-HOSTS (5.11), G-RUNTIME-PARITY (3.15), G-PUBLICATION-AUTH (3.19), G-CONSUMER (3.20), G-MVP-COVERAGE (9.5) and G-APPEND (4.16, once owner decision D1 path A yields a qualified capability) enroll once their owners bind them.

Story 9.2 stays in progress until every enrolled path has authenticated use on its exact subject ([proposal](../../../sprint-change-proposal-2026-11-25.md)).

**Current reconciliation (2026-11-29):** Superseded by [sprint-change-proposal-2026-11-29.md](../../../sprint-change-proposal-2026-11-29.md) and [spec-phase-4-governance-simplification.md](../../../../implementation-artifacts/spec-phase-4-governance-simplification.md), which retired the custom Phase 4 risk-matrix, transition, story-completion, and gate-decision scripts, schema, data files, and tests in favor of standard GitHub PR + required green CI checks + explicit maintainer PR approval/merge; the row is closed `done` by supersession.

## Prior builds


### spec-9-2-phase-4-high-risk-gate-matrix-and-assurance-control.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-9-2-phase-4-high-risk-gate-matrix-and-assurance-control.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** G-HIGH-RISK (OR10, OR13) is FAIL/BLOCKED. No matrix classifies the 17 PRD Phase 4 gates, and nothing computes or checks the Assurance Control level, so a high-risk result can overstate the assurance behind it.

**Approach:** Add a tracked gate risk matrix, the first owner-role registry, and an offline stdlib validator that rejects incomplete classification and overstated assurance. Prove every rejection with fixtures in a new dedicated workflow whose live job reports a truthful FAIL. Scope is Story 9.2 ACs 1–4 plus the record checks of AC 6 (owner split, 2026-11-15).

**Decisions (owner, 2026-11-15):**
- **Location:** track `_bmad-output/implementation-artifacts/phase-4-gate-risk-matrix.json` and `owner-role-registry.json`. Drop the `evidence/` segment from `prd.md:711` and from the Story 9.2 AC.
- **Story 9.1 dependency:** mirror the approved Story 9.3 clarification into Story 9.2 and the G-HIGH-RISK row. Deleted 9.1 tooling is not a prerequisite. This `/bmad-build 9.2` request is the owner's authorization, recorded here.
- **Classification:** 12 gates are `high-risk`: G-OQ8, G-TENANT, G-STATUS-ID, G-APPEND, G-COMPAT, G-AUTH-HOSTS, G-RUNTIME-PARITY, G-PUBLICATION-AUTH, G-CONSUMER, G-HIGH-RISK, G-MVP-COVERAGE and G-READINESS. Five are `standard-control`: G-BASELINE `planning-consistency`, G-CLAUSE `traceability-accounting`, G-NFR8 `approved-spec-no-seal`, G-NFR18 `documentation-review` and G-NFR-OWNERSHIP `ownership-accounting`.
- **Required check:** the fixture job is added to the `main` ruleset only on the owner's go-ahead, after its first green run on `main`. Record the command; this build does not run it.

## Boundaries & Constraints

**Always:** Pin the 17 gate IDs in the validator independently of the matrix, and also reject any PRD gate-table row the matrix omits. Compute the required level from distinct registry humans: one gives `single-maintainer-attested`, two or more give `independent`; `bmad:*` and CI identities never count. Compute the achieved level from evidence and reject a declared label that differs. A downstream record carries the lowest level of its inputs. Bind the live result to the source SHA, the workflow SHA-256 and every input SHA-256; it is evidence, never a seal. Follow the Story 4.17 validator, test and workflow conventions.

**Never:**
- Seal-retrieving transition workflows, GitHub API calls or predecessor re-validation (deferred in `deferred-work.md`, 2026-11-15).
- The G-RUNTIME-PARITY evaluation (AC 9 is follow-on work).
- Attestations, seals or a passing achieved level for any real row.
- Edits to `.github/workflows/ci.yml` or `docs/ci.md`, or recreating deleted Story 9.1 or 3.15 evidence machinery.
- Readiness, release, deployment or migration authority.
- A commit, push or GitHub settings change without a further instruction.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|---------------|---------------------------|----------------|
| Real repository | 17 classified rows, registry naming one human, no attestations or seals | Classification passes; each high-risk row fails on unbound fields or achieved `none` below required | Exit 1, truthful FAIL per row |
| Positive control | Fixture with complete bindings, a seal record, an attestation ≥ 24 h after the last subject commit, correct labels | PASS | Exit 0 |
| Inventory drift | Missing, duplicate or unknown gate; PRD row absent from matrix; invalid classification; standard row without reason code | Reject | Gate-ID diagnostic |
| Overstated level | `independent` with one human; approver is the author; approver aliases the author (same GitHub numeric id); `bmad:*` or CI approver | Reject | Per-row code |
| Window and binding | Attestation < 24 h after the last subject change; subject digest mismatch; achieved above `none` without a seal; declared required ≠ computed; achieved below required | Reject | Per-row code |
| Registry switch | Registry fixture naming one human, another naming two | Required level `single-maintainer-attested`, then `independent` | — |
| Downstream | Record declares a level above the lowest of its inputs | Reject | Record diagnostic |
| Bad input | Missing, unreadable, symlinked or malformed JSON | Reject | Exit 2 |

</frozen-after-approval>

## Code Map

- `_bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md:697-715` -- gate table with the 17 rows; `:711` G-HIGH-RISK, `:216` Assurance Control, `:734` and `:736` OR10/OR13.
- `_bmad-output/initiative-eventstore/archive-v6/epics.md:7902-7962` -- Story 9.2 ACs; `:7975` the Story 9.3 clarification wording.
- `tools/validate-oq8-governing-design.py`, `tools/tests/test_oq8_governing_design.py`, `.github/workflows/oq8-governing-design.yml` -- reuse their conventions:
  - stdlib only, with `read_local` refusing symlinks;
  - temporary-repository fixtures;
  - `actions/checkout@3d3c42e5aac5ba805825da76410c181273ba90b1 # v7.0.1` with `persist-credentials: false`;
  - separate fixtures and live-evaluation jobs, reporting to `$GITHUB_STEP_SUMMARY`.
- `.gitattributes`, `.editorconfig` -- `*.py` is already LF; add LF rules for the new JSON files so their digests are stable.
- `scripts/check-committed-files.sh` -- new tracked files must stay outside `evidence/` and under 1 MiB.
- Identity format from the deleted 3.15 registry (`git show cdad82781`; do not restore it): `github:<login>` and `bmad:<persona>`. The owner is `github:jpiquot`, numeric id 6775094.

## Tasks & Acceptance

**Execution:**
- [x] `_bmad-output/implementation-artifacts/owner-role-registry.json` -- identities (`id`, `kind`: human, tool-persona or ci; GitHub numeric id for humans) and each PRD owner role mapped to an identity; the owner holds every role.
- [x] `_bmad-output/implementation-artifacts/phase-4-gate-risk-matrix.json` -- the 17 rows, classified as decided.
  - High-risk rows bind command, trigger, subject paths, evidence identity, pass condition, author and evaluator roles, required and achieved level, guarded transitions, `attestations: []` and `seal: null`.
  - A binding not yet defined is `null`, with its owning story named, so it fails truthfully.
  - Add one READY downstream record over all high-risk rows.
- [x] `tools/validate-phase-4-gate-risk-matrix.py` -- the validator, taking `<matrix>` with the registry path read from the matrix: exit codes 0/1/2, stable per-row codes, and `--result <path>` writing a JSON result with input digests.
- [x] `tools/tests/test_phase_4_gate_risk_matrix.py` -- one negative fixture per code beside a positive control, temporary Git repositories with fixed commit dates, CLI exit codes, and a real-repository truthful-FAIL assertion.
- [x] `.github/workflows/phase-4-gate-risk-matrix.yml` -- with `contents: read`:
  - job `fixtures`, named `Phase 4 gate risk matrix fixtures` (the ruleset context), runs on push and PR to `main` and on dispatch;
  - `live-evaluation` runs on push to `main` and on dispatch with `fetch-depth: 0`, exits with the validator status, and uploads the result artifact `if: always()`.
- [x] `.gitattributes`, `.editorconfig` -- LF rules for both JSON inputs.
- [x] `prd.md:711`, Story 9.2 in `epics.md`, `epic-9-context.md` -- apply the location and Story 9.1 decisions. Change nothing else in the gate rows.

**Acceptance Criteria:**
- Given the fixture suite, when it runs, then each rejection path fails with its code and the positive control passes.
- Given the real matrix, when the live job runs on `main`, then it publishes FAIL bound to the SHA and digests, merges stay unblocked, and no row claims an achieved level above `none`.
- Given an edit to any input, when the validator re-runs, then the recorded digests change.

## Implementation Notes

2026-11-15 build, uncommitted on baseline `9d715d480`.

**Choices the spec left open:**
- The validator pins each gate's classification and standard-control reason code, beside the 17 IDs. Reclassifying a high-risk gate to escape the control therefore fails with `CLASSIFICATION_MISMATCH` or `REASON_MISMATCH`.
- It also rejects a pinned gate missing from the PRD table (`PRD_GATE_ABSENT`), an attestation dated after the evaluation (`ATTESTATION_FUTURE`), and any uncommitted, untracked or ignored subject change, because the last authored change is then not a commit (`SUBJECT_HISTORY_UNAVAILABLE`).
- Each high-risk row names an `author` identity, so the independence check can compare GitHub numeric ids. A null binding names its owner in `binding_owner` (`Story <n.m>`, or `OR1` for G-READINESS, which has no owning story).
- An attestation counts only if its role is one of the row's evaluator roles and the approver holds it. Registry roles are held by humans only.
- Review fixes (2026-11-15): each attestation also binds `required_level` (must equal the registry-computed level, `ATTESTATION_LEVEL_MISMATCH`) and `row_sha256`, the SHA-256 of the row's canonical JSON (`sort_keys`, separators `,` and `:`) without `attestations`, `seal` and `achieved_level` (`ATTESTATION_ROW_MISMATCH`). The registry path is pinned to `_bmad-output/implementation-artifacts/owner-role-registry.json`. Exactly one READY record is required, and a non-READY record must consume every high-risk gate whose `guarded_transitions` names it.
- Registry roles: the six PRD glossary owner roles, plus the evaluator roles that the high-risk rows bind (`test-owner`, `architecture-owner`, `epic-owner`, `eventstore-api-owner`, `persistence-owner`, `tenants-owner`, `folders-content-owner`). `github:jpiquot` holds all of them. `bmad:murat` (tool persona) and `github:github-actions[bot]` (CI, the only valid seal identity) hold none.
- Bound rows: G-OQ8 and G-HIGH-RISK. The G-OQ8 subject is the imported design, licence and provenance plus its validator, test and workflow. The G-HIGH-RISK subject is this validator, its tests, workflow and the registry. Both workflows are LF in `.gitattributes` and `.editorconfig`. The matrix is excluded because attestations live inside it, which would make the subject digest circular. The other ten high-risk rows are null bindings: G-RUNTIME-PARITY and G-CONSUMER name deleted or absent tools under the ignored evidence folder.
- The PRD G-HIGH-RISK result cell's first sentence now says the versioned matrix, owner-role registry, offline validator, classifications and assurance-level checks exist (Story 9.2, CI pending), while sealed validation and guarded transitions remain absent. OR10 and OR13 name Story 9.2 as in progress.

**Owner go-ahead step, run 2026-11-15 on the owner's go-ahead** after the first green `fixtures` run on `main`:

```bash
export GH_CONFIG_DIR=~/.config/gh
gh api repos/Hexalith/Hexalith.EventStore/rulesets/14479516 > ruleset.json
jq '{name, target, enforcement, conditions, bypass_actors, rules: [.rules[] | if .type == "required_status_checks" then .parameters.required_status_checks += [{"context": "Phase 4 gate risk matrix fixtures", "integration_id": 15368}] else . end]}' ruleset.json > ruleset-put.json
gh api --method PUT repos/Hexalith/Hexalith.EventStore/rulesets/14479516 --input ruleset-put.json
```

**Local verification (2026-11-15):**
- `python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_gate_risk_matrix.py'`: 147 tests OK. This includes 113 generated negative fixtures over all 45 codes. Separate scratch-copy mutation checks disabled 26 guards one at a time, and each turned the suite red.
- `python3 -B tools/validate-phase-4-gate-risk-matrix.py _bmad-output/implementation-artifacts/phase-4-gate-risk-matrix.json`: exit 1. All 12 high-risk rows FAIL at achieved `none`, with `SEAL_MISSING`, `ATTESTATION_MISSING` and `ACHIEVED_BELOW_REQUIRED`, and ten add `BINDING_UNBOUND`. The 5 standard rows and the READY record (`none`) pass.
- `python3 -B -m unittest discover -s tools/tests -p 'test_oq8_governing_design.py'`: 111 OK. The OQ8 live check exits 0.
- `actionlint`, `bash scripts/check-committed-files.sh` (tracked, and `--staged` on a temporary index holding the new files), `git diff --check` and `git diff --exit-code HEAD -- .github/workflows/ci.yml docs/ci.md`: all pass.
- CI: see **CI run** under Verification.

## Spec Change Log

## Review Triage Log

Review pass 1 (Blind Hunter BH, Edge Case Hunter ECH, Verification Gap VG; 2026-11-15):

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| BH-01 | medium | patch P1 | Reproduced: changing a passing row's `command`, `pass_condition`, `trigger` or `evidence_identity` after attestation keeps exit 0. The PRD row invalidates the row on any binding change. Attestations bind a canonical row digest. |
| BH-02 | low | patch P4 / reject | The G-OQ8 subject omits its validator, test and pinned-digest workflow, so a weakened validator keeps the attestation; added to the subject. Not adding the PRD to G-HIGH-RISK's subject: the gate table is re-checked live on every run, and frequent PRD edits would restart the window. The matrix is covered by P1 row digests plus the classifications pinned in the validator. |
| BH-03 | medium | reject (intent) | Real: a shape-valid seal record plus an attestation computes `single-maintainer-attested`. The frozen I/O positive control requires exactly this offline PASS, and Never forbids GitHub API calls. Seal retrieval is the deferred transition work, and results say `seal: false` with authority `none`. |
| BH-04 | medium | patch P1 | AC 6 requires the record to bind its required level; `ATTESTATION_KEYS` lacks it, and an attestation can be copied between rows. Same fix as BH-01. |
| BH-05 | low | reject | One `seal` per row cannot hold per-transition seals. Designing them is the deferred seal-workflow work, which may revise the schema; recorded in D1. |
| BH-06 | low | reject | A shallow clone makes the last change later (fails closed: false `ATTESTATION_WINDOW`, never an overstated level), and the live job uses `fetch-depth: 0`. Self-declared Git and attestation times need platform verification, which the intent defers (D1). |
| BH-07 | medium | patch P2 | Reproduced: `registry: other/registry.json` with two humans gives `independent` PASS. Pin the path like the PRD path. |
| BH-08 | medium | patch P3 | Reproduced: a `consumer-removal` record whose only input is `G-OQ8` passes, and a duplicate or absent READY passes. Require exactly one READY, and require non-READY inputs to cover every gate guarding that transition. |
| BH-09 | false / reject | — | One approver is enough: the PRD Assurance Control needs one time-separated owner attestation, or one non-author human for `independent`. Matching the declared `author` to commit identities needs the GitHub API, which the intent excludes (D1). |
| BH-10 | medium | patch P12 | Real-repository tests pin `attestations == []`, `seal is None` and achieved `none`. The first legitimate attestation would then fail the soon-required fixture job and force a test edit, which changes G-HIGH-RISK's subject. Keep the truthful-FAIL exit and structural invariants; drop the frozen row state. |
| BH-11 | low | patch P13 | `.github/dependabot.yml` bumps `github-actions` weekly, and the exact workflow match pins the action SHAs, so every bump PR fails the fixture job. Normalize pinned SHAs in the comparison. |
| BH-12 | low | patch P14 / defer D2 | The G-HIGH-RISK result cell still says the matrix and validator "are absent", and OR10/OR13 say "(backlog)". Refresh only those cells. The Implementation Notes wrongly say the cell is unchanged. OR28 and the `epics.md:397` 9.1-workflow wording predate this change (D2). |
| BH-13 | low | defer D1 | OR13's `high-risk-nfr-story-done` enforcement is transition work. The high-risk NFR set is inconsistent in the PRD (NFR7/12/16 at `:711` vs SM3 at `:546`). |
| BH-14 | false / note | — | `source_spec: none` and the missing `reason` follow the step-01 split template. Lifecycle: the sprint row stays `in-progress` after this spec because ACs 5, 7 and 8 are deferred. |
| BH-15 | low | patch P15 | `REQUIRED_LEVELS` is unused, and the report's closing line omits consumer-removal authority. |
| ECH-01 | low | patch P9 | Probe: a NUL byte in `subject_paths` or `registry` raises an uncaught `ValueError`: exit 1 with no result. Reject control characters in paths. |
| ECH-02 | low | patch P9 | Probe: deeply nested JSON raises `RecursionError`: exit 1 with no result. Map it to exit 2. |
| ECH-03 | medium | patch P2 | Same as BH-07. |
| ECH-04 | medium | patch P3 | Same root cause as BH-08 (empty `downstream` passes). |
| ECH-05 | medium | patch P3 | Same as BH-08. |
| ECH-06 | low | reject | A duplicated PRD gate row is unlikely, and detecting it needs a new code and branch. |
| ECH-07 | low | patch P10 | The separator regex rejects `:---`, causing a false FAIL. The real PRD uses `---`, but the fix is a one-line correction. |
| ECH-08 | low | patch P11 | Raw matrix strings (unknown gate ids, downstream record names, binding owners) reach stderr and the step-summary fence. Render them with `repr`. |
| ECH-09 | low | reject | A dirty-tree source SHA only arises locally, and every input carries its own SHA-256; CI checkouts are clean. |
| ECH-10 | false | — | `report()` reads the malformed record's `scope` and `result`, which are present, and uses `.get` for the rest; no other consumer exists. |
| ECH-11 | medium | patch P12 | Same as BH-10. |
| ECH-12 | medium | patch P16 | Confirmed against `HEAD`: the regenerated epic context dropped the 9.3–9.5 constraints (baseline reconciliation, clause primary slice, MVP totality, content-semantic guards, minting prerequisites). Restore them under the current policy. |
| ECH-13 | medium | reject (intent) | Same as BH-03. |
| ECH-14 | low | patch P9 | Same as ECH-01 and ECH-02. |
| ECH-15 | false | — | Only high-risk rows resolve roles, and every role they name exists. Standard rows and the `bmad:*` Test Architect hold no roles by rule. |
| VG-01 | medium | patch P6 | Pre-verified: removing `--ignored` leaves 126/126 green, and an ignored subject file bypasses the window. Add a fixture. |
| VG-02 | medium | patch P7 | Pre-verified: a committer-only window start leaves 126/126 green. Add an author-later-than-committer fixture. |
| VG-03 | medium | patch P8 | Pre-verified: removing either `holds()` check leaves 126/126 green, and a non-holder could produce `independent`. Add fixtures. |
| VG-04 | low | patch P5 | The hashed workflow is `text=auto` under a global CRLF EditorConfig, so local and CI subject digests can diverge. Add LF rules and cover them in the LF test. |

## Design Notes

**Achieved level.** It is `none` unless a row has both of the following:
- A seal record: workflow path, run id, 40-hex head SHA, 64-hex workflow SHA-256, and a `ci` identity.
- At least one attestation by a registry human who holds a role. It must be bound to the computed subject digest and created at least 24 h after the latest commit touching the subject paths. That commit time is the later of the author and committer dates from `git log -1`.

`independent` additionally needs at least two registry humans, plus an approver whose GitHub numeric id differs from the author's.

**Offline limits.** The offline validator checks only the shape of the seal record. Retrieving the run from the CI platform is the deferred transition work, so an offline result is never a seal.

**Subject digest.** SHA-256 of the sorted `<sha256>  <path>` lines for the subject paths.

**Ruleset step (owner go-ahead only).** GET `repos/Hexalith/Hexalith.EventStore/rulesets/14479516`. Append `{"context":"Phase 4 gate risk matrix fixtures","integration_id":15368}` to its `required_status_checks` rule, then PUT the full ruleset back.

## Verification

**Commands:**
- `python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_gate_risk_matrix.py'` -- expected: all pass.
- `python3 -B tools/validate-phase-4-gate-risk-matrix.py _bmad-output/implementation-artifacts/phase-4-gate-risk-matrix.json` -- expected: exit 1, a truthful FAIL naming each unachieved high-risk row.
- `actionlint .github/workflows/phase-4-gate-risk-matrix.yml` -- expected: no findings.
- `bash scripts/check-committed-files.sh` and `git diff --check` -- expected: pass.
- `git diff --exit-code HEAD -- .github/workflows/ci.yml docs/ci.md` -- expected: no changes.

**CI run (2026-11-15):** source `c5602a46da2c62665c8aea35e3f4400e16fd6df6` on `main`, [run 43736232943](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/43736232943).
- `Phase 4 gate risk matrix fixtures`: success (147 tests).
- `Phase 4 gate risk matrix live evaluation`: failure, the expected truthful FAIL. Artifact `phase-4-gate-risk-matrix-result-43736232943-1` records `result: FAIL`, exit 1, workflow SHA-256 `2df57bf30b651d75a5806cf0e2dda7c55066450973712583bc24a40013b6f6e3`, `seal: false` and authority `none`. The registry names 1 human (required `single-maintainer-attested`). All 12 high-risk rows fail, with only `BINDING_UNBOUND`, `SEAL_MISSING`, `ATTESTATION_MISSING` and `ACHIEVED_BELOW_REQUIRED`. The 5 standard rows and READY pass.
- Ruleset `14479516`: on the owner's go-ahead (2026-11-15), `Phase 4 gate risk matrix fixtures` (integration 15368) was added as the eighth required status check. A before/after comparison shows that addition is the only change; bypass actors and other rules are unchanged. `rules/branches/main` lists it.

### spec-9-2-guarded-transition-assurance-control.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-9-2-guarded-transition-assurance-control.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 9.2's completed matrix validator checks seal shape offline. It cannot authenticate CI results, attestations or predecessors; ACs 5, 7 and 8 remain deferred.

**Approach:** Implement six dedicated transition workflows and a shared consumer verifier. Separate candidate validation from consumption: the consumer retrieves a completed successful run from GitHub; a running job cannot seal itself.

**Owner decisions (2026-11-15, "apply recommended"):**

- Guard new story-completion claims against NFR1–4, 7, 10–12 and 14–17. Reconcile SM3/G-HIGH-RISK wording; preserve historical labels, but revalidate historical evidence when consumed by a new transition.
- Accept only owner-written GitHub issue/PR conversation comments containing approval JSON bound to role, transition, subject digest and required level. Fetch by comment ID; verify numeric identity, body digest and platform timestamps. Edited/deleted approvals fail. Generate copyable payloads; the owner posts them.
- Apply the 24-hour window from the authenticated latest subject-changing push to `main` throughout this control; preserve AD-26's exact ratification subject. Missing push history blocks verification.
- Deliver one shared verifier and six thin workflows, with a concrete integration test using the existing G-OQ8 validator. Leave Stories 3.19/3.20's absent lifecycle consumers blocked. Story 9.2 remains incomplete wherever actual consumers have not adopted mandatory verification.

## Boundaries & Constraints

**Always:** Bind repository, transition, exact head SHA, workflow bytes, request, matrix/registry, subjects and evidence. Authenticate Actions through platform run/check-suite metadata and humans through numeric registry identities. Compute required/achieved assurance and downstream minimum. Recheck approvals and predecessors during consumption. Missing prerequisites fail closed.

**Never:** Treat live results, uploaded local files or dispatcher identity as seals. Execute caller-provided shell commands. Restore deleted evidence machinery, mint approvals, evaluate G-RUNTIME-PARITY, grant actual release/deployment/removal authority, change GitHub settings, commit or push. Preserve `.github/workflows/ci.yml`, `docs/ci.md` and the completed offline control.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- |
| Valid fixture | Exact completed run, authenticated approval after 24 h, passing pinned predecessors | Assurance subcondition passes at computed level | Exit 0 |
| Forged/stale seal | Missing/failed/live/local run, wrong repository/transition/head/workflow/subject/evidence, unauthenticated CI | Reject the attempted transition | Exit 1, stable code |
| Approval | Nonhuman, alias/self-labelled independent, wrong role/level/digest, edited/deleted record, short window | Reject | Exit 1, stable code |
| Predecessor | Wrong validator identity or failing rerun | Void predecessor and reject consumption | Exit 1 |
| Unavailable | Unbound gate, missing business prerequisite, incomplete platform history, API failure | No permission | Exit 1 |
| Bad input | Malformed/unsafe request, path or archive | Reject without traceback or extraction escape | Exit 2 |

</frozen-after-approval>

## Code Map

- `tools/validate-phase-4-gate-risk-matrix.py`: reuse JSON/path helpers, digests, registry/roles and transition IDs. Its seal/attestation checks remain offline.
- `tools/tests/test_phase_4_gate_risk_matrix.py`: Git/CLI fixtures and independent assertions. `tools/tests/release_publication_fixture.py`: transport substitution. `tools/validate-oq8-governing-design.py`: concrete gate integration.
- `_bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md`: AD-11/12 define assurance/consumption; AD-26 defines push-time ratification.

## Tasks & Acceptance

**Execution:**

- [x] `tools/phase-4-transition.schema.json` — closed request/result contract: transition, head, subject/evidence bindings, required level, approval references and pinned predecessor identities. No committed live evidence records.
- [x] `tools/phase_4_transition.py` and `tools/validate-phase-4-transition.py` — stdlib `evaluate`/`consume` CLI; retrieve run/attempt, check suite, exact workflow blobs and bounded artifacts. Enforce approvals, timestamps and fixed transition prerequisites; missing adapters block. Rerun approved pinned predecessor code/inputs in scratch with fixed argv, bounded output/time and no inherited token. Emit bound JSON with 0/1/2 exits and copyable approval payloads.
- [x] `tools/tests/test_phase_4_transition.py` — real CLI, substituted HTTP transport, positive controls and observed negatives per rejection; all six transitions, pagination/errors, timestamps, existing OQ8 validator integration and blocked missing consumers.
- [x] `.github/workflows/phase-4-{high-risk-gate-pass,high-risk-nfr-story-done,readiness,release-available,production-promoted,consumer-removal}.yml` — six dedicated dispatch workflows; evaluate or consume one attempt, read permissions only, pinned actions, always upload diagnostics.
- [x] `.github/workflows/phase-4-transition-fixtures.yml` — fixtures on PR/main/dispatch; prepare its required-check name without settings mutation. `.gitattributes` and `.editorconfig` — preserve hashed workflow LF bytes.
- [x] `_bmad-output/planning-artifacts/{prd,epics}.md`, `_bmad-output/implementation-artifacts/{epic-9-context.md,sprint-status.yaml}` and this spec — reconcile decisions, adoption limits and verification; preserve blocked gates and completed work.

**Acceptance Criteria:**

- Given each guarded attempt, when consumption runs, then only an authenticated exact-input successful dedicated run can satisfy assurance, and missing business prerequisites still block the transition.
- Given any changed bound input, when consumption reruns, then the old result is rejected.
- Given a failed transition attempt, when its workflow finishes, then its failure affects that attempt and creates no new required failing check on `main`.
- Given the existing OQ8 validator, when the end-to-end fixture runs, then genuine validator success plus synthetic platform approval passes assurance, missing approval fails, and absent lifecycle consumers remain blocked.

## Implementation Notes

- `evaluate --request <json> --result <json>` emits candidate evidence only. `consume --request <same-json> --run-id <id> --attempt <attempt> --result <json>` retrieves the completed successful dedicated evaluation attempt. The six dispatch workflows enforce their own transition; only the separate fixture workflow runs on PR/main. No repository settings change is made. Prepared required-check name: `Phase 4 transition fixtures`.
- The closed contract accepts file digests, numeric comment references and fixed predecessor identities, never executable commands. Requests and diagnostics remain local or workflow artifacts. Every repository input and the verifier/schema/workflow bytes are checked against exact-head Git blobs. Current `main` must still name that exact head.
- Actions authentication checks repository/fork, dispatch event, main head, run/attempt, dedicated workflow identity, successful Actions app check suite and linked attempt job/check run. Artifact selection binds run/attempt, platform digest, expiry and head; bounded ZIP reads reject unsafe paths, links, duplicates, encryption and oversized contents without extraction.
- Human approvals are exact JSON issue/PR conversation comments. Numeric registry IDs and separate role comments govern; aliases and tool identities cannot satisfy independence. API creation/update timestamps and body digests detect edits; missing comments and history fail closed. Diagnostics provide copyable approval payloads; no comment is posted by this implementation.
- The 24-hour clock is the latest authenticated subject-changing push in the connected main activity history, including force pushes and merges. No commit timestamp substitutes for unavailable history. AD-26 uses its exact append-race-plus-section subject and separately verifies the whole-file digest at the approval's issuance head. Outside-subject edits preserve the ratification; current transition results still bind the complete current request and head.
- `oq8-governing-design-v1` is the sole approved fixed adapter. It retrieves code and complete inputs from the predecessor's bound commit, compares approved validator identity and current request inputs, then runs the genuine existing validator and its complete rejection suite with fixed argv in private scratch. Child environment excludes tokens and Python injection; output/time are bounded. The resulting assurance minimum cannot exceed authenticated approvals or fall below the roster requirement.
- Review hardening pins matrix row invariants and the OQ8 business declaration, reads local files within bounds, handles corrupt compressed artifacts, inspects push history incrementally and confirms newly introduced paths through authenticated commit trees. Success checks main again. Linux process groups and child-subreaper support terminate and reap predecessor descendants; predecessor execution fails closed on other platforms. Configuration inputs retain LF bytes and the result contract permits the full 207-input union.
- Stories 3.19/3.20 lifecycle consumers, mandatory story/readiness consumers and other business adapters remain absent and blocked. G-RUNTIME-PARITY is not evaluated. Story 9.2 stays in progress until actual consumers mandate verification. The OQ8 integration demonstrates only this assurance subcondition; no readiness, release, deployment or removal authority is granted.
- This scoped implementation spec is complete. The parent sprint story remains `in-progress` because mandatory adoption and business prerequisites remain incomplete; no commit or push is authorized by this spec.

## Spec Change Log

- 2026-11-15: Implemented approved guarded-transition control and reconciled active SM3/G-HIGH-RISK scope to NFR1–4, 7, 10–12 and 14–17. Historical completion labels remain unchanged; new consumption revalidates evidence.

## Review Triage Log

Review pass 1 (2026-11-15): all findings below reproduce in the implementation or identify a verified missing test. Each correction is internal, adds no public request/CLI surface, and covers the demonstrated state; route: patch. Shared roots BH-06/ECH-02 and BH-10/ECH-01 are fixed together.

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| BH-01 | medium | patch | `prepare` checks matrix shape/inventory but never calls row validation. Reclassified rows, unexpected keys and wrong assurance labels can pass; enforce pinned row invariants while permitting truthful unachieved rows. |
| BH-02 | medium | patch | The fixed OQ8 adapter ignores changed matrix command, trigger, evidence identity and pass condition. Pin its existing declared business bindings before accepting adapter success. |
| BH-03 | medium | patch | Corrupt DEFLATE content raises uncaught `zlib.error` from ZIP reads, bypassing controlled diagnostics. Catch decompression failure and observe exit 2 without a traceback. |
| BH-04 | medium | patch | `process.kill()` only kills the immediate predecessor. A spawned descendant survives limit failure and scratch deletion; terminate the execution group and wait for its work. |
| BH-05 | medium | patch | History eagerly exhausts 50 pages before inspecting the newest entry. A long valid history blocks even when the first entry establishes the change; inspect incrementally. |
| BH-06 | low | patch | Each request inventory permits 100 files, but result `binding.inputs` caps the combined inventory at 100. Accepted requests can emit invalid results; align the published result limit with the permitted union. |
| BH-07 | low | patch | `ad26_subject` validates LF endings outside the selected ratification lines. An unrelated CRLF line invalidates unchanged subject bytes, contrary to the exact subject rule; restrict that validation to selected lines. |
| BH-08 | low | patch | `local` checks size only after `read_local` reads the entire file. Bound the read itself while retaining the existing symlink/path safeguards. |
| BH-09 | medium | patch | New exact-byte OQ8 inputs `.editorconfig` and `.gitattributes` lack explicit LF checkout/editor rules. Windows/editor conversions can reject an unchanged checkout; protect both input files. |
| BH-10 | medium | patch | Main is checked only before approval reads and predecessor reruns. It can move before a successful consume returns; check it again at the success boundary. Actual consumers must also compare the bound head when applying their transition. |
| ECH-01 | medium | patch | A probe moved main during the last approval read and still obtained a seal for the previous head. Same root as BH-10. |
| ECH-02 | low | patch | A six-subject/91-evidence request returned PASS with 104 result inputs against a 100-item schema limit. Same root as BH-06. |
| ECH-03 | medium | patch | A file introduced by the authenticated latest push is absent at its before-commit. The verifier mistakes confirmed absence for unavailable history and cannot start its approval window; distinguish authenticated absence from API/history failure. |
| VG-01 | medium | patch | Verified test gap: transport fixtures return direct 200 binaries, replace the redirect handler and never observe headers. Add allowed/unsafe/subsequent redirect controls and credential isolation, including the real handler. |
| VG-02 | medium | patch | Verified test gap: the only process-limit fixture emits oversized output. A quiet hung predecessor has no timeout/reaping test; add one. |

All 15 findings are addressed by the 13 grouped corrections and regression tests. The implementation agent's 13 new controls passed in 126.194 s and six directly affected existing checks passed in 49.042 s. The orchestrator inspected the patched diff and ran the complete final suites below.

## Verification

- **Final post-review verification:** `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_transition.py' -v` — all 38 tests passed in 496.495 s, including every I/O-matrix scenario and the review regressions. No tests skipped.
- **Final existing controls:** `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_gate_risk_matrix.py'` — 147 passed in 15.750 s; `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_oq8_governing_design.py'` — 111 passed in 8.348 s.
- **Final repository checks:** all seven new workflows pass `run-with-temp actionlint`; `bash scripts/check-committed-files.sh` passes (10,555 tracked files); `git diff --check` passes. All 13 untracked files pass separate path, size and whitespace checks. `git diff --exit-code HEAD -- .github/workflows/ci.yml docs/ci.md tools/validate-phase-4-gate-risk-matrix.py` confirms these protected files are unchanged.
- Working-tree implementation is based on `2dcf708cbab0d4ad0cf72f947d0b0a1444e251a1`. No implementation commit or delivery CI link exists yet; no commit, push or settings mutation was performed.
- `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_transition.py'` — 24 tests passed in 327.927 s. Final AD-26 refinement: `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_transition.py' -k test_ad26` — all 3 passed in 40.626 s, including the added historical-issuance case (25 distinct transition tests covered across these runs).
- `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_gate_risk_matrix.py'` — all 147 existing controls passed in 14.327 s.
- `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_oq8_governing_design.py'` — all 111 existing OQ8 tests passed in 7.574 s; the complete suite also runs inside each successful transition predecessor check.
- `run-with-temp actionlint` on all seven new workflows, `bash scripts/check-committed-files.sh` (10,555 tracked files), and `git diff --check` — passed. New files also pass whitespace checks and stay below 1 MiB. Record future source SHA/CI link only after actual delivery.
- An exploratory adapter run exposed omitted scratch `.editorconfig`/`.gitattributes` dependencies; both are now pinned inputs and the corrected complete suite passes. No verification blocker remains locally. Live GitHub behavior is exercised through HTTP-substituted fixtures; actual delivery CI remains pending.

### spec-9-2-mandatory-oq8-gate-consumer.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-9-2-mandatory-oq8-gate-consumer.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 9.2 authenticates transition evidence, but no actual gate consumer requires that authentication. G-OQ8's existing workflow reports design availability directly; that diagnostic cannot establish an assured high-risk gate decision.

**Approach:** Require authenticated `consume` in a G-OQ8 gate-decision consumer, invoked from the OQ8 and dedicated gate-pass workflows. Preserve offline availability checks. The decision covers governing-design availability only; other consumers keep the parent story incomplete.

## Boundaries & Constraints

**Always:** Reuse the existing closed transition request, genuine OQ8 validator/rejection suite and GitHub authentication. Accept only G-OQ8 with transition `high-risk-gate-pass`. Before issuing PASS, retrieve the completed successful dedicated evaluation attempt and recheck current main, workflow/control bytes, subjects/evidence, approvals, required level and predecessors. Bind the consumer code and decision contract as control inputs. Report computed required/achieved/downstream-minimum assurance and seal coordinates. A saved decision is a report of one invocation; later consumption must verify again through the platform. Preserve owner-written comment approvals and the authenticated-main-push 24-hour window.

**Never:** Accept a local result file as authority, interpret raw availability PASS as assured gate PASS, invent approval or live evidence, or broaden the decision to runtime conformance or NFR closure. No automatic dispatch, comment posting, settings changes, commit or push. Preserve candidate publication, `.github/workflows/ci.yml`, `docs/ci.md` and the offline matrix control. Do not implement separately owned business adapters or G-RUNTIME-PARITY. No readiness, release, deployment, migration or removal permission follows.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- |
| Authenticated decision | Exact successful evaluation, genuine OQ8 success and valid approvals | Bound G-OQ8 availability PASS with computed assurance | Exit 0 |
| Availability alone | Ordinary push/PR or dispatch without a decision request | Existing availability diagnostic; no assured decision issued | Existing diagnostic status |
| Seal/approval failure | Missing, failed, wrong or stale run; changed input; edited/missing approval | No effective PASS; preserve named verification failure | Exit 1 |
| Wrong scope | Other gate, transition or missing business adapter | Reject, regardless of generic CI success | Exit 1 or malformed-input exit 2 |
| Bypass/reuse | Caller-supplied result or previously saved decision | Cannot substitute for authenticated consumption | Reject unsupported input |
| Invalid input | Malformed JSON, unsafe path, incomplete run coordinates | Structured failure, no successful decision left behind | Exit 2 |

</frozen-after-approval>

## Code Map

- `tools/phase_4_transition.py`: `Control.consume` authenticates the run/artifact, reruns evaluation and checks main again; `CONTROL_FILES` binds executable/schema identities. `prerequisites` supports only the fixed OQ8 adapter and deliberately refuses other lifecycle consumers.
- `.github/workflows/oq8-governing-design.yml`: separate availability fixtures/live jobs; add assured-decision consumption.
- `.github/workflows/phase-4-high-risk-gate-pass.yml`: preserve candidate evaluation; adopt the same consumer.
- `tools/tests/test_phase_4_transition.py`, `tools/tests/phase_4_transport_fixture.py`: real CLI and genuine OQ8 execution with only HTTP transport substituted. Reuse those fixtures rather than mock successful verification.
- PRD glossary, G-OQ8/G-HIGH-RISK, OR10/13 and Story 9.2: authority boundaries. Story 9.3 owns general tracker reconciliation; 3.19/3.20 own publication/removal consumers.

## Tasks & Acceptance

**Execution:**

- [x] `tools/phase_4_gate_decision.py`, `tools/validate-phase-4-gate-decision.py` — implement the G-OQ8 decision boundary around shared authenticated consumption; emit closed bound decision/diagnostics with controlled 0/1/2 exits.
- [x] `tools/phase-4-transition.schema.json`, `tools/phase_4_transition.py` — define the decision contract and bind new consumer identities; preserve all existing authentication and refusal behavior.
- [x] `.github/workflows/oq8-governing-design.yml` — add manual decision-request/run coordinates and a dedicated assured-decision job with read permissions and always-uploaded diagnostics; ordinary availability jobs retain their triggers and narrow meaning.
- [x] `.github/workflows/phase-4-high-risk-gate-pass.yml` — route consume mode through the actual gate consumer; keep evaluation artifacts compatible with existing authentication.
- [x] `tools/tests/test_phase_4_gate_decision.py`, `tools/tests/test_phase_4_transition.py` — exercise both real workflow entry paths, the I/O matrix, code/workflow drift and genuine OQ8 positive/negative controls. Prove raw diagnostic success cannot issue an assured decision.
- [x] `.github/workflows/phase-4-transition-fixtures.yml` — run new consumer fixtures as part of the existing fixture check; keep failed decision attempts separate from required main checks.
- [x] `_bmad-output/planning-artifacts/{prd,epics}.md`, `_bmad-output/implementation-artifacts/{epic-9-context.md,sprint-status.yaml}` and this spec — record bounded adoption, commands/results and outstanding consumers. Preserve the parent story's `in-progress` state.

**Acceptance Criteria:**

- Given either actual G-OQ8 decision entry point, when no authenticated consumption succeeds, then it cannot publish an effective gate PASS.
- Given ordinary availability CI, when it runs, then it needs no approval and produces no assured gate claim or new blocking live check.
- Given other transitions, when this slice completes, then their existing fail-closed behavior remains, and no broader Story 9.2 completion is claimed.

## Implementation Notes

- Implemented the narrow `tools/validate-phase-4-gate-decision.py` boundary over shared `Control.consume`. Only G-OQ8, `high-risk-gate-pass`, file subjects and no NFR-completion claim are accepted. It requires positive evaluation run/attempt coordinates and accepts the existing closed transition request through `--request` or `PHASE4_REQUEST_JSON` with `--request-env`.
- `hexalith.eventstore.phase-4-gate-decision.v1` is a closed availability-only report retaining exact input/request/subject/workflow bindings, computed required/achieved/downstream-minimum assurance, authenticated approval/predecessor facts and platform seal coordinates. Failure clears achieved assurance and seal; malformed and unsupported invocations emit structured exit-2 diagnostics and replace prior reports atomically. Saved decisions/candidates and local seal arguments are unsupported authority inputs.
- Added both consumer files to `CONTROL_FILES`; the existing schema is already bound. The maximum combined binding inventory is now 209. OQ8 workflow bytes remain bound by its existing subject/predecessor inventory; the dedicated evaluation workflow remains the only accepted seal source.
- Ordinary OQ8 fixture/live availability jobs retain their triggers and diagnostic behavior. Only manual dispatch with any decision input activates `assured-decision`, using read permissions and always-uploaded diagnostics. Dedicated gate-pass evaluation still publishes compatible candidate artifacts; consume mode now issues the same actual gate decision. The existing fixture job timeout is 15 minutes to accommodate the additional genuine consumer suite.
- The genuine OQ8 rejection suite previously required exactly two workflow jobs and no manual inputs. Its exact contract now includes the optional dispatch inputs and manual-only job while retaining exact assertions for both existing availability jobs. Consumer tests execute the actual shell steps from both workflows, substituting only HTTP transport; they also prove genuine validator and fixture failures cannot PASS.
- PRD, epics, Epic 9 context and tracker record this bounded adoption. Parent Story 9.2 stays `in-progress`: other mandatory consumers, missing business adapters, Stories 3.19/3.20 and G-RUNTIME-PARITY remain outstanding. No live assurance, NFR closure, readiness, release, deployment, migration or removal authority is claimed.
- Review fixes disable CLI abbreviations, verify the actual workflow environment mappings, cover file/environment size boundaries and document the complete operator path in `docs/architecture/oq8/README.md`. The README request example executes locally without approvals or platform mutations.
- The orchestrator read the full implementation diff and the complete review-fix delta. Every frozen I/O scenario is exercised by the final consumer suite: authenticated decisions and independent labels; diagnostic-only availability/manual guards; seal/approval/input failures; wrong scope; saved-result rejection; malformed, oversized and symbolic inputs. All 16 covering tests ran and passed without skips. Existing other-transition refusal is covered by the 38-test transition suite.
- This scoped spec is complete. The approved requirement to keep parent Story 9.2 `in-progress` and prohibit commits/pushes takes precedence over the workflow's generic final tracker/commit instructions; no parent lifecycle advancement or Git mutation is performed.

## Spec Change Log

- 2026-11-15: Implemented the approved G-OQ8 consumer slice. Frozen intent and scope are unchanged. No dispatch, approval posting, settings mutation, commit or push was performed.

## Review Triage Log

Review pass 1 (2026-11-15): Edge Case Hunter returned no findings; Verification Gap Reviewer found no verification gaps. Blind Hunter findings are individually triaged below. Patch entries are internal corrections with no new public surface.

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| BH-01 | low | patch | Argparse accepts abbreviated options while error-path destination recovery recognizes only `--result`. `--res existing.json --unknown` therefore cannot replace the earlier report. Disable abbreviations and test the exact supported argument contract. |
| BH-02 | low | reject | An independent JSON Schema probe confirms that unequal assurance labels validate structurally. Every actual consumer instead calls `Control.consume`, which recomputes registry approval and downstream minimum and cannot emit those labels; saved reports are explicitly never authority. Additional semantic schema guards for deliberately altered, unusable reports add complexity without protecting an everyday consumer path. |
| BH-03 | low | reject | The same probe confirms empty approval/predecessor arrays validate structurally. `check_approvals` requires all evaluator roles and `prerequisites` requires the genuine OQ8 predecessor before either entry point can PASS. Extra schema branches for hand-written reports do not authenticate them; later consumption always rechecks platform facts. |
| BH-04 | low | reject | The probe confirms a fabricated `foo`-only inventory validates structurally. `Control.prepare` binds all control/workflow inputs and the fixed OQ8 adapter checks its complete input inventory. No issued decision can omit them, and a saved decision is rejected as an input. Duplicating the complete runtime inventory in structural schema guards is disproportionate for this unreachable output. |
| BH-05 | low | reject | The tests check the emitted contract and independent control inventory rather than run a general JSON Schema engine. The orchestrator validated a genuine positive against the published schema successfully. Adding a new CI validator dependency solely to reject unauthenticated hand-written reports is disproportionate; their platform rejection is already exercised. |
| BH-06 | low | reject | A local caller would need a concurrent actor replacing its request path after the regular-file check. Actual workflow callers use environment requests; changed parsed requests still need matching authenticated approvals and sealed evaluation. Descriptor-relative traversal/nonblocking-open machinery for this exceptional local race is disproportionate. |
| BH-07 | low | reject | A concurrent actor could replace an output ancestor after its symlink check. Output directories are caller-selected reports, never trusted input or authority; workflow scratch is private to the attempt. Descriptor-relative output traversal adds complexity for an exceptional local race without changing the authentication boundary. |
| BH-08 | low | patch | Both shell routes are executed, but the dedicated gate-pass input-to-environment mappings lack exact assertions. Add mapping checks for both routes and retain the existing no-decision dispatch guard assertions. |
| BH-09 | low | patch | File and environment size guards exist, but their boundaries are not exercised by the new wrapper suite. Add oversized-input refusals with structured diagnostics, replacement of a previous report and zero platform requests. |
| BH-10 | low | patch | The OQ8 README documents only diagnostic availability. Add a complete operator example for the new manual decision path, including request preparation, owner approval payloads, evaluation coordinates and both consumer invocations. No live action is performed. |

All four patch entries are resolved. Six focused review-fix tests passed before the orchestrator's complete final run. No findings were deferred; the other consumers already excluded from this slice remain outstanding in the parent story.

## Verification

- Final post-review orchestrator verification: **312 tests passed, zero skipped**. Each command below ran on the final implementation with verbose method-level output retained.
- `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_gate_decision.py' -v` — 16/16 pass (126.340 s), including both workflow shell entry points, independent-roster propagation, exact CLI options, size boundaries, environment mappings and symbolic path refusals.
- `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_transition.py' -v` — 38/38 pass (464.826 s), preserving existing authentication, AD-26, token isolation and other-transition refusal behavior.
- `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_gate_risk_matrix.py' -v` — 147/147 pass (13.338 s).
- `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_oq8_governing_design.py' -v` — 111/111 pass (7.310 s).
- `run-with-temp actionlint .github/workflows/oq8-governing-design.yml .github/workflows/phase-4-high-risk-gate-pass.yml .github/workflows/phase-4-transition-fixtures.yml` — exit 0.
- `bash scripts/check-committed-files.sh` — exit 0 (10,568 tracked files); the staged-file mode against a private temporary index also passes (15 checked), with the real index unchanged. Final new-file size/whitespace checks and `git diff --check` pass.
- Protected `.github/workflows/ci.yml`, `docs/ci.md`, offline matrix validator, matrix and registry are unchanged from the baseline. The real staging area remains unchanged.
- Source baseline: `97da3e472a31a2106949e37ed196fbb6d543844b` plus this uncommitted implementation. Delivery source SHA/CI link are not available; no commit, push or dispatch is authorized. Synthetic approvals prove test behavior only.
- Local verification logs are retained outside disposable job workspaces under ignored `_bmad-output/implementation-artifacts/evidence/9-2-mandatory-oq8-gate-consumer/`; these are scratch logs, never a seal or committed evidence packet.

### spec-9-2-mandatory-high-risk-nfr-completion-guard.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-9-2-mandatory-high-risk-nfr-completion-guard.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 9.2 authenticates G-OQ8 availability decisions, but has no mandatory consumer for new high-risk NFR story-completion claims. The shared verifier refuses this transition while completion paths can still write lifecycle labels directly.

**Approach:** Require verification at the completion boundary, deriving story/NFR coverage independently of caller assertions. Guard both spec-frontmatter and tracker completion; refuse governed completion until genuine story-owned NFR evidence adapters exist.

**Owner decisions (2026-11-15, "apply recommended"):** Guard both newly written spec-frontmatter `done` and tracker `done`, deriving primary/supporting NFR coverage from bound PRD/epics. Deliver the mandatory refusal boundary now; separately owned genuine NFR adapters remain future work. This slice prevents bypass but cannot issue a live positive governed completion. A slice label never establishes parent-story or whole-NFR closure.

## Boundaries & Constraints

**Always:** Reuse registry-computed assurance, completed-run authentication, owner-written approvals, 24-hour main-push separation and pinned predecessor reruns. Cover NFR1–NFR4, NFR7, NFR10–NFR12 and NFR14–NFR17. Omitted `nfr_ids` cannot bypass derived coverage. Distinguish slice completion from parent/NFR closure. Preserve historical labels; revalidate newly consumed historical evidence. Bind consumer/control identities. Missing mapping, adapter, approval or seal refuses effective completion. Keep parent 9.2 `in-progress`.

**Never:** Substitute OQ8 availability, saved reports or synthetic evidence for NFR proof. No caller commands, deleted evidence machinery, dependency/submodule changes, approvals, dispatch, settings changes, commits or pushes. Preserve `.github/workflows/ci.yml` and `docs/ci.md`. Runtime parity, readiness and 3.19/3.20 remain separately owned. Live transition failure never blocks main.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- |
| Governed completion | Canonical high-risk claim; genuine NFR adapter is not yet delivered | Refuse completion and identify the unavailable adapter | Exit 1, even with valid assurance evidence |
| Missing prerequisite | Governed claim without an adapter, approval or seal | No effective completion; explain missing prerequisite | Exit 1 |
| Coverage bypass | Missing story identity, omitted NFR or conflicting mapping | Reject rather than downgrade the claim | Structured refusal |
| Drift or reuse | Changed claim, source, coverage, workflow, evidence or saved decision | Require fresh authenticated consumption | Exit 1 |
| Historical or ordinary lifecycle | Unchanged historical label or proven unguarded claim | Preserve applicable ordinary lifecycle behavior | Ambiguous coverage refuses |

</frozen-after-approval>

## Code Map

- `tools/phase_4_transition.py`: reuse `Control.consume`, approval authentication and isolated `rerun`; requests lack canonical story identity and `prerequisites` refuses completion.
- `tools/phase_4_gate_decision.py`: fresh-consumption/atomic-report patterns; preserve availability-only scope.
- `.agents/skills/bmad-build/{step-05-present.md,step-oneshot.md,sync-sprint-status.md}`: completion writers; tracker synchronization targets `review`, not `done`.
- `_bmad/custom/bmad-build.toml`: supported overrides. Defaults are overwritten on update; `on_complete` runs too late. Use persistent instructions for a pre-completion guard, never rendered snapshots.
- `_bmad-output/planning-artifacts/{prd,epics}.md`: coverage authority; ambiguity must refuse.

## Tasks & Acceptance

**Execution:**

- [x] `tools/phase_4_story_completion.py`, `tools/validate-phase-4-story-completion.py` — derive canonical claims; enforce the approved boundary with structured diagnostics.
- [x] `tools/{phase_4_transition.py,phase-4-transition.schema.json}` — bind canonical claim/coverage and retain missing-adapter refusal; preserve existing contracts.
- [x] `_bmad/custom/bmad-build.toml` — require the guard before approved completion writes; preserve review synchronization.
- [x] `.github/workflows/{phase-4-high-risk-nfr-story-done.yml,phase-4-transition-fixtures.yml}` — adopt the consumer and fixtures.
- [x] `tools/tests/test_phase_4_story_completion.py` — cover the matrix and actual completion paths, including omitted coverage and missing adapters; reuse `phase_4_transport_fixture.py`.
- [x] This spec, `epic-9-context.md`, `sprint-status.yaml` — record bounded delivery without parent closure.

**Acceptance Criteria:**

- Given a governed claim, when an approved completion path runs, then effective `done` requires fresh authenticated verification.
- Given no genuine adapter, when completion is attempted, then it refuses with the blocker identified.
- Given existing OQ8 behavior, when this slice ships, then its scope and other transition refusals remain accurate.

## Implementation Notes

- The completion CLI is the atomic writer for both spec-frontmatter and tracker `done`; persistent customization applies before step-05-present and step-oneshot writes. Installed skill defaults and rendered snapshots are untouched, and normal tracker synchronization still targets `review`.
- Canonical claims bind spec path, persisted/filename/tracker story identity, target, slice scope and the content-derived coverage digest. Coverage reconciles PRD §11.2 primary/supporting declarations, range-only interiors and supplemental supporting tables with the epics story declaration. Missing or conflicting mappings refuse. Committed planning authority is required for ordinary local completion; coverage edits cannot silently remove a guard.
- Story transition requests require a canonical `story` claim; `nfr_ids` may be omitted there, but a supplied inventory must equal independently derived coverage. Other transitions retain their existing inventory contract. Story bindings include the consumer module/CLI and persistent customization, with a 212-input maximum; other transitions retain 209.
- Dedicated consume mode uses fresh shared `Control.consume`; completed-run authentication, numeric owner identities, unedited approvals, registry-computed assurance, authenticated 24-hour main-push separation and pinned predecessor reruns remain shared. Missing story-owned NFR adapters still refuse after valid assurance, including when the genuine OQ8 predecessor passes. Failed invocations issue structured diagnostics and never write a completion label; saved reports are not input authority.
- Exact historical labels are preserved without new authority, including old specs without a story key. A new consumption cannot use that historical no-op path. New ordinary slice completion cannot close parent Story 9.2; its tracker remains `in-progress`. Genuine NFR adapters, other consumers, runtime parity, readiness and Stories 3.19/3.20 remain separately owned.
- `.github/workflows/ci.yml`, `docs/ci.md`, dependencies, submodules and repository settings are unchanged. No approvals, dispatches, commits or pushes were performed.

## Spec Change Log

- 2026-11-16: Implemented the owner-approved mandatory refusal boundary and local fixture coverage without changing frozen intent or claiming parent/NFR closure.
- 2026-11-16: Applied review corrections to canonical identity/scalar parsing, existing coverage formats, CRLF preservation, final input checks and diagnostic preparation. Added regressions for every reported path, including validation without writing and historical tracker no-ops. Preserved shared authentication, genuine predecessor execution, unavailable-adapter refusal and ordinary slice scope.

## Review Triage Log

- Medium, patched: parent audit found the completion definition missing from the root schema union. Added the completion variant and title; retained fixtures now select every emitted ordinary/refused report through the root union and enforce its closed fields.

Review pass 1 (2026-11-16): all three layers completed. Each finding was checked against its caller and implementation; verification-gap findings also include isolated mutation evidence. Every surviving entry is a direct correction to an existing input, parser or write path, with no new public surface. Duplicate findings remain individually recorded below and share one implementation fix.

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| BH1 | high | patch | An uncommitted generic filename has no independent numeric identity; copying a governed spec and changing its key to 9.2 can reach ordinary completion. Require a matching numeric filename for a new spec; preserve established committed generic identities. |
| BH2 | high | patch | `frontmatter` only counts plain keys, so an additional quoted `story_key` is ignored and contradictory YAML identity reaches ordinary completion. Reject alternate-key duplicates and unsupported identity structures. |
| BH3 | medium | patch | Actual Story 2.8 derives extra NFR5 because the supplemental row names Story 2.13 as owner and mentions preserving Story 2.8. Parse the owning follow-up separately from contextual references. |
| BH4 | medium | patch | Canonical Story 3.16 has an unbolded `Requirements coverage:` declaration; the current bold-only parser rejects it. Accept both existing formats. |
| BH5 | medium | patch | Inline comments on scalar status or story key, including installed template syntax, are treated as value bytes and rejected. Support the existing scalar/comment form without accepting aliases or conflicting identities. |
| BH6 | low | patch | A CRLF spec with status as the last frontmatter field receives an extra carriage return from replacement plus the retained delimiter. Preserve its original line terminator. |
| BH7 | medium | patch | An edit injected during temporary-file creation occurs after snapshot validation and is overwritten. Recheck destination and bound inputs after preparation, immediately before replacement. Same root cause as EC2. |
| BH8 | medium | patch | A directory or symlink diagnostic destination fails only after an ordinary label write. Prepare and validate output before lifecycle mutation. Same root cause as EC1. |
| BH9 | high | patch | An external `--result` equal to `--request` is permitted; refusal diagnostics replace the canonical input. Reject input/output collisions, including parser-error reporting. |
| EC1 | medium | patch | Independently reproduced directory/symlink output refusal after the spec changed to done. Fix with BH8. |
| EC2 | medium | patch | Independently reproduced an edit during temporary-file creation being overwritten with PASS. Fix with BH7. |
| VG1 | medium | patch | Making `if write:` unconditional leaves all 21 tests green. Add actual CLI dry-run success for both targets and assert unchanged spec/tracker bytes. |
| VG2 | medium | patch | Removing the historical tracker return leaves all 21 tests green. Add committed unchanged tracker/spec snapshots and assert historical-only output and unchanged bytes. |

All 13 findings are resolved; none are deferred. The parent read the full implementation and complete review-fix delta. The final 32-test completion suite covers every frozen I/O row, both completion targets and the reported regressions, with no skipped tests. The approved frozen intent is unchanged. This bounded spec can finish; the parent tracker stays `in-progress`, and the approved prohibition on commits/pushes overrides generic workflow finalization instructions.

## Verification

- Source SHA at implementation start: `5454625052fbbb358923210f83e16d1e8c73925c`. The shared main advanced externally during verification to observed HEAD `eecc0e4da70a0d64aaeff4fb75cdc06f94eb7563`; the slice edits remain uncommitted. The original approved `baseline_commit` and `planning_baseline` are preserved. No Git mutation was performed by this implementation.
- `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_story_completion.py' -v` — 21 passed, 0 failed. Exercises actual CLI writes and both dedicated workflow modes through HTTP-only fixtures, omitted coverage, missing adapters/approvals/seals, identity relabelling, source/control/workflow drift, saved-result refusal, historical labels, ordinary slices and the 212-input boundary. Customization resolution is exercised through the installed resolver.
- `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_oq8_governing_design.py' -v` — 111 passed, 0 failed.
- `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_gate_decision.py' -v` — 16 passed, 0 failed; G-OQ8 availability-only consumers and fresh platform verification retain their existing meaning.
- `run-with-temp actionlint .github/workflows/phase-4-high-risk-nfr-story-done.yml .github/workflows/phase-4-transition-fixtures.yml` — passed.
- `run-with-temp python3 -B _bmad/scripts/resolve_customization.py --project-root /home/administrator/projects/hexalith/eventstore --skill /home/administrator/projects/hexalith/eventstore/.agents/skills/bmad-build --key workflow.persistent_facts` — passed; persistent pre-completion instructions resolve through the supported customization layer.
- `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_transition.py' -v` — 38 passed, 0 failed, including all six transition refusals, authenticated approval/run controls and isolated predecessor/process cleanup regressions.
- Additional local `jsonschema.Draft202012Validator` check under `run-with-temp` — root schema is valid; actual CLI ordinary and refused completion reports both validate against the root contract (2/2). Uses the already-installed local package only; runtime and retained CI fixtures remain stdlib-only.
- `git diff --check` — passed.
- CI link: none for this uncommitted slice. Fixtures use synthetic platform approvals; no live approval or CI delivery is claimed.

### Final orchestrator verification after review fixes (2026-11-16)

All **344 targeted tests passed, zero skipped**, plus the same **32 completion tests under optimized Python**. These final runs supersede the initial 21-test completion evidence above:

- `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_story_completion.py' -v` — 32/32, 31.151 s.
- `run-with-temp python3 -O -B -m unittest discover -s tools/tests -p 'test_phase_4_story_completion.py' -v` — 32/32, 31.667 s.
- `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_transition.py' -v` — 38/38, 465.803 s.
- `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_gate_decision.py' -v` — 16/16, 126.334 s.
- `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_gate_risk_matrix.py' -v` — 147/147, 18.905 s.
- `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_oq8_governing_design.py' -v` — 111/111, 9.069 s.
- Workflow `actionlint`, supported customization resolution, root Draft202012 schema validation of actual ordinary/refused reports, and `git diff --check` passed. `bash scripts/check-committed-files.sh` passed for 10,575 tracked files; new files also pass size and whitespace checks. Protected files and the real staging area are unchanged.
- A real-checkout dry run reports ordinary slice PASS for this spec and refuses parent tracker completion with `BUSINESS_PREREQUISITE_MISSING`; neither report grants NFR or parent closure. Finalization uses the actual guarded writer for the spec label.
- Review and verification retain original baseline `5454625052fbbb358923210f83e16d1e8c73925c`; externally advanced HEAD `eecc0e4da70a0d64aaeff4fb75cdc06f94eb7563` has identical committed bytes for every tracked path this slice changes. Unrelated committed work was preserved and excluded from the scoped review diff. No Git mutation was performed.
- Useful local logs and review diffs remain ignored scratch under `evidence/9-2-completion-guard-orchestrator/`; no committed evidence packet or live seal is created. Delivery CI link remains unavailable because this work is uncommitted and no dispatch is authorized.

### spec-9-2-story-5-3-nfr-completion-adapter.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-9-2-story-5-3-nfr-completion-adapter.md

<frozen-after-approval reason="owner explicitly requested implementation and local verification of this bounded slice">

## Intent

**Problem:** The mandatory completion boundary has no genuine story-owned NFR adapter. Historical Story 5.3 completion does not prove its declared NFR3/NFR4 scope.

**Approach:** Add the fixed `story-5-3-auth-secrets-v1` adapter and explicit validator. Execute current authentication and repository secret evidence, bind every input and inventory membership, and enable shared evaluation/consumption and both completion targets only when the complete declared coverage is supported. Evidence gaps remain truthful failures.

## Boundaries & Constraints

**Always:** Independently derive NFR3/NFR4 from PRD §11.2 and Story 5.3. Bind only canonical Story 5.3 identity and its gateway, Admin host and sample hosts, never all hosts. Require the explicit validator, fixed commands, positive discovery counts, zero failed/skipped evidence, bounded execution/output, process-tree cleanup and token-free scratch. Bind adapter/test/build code, every root tracked file consumed by the repository scan, inventory membership and build inputs. Preserve authenticated completed-run consumption, registry-computed assurance, 24-hour separation, exact approvals and pinned predecessor reruns. Every completion reruns genuine evidence; saved PASS reports never qualify. Unsupported stories or incomplete coverage refuse.

**Never:** Narrow the denominator to existing green tests; caller commands; treat fixtures as live authority; change historical labels; close parent 9.2 or whole NFRs; change dependencies/submodules, protected CI/docs, settings, approvals or workflows remotely; stage/commit/push. Preserve all initial uncommitted work. Use run-with-temp for disposable verification workspaces. User's instruction to finish authorized implementation supersedes workflow planning confirmation and dirty-tree checkpoints.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- |
| Full genuine evidence | Exact supported claim, complete inputs, passing fixed validator, valid approval and completed run | Fresh shared consumption may complete either spec or tracker, slice scope only | Closed content-bound report |
| Historical evidence gaps | Missing scanner capability, missing test lane, failing/skipped/empty evidence | Refuse complete NFR3/NFR4 claim, identify precise gap | Stable diagnostic; no lifecycle write |
| Unsupported claim | Another story, extra/omitted coverage, or unbound spec identity | Refuse | Existing coverage/adapter diagnostic |
| Drift/reuse | Edited/new/deleted input, changed validator/build config, saved report or candidate reuse | Rerun and refuse stale authority | No lifecycle write |
| Assurance failure | Missing/invalid approval, early attestation, wrong/unfinished seal | Refuse before completion | Shared assurance diagnostic |

</frozen-after-approval>

## Evidence inspected before freeze

Story 5.3 review pass 8 explicitly deferred YAML credential sequences, qualified NetworkCredential/ClientSecretCredential constructors, XML CDATA, space-separated CLI secret flags and private octet JWKs. Current SecretsProtectionTests still skips sequence values and lacks the other recognizers. These are mandatory NFR4 gaps, with no waiver. Re-running the existing green tests alone is insufficient. The adapter must expose these gaps through executable capability probes and retain refusal until they are corrected; this slice need not repair the business scanner. Epics permits an explicit symmetric override outside Development while current implementation/spec prohibits Production use; report this discrepancy without weakening the stronger current posture or silently redefining coverage.

## Code Map

- `tools/phase_4_transition.py`: Control.prepare, prerequisites, bounded_process, evaluate/consume; extend fixed adapter routing, preserve OQ8 semantics.
- `tools/phase_4_story_completion.py`: derive/bind and complete; replace unconditional governed refusal only for positively verified complete adapter coverage; recheck all inputs before atomic writes.
- `tools/phase-4-transition.schema.json`: closed binding/result/completion variants.
- `tools/tests/test_phase_4_story_completion.py`, `test_phase_4_transition.py`, `phase_4_transport_fixture.py`: real CLI with synthetic HTTP platform facts, never stub business success as genuine evidence.
- `tests/Hexalith.EventStore.Server.Tests/{Authentication,HealthChecks,Security}`: real gateway/shared JWT and probe tests, all SecretsProtectionTests partials and whole root tracked scan.
- `tests/Hexalith.EventStore.Admin.Server.Host.Tests`: full real host regression lane; Production probes/protected route and token-validation matrix.
- `tests/Hexalith.EventStore.Sample.Tests`, `Hexalith.EventStore.AppHost.Tests`, `Hexalith.EventStore.Admin.UI.Tests`: bound sample API/UI, ephemeral credentials/model and Admin UI token channels.
- `Directory.Build.{props,targets}`, `Directory.Packages.props`, `global.json`, project files, root-declared Builds configuration: build authority; no dependency changes.

## Tasks & Acceptance

- [x] `tools/phase_4_story_5_3.py`, `tools/validate-story-5-3-nfr.py`: fixed adapter/explicit validator with complete source inventory and genuine bounded evidence, including executable capability probes for historical gaps.
- [x] Shared transition, completion writer and schema: route the exact supported coverage through fresh evidence and assurance; keep unsupported/incomplete claims refused.
- [x] `tools/tests/`: exercise both targets, genuine business execution positive controls, missing/failing evidence, membership/source drift, approvals/seals, saved-report reuse and schema. Distinguish genuine business controls from synthetic platform fixtures; record any unavailable full positive evidence honestly.
- [x] This spec and `epic-9-context.md`: exact verification/source identity, limitations and next slice; retain 9.2 in-progress and historical labels.

**Acceptance Criteria:**

- Given complete supported evidence, when evaluate and consume run, then the same fixed validator reruns and its content-bound evidence appears in the closed result contract.
- Given the current scanner gaps, when new completion is attempted, then the complete claim refuses with precise executable gap evidence rather than narrowing coverage.
- Given existing assurance and predecessor tests, when this slice is verified, then their behavior remains intact.

## Implementation Notes

- Exact `story-5-3-auth-secrets-v1` routing binds canonical Story 5.3 slice identity and independently derived NFR3/NFR4. Both targets use fresh shared completed-run consumption; unsupported stories, incomplete inputs/coverage, approvals or seals refuse.
- Complete root membership, content, selected root submodules, pinned Git objects/history, bound text attributes, SDK/Dapr inputs and verified fresh private NuGet archive/extracted bytes are content-bound. Normal checkout EOL conversion is authenticated separately from actual execution bytes; Git replacements and arbitrary filters cannot change inputs. No caller executable/command or saved PASS is accepted.
- Fixed 21-lane plan runs all named evidence with positive XML discovery and zero tolerated failures/skips/not-run; execution is Linux-bound, token-free and limited by fixed time/output budgets. Detached process cleanup remains bounded. Support-safe diagnostics retain method IDs, bound source locations, compiler codes and hashes.
- Every genuine business rerun remains FAIL for known scanner defects, three original fixture findings, and an incomplete integration lane. Successful host/build/package/provider/script lanes do not manufacture complete coverage. The full output and input identities are recorded in the [handoff](../../../../implementation-artifacts/story-9-2-story-5-3-nfr-adapter-handoff.md).
- Owner work advanced HEAD externally to `97c02f7bf99a694528a2b15f0b3b0a6e5fb10e9d`; original baseline is preserved. Initial uncommitted guard, historical labels, parent status, protected CI/docs, customization and external work were preserved. No staging, commits, pushes, local dependency/submodule updates, approvals, workflow dispatch or settings changes were performed.


## Spec Change Log

- 2026-11-16: Review identified execution-input and scratch-environment defects. Correct normalization, pinned Git provenance, runtime/tool paths, dependency content binding, diagnostics and schema completeness without changing coverage, accepting caller commands, or weakening failures. KEEP: genuine source-linked probes, complete fixed lanes, whole-tree approval subject, independent coverage, authenticated run consumption, registry levels, predecessor reruns and both atomic completion targets.


## Review Triage Log

All patch entries below are resolved in the final source and focused verification. VG2 remains explicitly deferred, without a successful governed write claim. The parent read the full task-owned delta and review corrections. Additional executable corrections: EC2 installed SDK symlink aliases bind/recheck target bytes; EC3 bounded Git packs use explicit per-object verification instead of demanding unrelated history connectivity; EC4 published NuGet redundant separators normalize safely while canonical collisions/traversal refuse; EC5 the identity constant is named unambiguously so this slice adds no scanner finding. Their regression checks ran and passed, with the final genuine full diagnostic confirming the corrected pipeline.

Review pass 1: all three layers completed against the task-owned delta, preserving the initial uncommitted guard. Every finding is recorded before deduplication. No tool review is human approval. Direct corrections below retain the frozen intent and complete denominator.

| ID | Verdict | Route | Evidence / required correction |
| --- | --- | --- | --- |
| BH1 | high | patch | Private Git index has unborn HEAD, no origins or historical objects; real packaging/integration lanes need authenticated Git provenance. Preserve exact metadata needed by fixed checks in scratch, with no shared Git mutation. |
| BH2 | high | patch | Submodule ls-tree honors local replacement objects, allowing content to diverge from the authenticated gitlink. Disable replacement objects for all evidence Git reads. |
| BH3 | medium | patch | Fixed integration lanes need Dapr runtime/CLI and source-host prerequisites absent from the private environment/workflow. Bind/expose existing required runtime inputs or report exact prerequisites; do not install or update dependencies locally. |
| BH4 | medium | patch | Inner execution loses the selected dotnet PATH; host tools installed outside /usr/bin become unavailable. Preserve a controlled SDK/tool PATH in every child. |
| BH5 | high | patch | Mutable NuGet fallback content is outside the content-bound evidence. Execute from verified private package content and bind consumed dependency bytes, without changing pinned versions. |
| BH6 | medium | patch | Shared evaluation retains coarse lane codes but deletes useful build/test failure evidence. Preserve bounded support-safe diagnostics through the existing result/artifact channel. |
| BH7 | medium | patch | Scanner-capabilities lane says PASS although six mandatory capabilities fail. Retain all probe results and make the lane FAIL whenever a required capability misses. |
| BH8 | medium | patch | Root schema accepts duplicate/invented fixed lane/capability inventories that runtime rejects. Align closed schema with the fixed runtime contract and retain negative schema tests. |
| BH9 | medium | patch | Root schema accepts governed PASS without passing evidence/adapter binding. Require complete business evidence for a governed PASS. |
| BH10 | medium | patch | Retained tests stop before bound-validator/report forwarding. Add genuine bound-validator failure integration; saved synthetic success is forbidden. |
| BH11 | medium | patch | Final verification/source identities were not yet written during the in-progress review snapshot. Complete docs after final verification; preserve the historical partial results separately. |
| EC1 | high | patch | global.json is intentionally checked out CRLF while Git stores LF; raw blob comparison refuses every normal supported checkout. Authenticate Git-normalized content and separately bind actual execution bytes, using bound text attributes and no arbitrary filters. |
| VG1 | medium | patch | Independently confirms BH10: a wrong isolated-validator executable leaves existing fixtures green. Retain a genuine bound failure-path test and exact diagnostic forwarding. |
| VG2 | medium | defer | Final guarded business-source write recheck has no reachable genuine success fixture while real NFR evidence fails. Add this regression before any full governed success is claimed; do not fabricate business PASS. Current writes remain unreachable on genuine incomplete evidence. |


## Verification

The [handoff](../../../../implementation-artifacts/story-9-2-story-5-3-nfr-adapter-handoff.md) records every exact command, result, source identity, fixed-lane outcome and remaining blocker. Final targeted suites pass **367/367**, zero skipped, plus **18/18** Draft 2020-12 contract fixtures. Workflow actionlint and `git diff --check` pass. The full frozen-source diagnostic exits **1**, preserving all six missed scanner probes, the three original scan findings and the integration output-limit refusal. All project builds and full Release solution build pass under the documented environment pins. Host/script lanes produce genuine successes; complete governed positive consumption is not established.

No delivery CI, live approval or seal is claimed. Parent Story 9.2 remains in-progress. Full positive write/concurrent-source coverage is explicitly deferred as VG2 until genuine complete evidence can reach it; every current missing prerequisite refuses instead of creating synthetic business success.


Final lifecycle verification: `python3 -B tools/validate-phase-4-story-completion.py --spec _bmad-output/initiative-eventstore/archive-v6/implementation/spec-9-2-story-5-3-nfr-completion-adapter.md --target spec --write` returned ordinary-slice PASS and wrote only this bounded slice label. The same command with `--target tracker` (without `--write`) refused parent completion with `BUSINESS_PREREQUISITE_MISSING`; parent 9.2 remains in-progress. `run-with-temp bash scripts/check-committed-files.sh` passed for 10,576 checked files. Protected files and all initially preserved tracker/customization/historical-spec bytes match the task-start snapshots. All verification children were awaited; no CI delivery or live assurance was created.

### spec-9-2-story-5-3-scanner-evidence-repair.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-9-2-story-5-3-scanner-evidence-repair.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 5.3 NFR4 evidence fails six scanner probes and flags three synthetic fixtures. YAML also hides literals after runtime placeholders.

**Approach:** Repair credential recognition and generate fixture credentials at runtime. Require all seven genuine capability detections while preserving safe controls and meaningful negative tests.

## Boundaries & Constraints

**Always:** Preserve complete tracked-content coverage, existing protections, sorted original path/line diagnostics and bounded decoding. Generate regression credentials at runtime. Preserve fixed adapter probes, selectors, budgets and independently derived coverage. Use `run-with-temp` and private `$TMPDIR` verification workspaces.

**Never:** Add scan exclusions or broad exemptions; weaken failing expectations; substitute synthetic business PASS; change authentication behavior, dependencies, submodules, shared assurance or protected CI/docs. No staging, commits, pushes, remote mutations, approval issuance or workflow dispatch. Historical Story 5.3 labels stay historical; parent 9.2 stays in-progress. This slice grants no whole-NFR closure or genuine complete adapter consumption.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- |
| YAML | Credential sequence or plain scalar with a usable literal, including a placeholder followed by literal text | Report original scalar line; inspect the complete value | Existing finding format |
| Constructors | Positional/named literal secrets in qualified/global credential constructors | Detect regardless of receiving variable name | Existing finding format |
| XML and shell | Credential CDATA or quoted/unquoted space-separated sensitive CLI option | Detect literal credential without absorbing adjacent commands | Existing finding format |
| JWK | Octet JWK with private literal `k`, including nested/reordered/escaped fields | Detect key material at its original location | Existing finding format |
| Safe controls | Exact inert placeholders, supported runtime secret sources, public JWK metadata | Preserve intended acceptance; adjacent literal secrets still fail | No blanket exemption |
| Synthetic fixtures | Generated token or credential-bearing redirect | Preserve original redaction/refusal assertions against generated bytes | No scanner waiver |

</frozen-after-approval>

## Code Map

- `tests/Hexalith.EventStore.Server.Tests/Security/SecretsProtectionTests.cs`: `FindViolationsCore`, YAML sequence skip, `SecretAssignmentGrammar`, `CredentialConstructorPattern`, `XmlSecretElementPattern`; reuse literal/runtime checks and balanced invocation helpers.
- `tests/Hexalith.EventStore.Server.Tests/Security/SecretsProtectionTests.SourceContexts.cs`: `ScanDecodedJson`/`ScanJsonElement` provide decoded keys, recursive objects and original offsets for JWK recognition.
- `tools/phase_4_story_5_3.py`: unchanged `capability_probe` compiles every scanner partial and invokes the real recognizer.
- `tools/tests/test_phase_4_story_5_3.py`: `test_genuine_current_scanner_positive_and_historical_gap_controls` permits misses today.

## Tasks & Acceptance

**Execution:**

- [x] `tests/Hexalith.EventStore.Server.Tests/Security/SecretsProtectionTests.cs`, `SecretsProtectionTests.SourceContexts.cs` and new same-directory `SecretsProtectionTests.CredentialFormats.cs` — implement the formats above using existing helpers; avoid new dependencies and preserve existing detections.
- [x] `tests/Hexalith.EventStore.Server.Tests/Security/SecretsProtectionTests.CredentialFormats.Tests.cs` — add generated rejection/control pairs, multiline/adjacency boundaries, complete YAML scalars, constructor argument variants and decoded/nested JWKs; verify exact locations.
- [x] `tests/Hexalith.EventStore.Testing.Integration.Tests/GeneratedApiSmokePreflightDiagnosticsTests.cs` — replace fixed Bearer/query values in `HealthyResourceWithUnavailableEndpointHasStableSafeDiagnostic`; assert generated values never enter diagnostics.
- [x] `tools/tests/test_phase_4_gate_decision.py`, `tools/tests/test_phase_4_transition.py` — generate fixture token/userinfo values; retain child token isolation and unsafe redirect refusals.
- [x] `tools/tests/test_phase_4_story_5_3.py` — require all seven genuine capability detections without replacing the compiled recognizer or changing the probe denominator.
- [x] This spec and `epic-9-context.md` — record verification, source identity and remaining integration/VG2/assurance prerequisites; preserve parent status and historical specs.

**Acceptance Criteria:**

- Given the compiled current scanner, when the unchanged capability probe runs, then all seven controls detect their generated credentials.
- Given current tracked content, when the complete scanner class runs, then the repository scan and existing regressions pass without exclusions or suppression.
- Given generated diagnostic/transport fixtures, when their original tests run, then redaction, child credential isolation and redirect refusal retain their assertions.
- Given successful scanner evidence, when reporting this slice, then incomplete authentication integration, VG2 guarded-write coverage and absent live assurance remain explicit prerequisites.

## Implementation Notes

- Credential format recognition now reads complete YAML plain/block scalars and sequence items (including indentless sequences), recognizes qualified/global constructor secret arguments, reads bounded shell arguments, joins text/CDATA XML scalars, and recognizes decoded octet JWK key fields in their owning objects. YAML fences retain YAML semantics. Existing runtime-source and inert-placeholder checks remain the decision points; original offsets feed the existing sorted path/line diagnostics and JSON decode budgets remain unchanged.
- Regression credentials are generated at runtime. The original six format methods and added review regressions cover every matrix row, exact locations, literal substitutions, multiline/adjacent boundaries, Unicode-escaped source and JSON, and public metadata controls.
- The complete scan exposed one additional fixed synthetic token in `tools/tests/test_phase_4_story_completion.py`; it now consumes the existing transition fixture's generated token, as do the gate fixtures. Existing child-environment isolation and redirect-refusal assertions remain intact.
- The fixed adapter implementation, probes, selectors, budgets, denominator and independently derived coverage were not changed. No source/index exclusions, shared-index mutations, dependency updates, submodule changes, CI/docs changes, authentication changes or remote operations were made.
- Source identity: baseline and unchanged HEAD are `ceb43c78dca2a0f350eb98efe9f4a376b5de2114`. Verification exercises the working source changes, including both new scanner partials; this is not evidence for a committed or authenticated adapter subject.


## Spec Change Log

- 2026-11-16 (PV1): Restored the existing complete curl-to-jq access-token extraction and PowerShell `Invoke-RestMethod` hashtable/`.access_token` forms after parent full verification exposed seven documentation false positives. The correction accepts only the documented jq token projection/validation filters, retains shell command boundaries, and permits PowerShell hashtable separators only within the balanced token-acquisition invocation. Documentation and scan coverage are unchanged.

- 2026-11-16: Added the minimal generated-token correction in `tools/tests/test_phase_4_story_completion.py` after the complete scan exposed the same fixture pattern there. Frozen intent and acceptance criteria are unchanged.
- 2026-11-16: The broad Phase 4 run exposed a pre-existing workflow-test extraction error after a Dapr prerequisite step was introduced. The already changed transition test now inspects every actual block/single-line run body, retains the no-inline-input assertion, and mutation-tests rejection in a later run body. Protected workflows remain unchanged.


## Review Triage Log

- Investigation triaged generated source quote delimiters, escaped runtime shell quotes, option inventories/help mentions, and Kubernetes secret-reference mappings as syntax/control boundaries. Adjacent generated-literal rejection tests accompany those controls.
- Parent inspection added valid indentless YAML sequences and whitespace-surrounded/mixed CDATA cases; both retain original-line checks. Follow-up YAML cases preserve quoted owners and literal `#`/`-` block payloads. Exact framework qualification and a spoofed-name rejection constrain the repaired environment lookup check.

Review pass 1: all three independent layers completed. Parent verification compiled the current real recognizer and reproduced 17 reported cases; every case exhibited the reported miss or false positive. The result is local diagnostic evidence at `evidence/story-9-2-scanner-repair/review-reproduction-before-fixes.json`, not an adapter result or assurance record. Each finding is recorded separately before grouping. All corrections are internal to the declared format/fixture behavior and add no public surface, dependency, exclusion or authority.

| ID | Verdict | Route | Verified evidence / required correction |
| --- | --- | --- | --- |
| BH1 | high | patch | Constructor comments containing separators or a closing parenthesis hide literal secrets. Parent compiled comma/parenthesis cases both miss; treat comments as trivia while retaining original offsets. |
| BH2 | high | patch | A comment after an empty YAML owner prevents discovery of its credential sequence. Parent compiled case misses; retain the owner across its comment and newline. |
| BH3 | medium | patch | A YAML flow list containing only accepted placeholders is flagged as a credential. Parent compiled control fails; evaluate its scalar members with their own boundaries/types. |
| BH4 | medium | patch | YAML anchor/tag node properties become credential bytes. Parent compiled placeholder controls both fail; separate node properties from the actual scalar. |
| BH5 | medium | patch | A safe multiline quoted YAML list scalar is flagged at its opening quote. Parent compiled control fails; read its complete matching quoted scalar and retain literal rejection. |
| BH6 | high | patch | XML comments/processing instructions break credential-element recognition. Parent compiled mixed-text cases both miss; join text/CDATA across non-value nodes without losing offsets. |
| BH7 | high | patch | A trusted random-command prefix exempts a shell substitution that appends literal output. Parent compiled case misses; require the complete permitted runtime expression rather than its prefix. |
| BH8 | medium | patch | Commented/space-suffixed workflow block headers are read as single-line commands. Both parent mutations evade inspection; recognize the actual block and inspect its body. |
| BH9 | medium | patch | The workflow assertion misses interpolation without spaces around the expression. Parent mutation passes the guard; match valid expression whitespace forms and retain rejection controls. |
| EC1 | high | patch | Generic-type and comment commas shift constructor argument ordinals. Parent compiled examples miss; distinguish generic/comment tokens from top-level argument separators. |
| EC2 | high | patch | Quoted/block YAML string credentials are passed as bare values and dropped by boolean/null exemptions. Parent compiled quoted/block controls miss; preserve scalar type. |
| EC3 | medium | patch | Confirms BH8 with both commented and trailing-whitespace block headers; same independently reproduced body-extraction failure. |
| EC4 | high | patch | The argument-parser change loses prior unqualified-constructor detection for generic/comment commas. Original code enumerated the literal; the new parser selects the wrong argument. Preserve that existing detection. |
| VG1 | high | patch | Verbatim C# doubled quotes are not decoded by the embedded constructor reader. Parent compiled generated-secret case misses; decode this source-string form with original offsets and add a rejection/control pair. |
| PV1 | medium | patch | Final complete scanner run passed 297/298 but rejected seven existing deployment examples. The stricter shell-runtime check rejects documented curl-to-jq token extraction and PowerShell hashtable/response-property syntax. Preserve those complete supported runtime forms with rejection controls for appended commands/literal output; do not edit or exempt the documentation. |


## Verification

- Parent post-review verification reported **297/298 scanner cases passed**, with the tracked-content case finding false positives at `deployment-azure-container-apps.md:583,593`, `deployment-docker-compose.md:530`, and `deployment-kubernetes.md:657,667,819,829` (PV1). These were existing documented runtime token-acquisition expressions, not usable committed credentials.
- PV1 focused correction: `run-with-temp python3 -B _bmad-output/implementation-artifacts/evidence/scanner-evidence-repair/review_focused.py` passed **15/15** selected format/constructor cases, with zero build warnings/errors. The new control reads all seven expressions from the unchanged deployment documents and rejects runtime-generated appended commands, literal output, and literal-producing jq filters. [PV1 focused result](../../../../implementation-artifacts/evidence/scanner-evidence-repair/pv1-focused-csharp.log). The parent's broad Phase 4 run was not restarted, and full repository verification remains with the parent.

Pre-review source identity: unchanged HEAD/baseline `ceb43c78dca2a0f350eb98efe9f4a376b5de2114`; SHA-256 of the sorted `sha256sum`-format manifest for the nine implementation/test files is `faafceb26aec62ceb7441d66f2041ed306864feecc6f2a4f502ff60a196b46b8`. The manifest is local scratch at [source-sha256.txt](../../../../implementation-artifacts/evidence/scanner-evidence-repair/pre-review/source-sha256.txt). These checks were recorded during implementation; final review verification follows below. Parent 9.2 and historical spec/tracker labels were not changed.

- Private owning-project verification: `run-with-temp python3 -B _bmad-output/implementation-artifacts/evidence/scanner-evidence-repair/verify_private.py`; the final scanner follow-up used `SCANNER_ONLY=1 run-with-temp python3 -B _bmad-output/implementation-artifacts/evidence/scanner-evidence-repair/verify_private.py`. The job copies working tracked bytes plus the new partials below `$TMPDIR/checkout`, uses the original read-only tracked Git inventory, and removes the private checkout after child work finishes. The shared index is never modified.
- In that private checkout, each owning project used `dotnet build tests/<project>/<project>.csproj --configuration Debug --disable-build-servers -m:1 -p:UseSharedCompilation=false -p:UseHexalithProjectReferences=true -p:UseNuGetDeps=false`, for `Hexalith.EventStore.Server.Tests` and `Hexalith.EventStore.Testing.Integration.Tests`. Both builds passed with zero warnings/errors; no broad build or environment blocker remains. Exact expanded commands are preserved in the [server build log](../../../../implementation-artifacts/evidence/scanner-evidence-repair/pre-review/Hexalith.EventStore.Server.Tests-build.log) and [diagnostic build log](../../../../implementation-artifacts/evidence/scanner-evidence-repair/pre-review/Hexalith.EventStore.Testing.Integration.Tests-build.log).
- `dotnet tests/Hexalith.EventStore.Server.Tests/bin/Debug/net11.0/Hexalith.EventStore.Server.Tests.dll -class Hexalith.EventStore.Server.Tests.Security.SecretsProtectionTests` passed **292/292**, zero skipped/not run, including the complete tracked-content scan and every new matrix test. [Scanner class log](../../../../implementation-artifacts/evidence/scanner-evidence-repair/pre-review/Hexalith.EventStore.Server.Tests-class.log).
- `dotnet tests/Hexalith.EventStore.Testing.Integration.Tests/bin/Debug/net11.0/Hexalith.EventStore.Testing.Integration.Tests.dll -class Hexalith.EventStore.Testing.Integration.Tests.GeneratedApiSmokePreflightDiagnosticsTests` passed **25/25**, zero skipped/not run. [Diagnostic class log](../../../../implementation-artifacts/evidence/scanner-evidence-repair/pre-review/Hexalith.EventStore.Testing.Integration.Tests-class.log).
- `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_*.py'` ran **256 tests in 662.498s: 255 passed, one failed**. The failure at the original transition-test line 795 inspected adjoining YAML environment fields rather than a run body. [Original broad result](../../../../implementation-artifacts/evidence/scanner-evidence-repair/pre-review/phase-4-python.log).
- After correcting that test extraction, `run-with-temp env PYTHONPATH=tools/tests:tools python3 -B -m unittest test_phase_4_transition.TransitionTests.test_workflows_permissions_pins_triggers_lf_and_required_check_name test_phase_4_transition.TransitionTests.test_workflow_run_body_guard_rejects_inline_inputs_in_later_body` passed **2/2**. This includes the unchanged assertion against all real workflow bodies and rejection of injected inline inputs in a later body and single-line commands, including valid `- run:` steps with adjacent environment bindings. The entire broad suite was not rerun. [Focused correction result](../../../../implementation-artifacts/evidence/scanner-evidence-repair/pre-review/workflow-run-body-focused.log).
- Final-source focused verification uses `run-with-temp python3 -B _bmad-output/implementation-artifacts/evidence/scanner-evidence-repair/scan_final_new_files.py`. It calls the **unchanged** genuine `capability_probe`, requiring all seven detections, then uses that exact compiled recognizer against the two new partials, the finalized spec, and the corrected transition test. New files are outside Git's original tracked inventory and are therefore covered explicitly without staging. [Final capabilities and supplemental scan](../../../../implementation-artifacts/evidence/scanner-evidence-repair/pre-review/final-new-files-scan.log).
- `run-with-temp bash scripts/check-committed-files.sh` passed for **10,587** tracked entries. [Guard log](../../../../implementation-artifacts/evidence/scanner-evidence-repair/pre-review/committed-files.log). `git diff --check` passed.
- Repository lifecycle baseline gap: the required pre-edit Aspire start/resource inspection was missed. The later `run-with-temp aspire describe --non-interactive` exited 0 and reported **no running AppHost**; this establishes no pre-edit or runtime baseline. [Current-state inspection](../../../../implementation-artifacts/evidence/scanner-evidence-repair/pre-review/aspire-describe.log).

Authentication integration, VG2 guarded-write coverage, and live authenticated assurance/approval/seal consumption remain separate prerequisites. These local scanner results grant neither genuine complete adapter consumption, whole-NFR closure, approval issuance, nor parent Story 9.2 completion. No approval, workflow dispatch, commit, push, or remote mutation was performed.


Final parent verification after review corrections (2026-11-16):

- Every review finding, including PV1, is corrected; none is deferred. The complete matrix is covered by the original format methods, added review regressions, diagnostic class and transport tests. All covering C# methods ran in the full class with zero skipped/not-run cases; the parent read the complete implementation delta and checked these results.
- Final source identity: HEAD/baseline remains `ceb43c78dca2a0f350eb98efe9f4a376b5de2114`. The nine implementation/test files' sorted SHA-256 manifest has digest `c7642a73a5db4b510bd34642ab3d7e91ee14f87d8b762ae2c8a9787217ddf692`; [manifest](../../../../implementation-artifacts/evidence/story-9-2-scanner-repair/final-source-sha256.txt). These are uncommitted working bytes, with no delivery CI or authenticated seal.
- `run-with-temp python3 -B _bmad-output/implementation-artifacts/evidence/story-9-2-scanner-repair/verify_final_private.py` built both owning projects in Debug/source-reference mode with zero warnings/errors; diagnostic class **25/25** passed. The complete scanner initially reported **297/298**, exposing PV1's seven legitimate runtime examples; [preserved initial result](../../../../implementation-artifacts/evidence/story-9-2-scanner-repair/post-review-initial/Hexalith.EventStore.Server.Tests-class.log).
- After PV1, `SCANNER_ONLY=1 run-with-temp python3 -B _bmad-output/implementation-artifacts/evidence/story-9-2-scanner-repair/verify_final_private.py` passed the complete scanner class **299/299**, zero errors/failures/skips/not-run, with zero build warnings/errors. Supplemental scans of both new partials and this spec found no secrets. The checked driver propagates failed builds/classes/scans. [Final scanner log](../../../../implementation-artifacts/evidence/story-9-2-scanner-repair/final-verification/Hexalith.EventStore.Server.Tests-class.log); [diagnostic log](../../../../implementation-artifacts/evidence/story-9-2-scanner-repair/final-verification/Hexalith.EventStore.Testing.Integration.Tests-class.log).
- `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_*.py'` passed **258/258 in 674.077s**. [Final Phase 4 log](../../../../implementation-artifacts/evidence/story-9-2-scanner-repair/final-phase-4-python.log). The C# runtime-expression correction was additionally covered by the final complete scanner and fresh genuine probe.
- `run-with-temp python3 -B _bmad-output/implementation-artifacts/evidence/story-9-2-scanner-repair/reproduce_review.py` now matches all **17/17** expected detections/acceptances against the real compiled recognizer and actual workflow assertion. [Post-fix results](../../../../implementation-artifacts/evidence/story-9-2-scanner-repair/review-reproduction.json). This diagnostic changes only its private test inputs; it cannot grant business authority.
- Parent Story 9.2 remains in-progress. Authentication/Keycloak integration within fixed bounds, VG2 successful concurrent-source guarded-write coverage, other business adapters/consumers and live authenticated CI/approval/seal consumption remain separately required. The missed pre-edit Aspire baseline remains explicitly documented above.

- Fresh final `run-with-temp python3 -B _bmad-output/implementation-artifacts/evidence/scanner-evidence-repair/scan_final_new_files.py` passed **7/7 unchanged genuine capability controls** and reported zero findings for both new partials, the finalized spec and corrected transition fixture. [Final probes and supplemental scan](../../../../implementation-artifacts/evidence/story-9-2-scanner-repair/final-seven-probes-and-new-files.log).
- Final `run-with-temp bash scripts/check-committed-files.sh` passed **10,587** tracked entries; all new task files are regular files outside evidence paths and below 1 MiB. `git diff --check` and protected workflow/CI/docs comparisons pass. The parent rechecked every implementation digest against the final manifest; all verification children have completed.
- The epic context records this bounded delivery so later Story 9.2 work does not repeat the historical scanner blockers. Historical specs and the parent tracker remain unchanged. The approved frozen scope prohibits staging/committing; changes remain uncommitted.

Final lifecycle verification: `run-with-temp python3 -B tools/validate-phase-4-story-completion.py --spec _bmad-output/initiative-eventstore/archive-v6/implementation/spec-9-2-story-5-3-scanner-evidence-repair.md --target spec --write` returned `PASS`, disposition `ordinary-slice`, and wrote only this slice label. Its claim has no whole-NFR or parent-story closure. Parent Story 9.2 remains in-progress; no tracker completion was attempted.

### spec-9-2-story-5-3-private-authentication-integration.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-9-2-story-5-3-private-authentication-integration.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Scanner repair is delivered, but the Story 5.3 adapter still lacks complete authentication integration evidence. Its last genuine run failed fixture startup and exceeded its output bound without completed XML.

**Approach:** Repair private Dapr prerequisites and authentication topology isolation, then execute the unchanged integration lane before attempting VG2 completion-writer proof.

## Boundaries & Constraints

**Always:** Retain all four selectors, 180-second lane budget, 1 MiB output limit, complete adapter denominator, positive discovery and zero failures/skips/not-run. Use real JWT/Keycloak and production writer-protocol activation. Assert persisted tenant isolation. Own disposable resources and await cleanup. Use `run-with-temp`; put disposable copies/feeds/outputs beneath TMPDIR and useful logs outside it. Distinguish fresh and historical evidence.

**Never:** Steal leases, mutate shared Redis, bypass TLS/authentication/health gates, suppress failures, narrow coverage, increase budgets to pass, or fabricate success. Do not change production security policy, dependencies/submodules, protected CI/docs, remote settings/approvals; do not stage/commit/push. Preserve historical labels and parent 9.2 `in-progress`. VG2, other consumers/adapters and live assurance remain separate; grant no NFR/readiness closure.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected behavior |
| --- | --- | --- |
| Private prerequisites | Bound Dapr binaries and fresh scratch | Required directories exist; no caller credentials/configuration inherited |
| Authentication evidence | Real services and all four selected classes | Complete XML; positive discovery per selector; every case passes within fixed bounds |
| Foreign ownership | Existing foreign marker/lease or another topology | Preserve it; use an owned store or refuse before mutation |
| Failure/termination | Startup failure, budget exhaustion or interruption | Truthful bounded FAIL; owned child/resource cleanup; no completion authority |

</frozen-after-approval>

## Code Map

- `tools/phase_4_story_5_3.py`: private prerequisites, diagnostic-only new-source membership, exact-owner cleanup across both validator processes; unchanged `LANES`, `counts` and execution bounds.
- `src/Hexalith.EventStore.Aspire/DevelopmentRouteCatalogTransportDocker.cs`: existing internal extraction also carries the invocation owner, so bounded parent cleanup covers stopped extraction containers without changing transport custody or public API.
- Integration project root: `tests/Hexalith.EventStore.IntegrationTests/`. Paths below are relative to it.
- `Fixtures/KeycloakAuthFixture.cs`, `Security/AspireTopologyFixture.cs`, `Security/PrivateAuthenticationInfrastructure.cs`: one owned cohort, real credentials, catalog/transport readiness and cleanup.
- `Security/ProjectionDeliveryWriterProtocolTestLease.cs`: authentication fixtures supply private Redis explicitly; production activation, marker restoration and foreign-lease refusal remain enforced. Other fixtures retain constructor compatibility.
- `EventStore/JwtAuthenticationIntegrationTests.cs`: real positive gateway evidence and existing middleware negatives; `ContractTests/KeycloakAuthenticationTests.cs`: persisted isolation plus real signed denial controls.
- `tools/phase_4_story_completion.py`: final inventory rechecks already exist; VG2 needs genuine passing evidence.
- `src/Hexalith.EventStore.Contracts/Deployment/ProductionProfileValidationResult.cs`: two readonly auto-properties preserve the concurrent commit's public getters and `unevaluated` values while fixing CA1822 so verification can build.

## Tasks & Acceptance

**Execution:**

- [x] `tools/phase_4_story_5_3.py`, `tools/tests/test_phase_4_story_5_3.py` — complete token-free Dapr scratch and add prerequisite/isolation controls.
- [x] Integration-root `Fixtures/KeycloakAuthFixture.cs`, `Security/AspireTopologyFixture.cs`, `Security/ProjectionDeliveryWriterProtocolTestLease.cs` — isolate owned state/endpoints and repair reproduced startup/transport failures with safe cleanup.
- [x] Integration-root `Security/ProjectionDeliveryWriterProtocolTestLeaseTests.cs`, `EventStore/JwtAuthenticationIntegrationTests.cs`, `ContractTests/KeycloakAuthenticationTests.cs` — verify ownership/cleanup, real authentication and persisted tenant separation.
- [x] This spec and `_bmad-output/initiative-eventstore/archive-v6/implementation/epic-9-context.md` — record commands, counts, source identities, remaining prerequisites and any delivery CI link.

**Acceptance Criteria:**

- Given complete prerequisites, when the unchanged lane runs, then all four selectors produce complete passing XML within fixed bounds.
- Given foreign ownership or initialization failure, when setup/cleanup runs, then foreign state is preserved and owned cleanup succeeds or reports its precise failure.
- Given final source, when the full adapter diagnostic reruns, then every fixed lane and seven scanner probes retain genuine outcomes without an assurance claim.

## Implementation Notes

The four selectors share one owned gateway/Counter/Keycloak cohort. The fixture uses private Redis, ephemeral endpoints, a run-private HTTPS certificate with normal chain/hostname verification, and the SDK's checksum-pinned Dapr 1.19.1 Development Sentry/placement/scheduler transport. Discovery uses a separate private SQLite directory, outside immutable component inputs. Fixture-private realm imports issue signed UI/service surface claims; unmarked and reserved-tenant clients provide real negative controls. No production realm or authentication policy changed.

Writer activation still calls the authenticated production cutover endpoint and checks the persisted marker. Its original strict pre-cutover health policy is unchanged. Readiness also requires both applications' real health checks, the sample's full native sidecar health, and the mutually authenticated gateway-to-sample `/health` hop. A real Keycloak client-credentials token scoped to `sample` metadata then exercises the protected metadata endpoint. The SDK's committed readback supplies credential-free generation hints only; the receiver authenticates the workload and independently reacquires live catalog authority. Authentication denials fail immediately. No business command is submitted or retried during readiness. Both tenants use the same aggregate ID and distinct command IDs; persisted envelopes assert the exact tenant, aggregate, causation ID and empty CounterIncremented payload. The reserved client receives both a valid tenant grant and the forbidden `system` grant; denied commands assert absence of an event.

The adapter creates an empty private Dapr components directory and includes new source files in diagnostic inventories only, with identical path/mode membership checks at capture and acceptance. It explicitly supplies private transport custody outside checkout ancestry and beneath the wrapper temporary directory. Authenticated membership rules, all selectors, the 21-lane plan, seven scanner probes, and execution bounds remain unchanged. Inner and outer validator processes share a fresh ownership label; the parent can reap owned containers if its bounded child dies before cleanup. Cleanup inspects and removes immutable container IDs, attempts every owned member after individual failures, and accepts disappearance only after an exact-ID absence check. Composite cleanup retains failed handles for retry. Cleanup logs survive an outer failure. No shared repository index is written.

The current transport prerequisite is Linux, the existing checksum-pinned Dapr runtime/CLI, Docker and the existing profile images. Other interactive hosts, full AppHost qualification, VG2 and live assurance remain outside this slice.

Concurrent commit `f85419d501f279e9a813435aa73538185ad26ada` entered the shared tree during verification. It added 29 production-profile files and introduced CA1822 on `ProductionProfileValidationResult.Authorization` and `.Qualification`. The approved baseline above is preserved. After all candidate builds passed, a routine build repair retained both instance getters as readonly auto-properties initialized to the same `unevaluated` value. The public API and both status values are unchanged; all other concurrent work is preserved.

## Spec Change Log

- Independent review identified eight direct internal corrections: extraction labels, continued exact-ID cleanup, immutable C# removal, retryable composite disposal, private temporary custody, diagnostic membership, persisted identities and mixed reserved-grant verification. No public API, production security policy, selector or budget changed; every finding is triaged individually below.

- 2026-11-16: Owner approved the frozen intent and directed continuation. The frozen block is unchanged.
- Implementation discovery: the SDK SQLite startup-ordering helper requires directly launched native executables; this fixture retains the pinned CLI. The incompatible helper was removed. Mutable discovery state was moved outside component inputs after a genuine failed run. Real sidecar-hop health readiness repaired the first-command startup race.
- Verification correction: an early implementation-agent queue continued after a failed build and used a stale assembly. Those results were discarded; the parent driver stops on every failed build. Diagnostic exception instrumentation existed only in a disposable sample copy and is excluded from qualification evidence.
- Owner explicitly approved the minimal CA1822 repair in the concurrent production-profile result type. Later diff audit removed an auxiliary diagnostic collector that could prevent cleanup and made cancellation callback failures reportable without skipping cleanup.
- Anonymous health alone did not eliminate an intermittent first-command failure: `full-current-3` retained a genuine failed integration outcome. Protected metadata readiness now verifies the service JWT path before test bodies; it issues real IdP tokens and never invents an authority lease or approval.

## Review Triage Log

All three independent reviewers completed before triage. Every finding is recorded individually below before grouping. Parent Story 9.2 remains `in-progress`.

| ID | Verdict | Evidence and disposition |
| --- | --- | --- |
| B1 | medium | SDK extraction writes its intent before `docker create`, but labels only `hexalith.eventstore.transport`; both timeout reapers select the authentication label. Forced termination can retain a stopped container. Patch the internal extraction label propagation; retain exact-owner checks. |
| B2 | medium | Python cleanup stops on the first failed inspect/remove. Docker auto-removal can make a listed immutable ID disappear while other owned IDs remain. Patch to attempt every ID and aggregate real failures. |
| B3 | medium | C# disposal verifies a name, then removes that name. A replacement between these calls can be foreign. Patch to inspect identity and owner together, then remove only that immutable identity. |
| B4 | medium | Initialization failure calls `SafeShutdownAsync`, and xUnit later calls disposal again. The infrastructure currently marks itself disposed and discards `_transport` even when the SDK retains live processes for retry. Patch to retain failed handles and mark completion only after successful release. |
| B5 | medium | Custody is currently selected beside the repository. A normal wrapper invocation in the existing checkout writes outside its TMPDIR, while a nested checkout's parent is rejected by the SDK. Patch custody to private temporary space outside checkout ancestry. |
| B6 | medium | `inventory` admits untracked source, but final diagnostic revalidation compares tracked membership only. A newly added source after binding is omitted without refusal. Patch membership recomputation and regression coverage. |
| B7 | medium | Both persisted events are checked only by event type. `EventEnvelope` also contains tenant, aggregate and causation identity; copied envelopes under both tenant keys can pass the current assertion. Patch to assert the actual tenant and originating command identities. The domain's `CounterIncremented` payload is intentionally empty, so invented distinct payloads are unnecessary. |
| B8 | false | The cited 403 paths return from `CommandsController.SubmitCoreAsync` before command dispatch, so they cannot queue a later append. Immediate absence checks observe this synchronous refusal; no reachable delayed-persistence path producing the described false pass was identified. |
| B9 | low | A mutable Redis tag limits exact infrastructure reproducibility, but does not change the tested signed-token or persisted-isolation assertions. Binding a new container-provenance contract adds machinery beyond a direct correction; reject this low-impact improvement in this local diagnostic slice. Dependency changes remain prohibited. |
| B10 | false | Awaited StackExchange.Redis connection establishment and bounded connection retries precede all lease-test commands; the main fixture also starts transport and healthy applications before using Redis. `docker run` returning before readiness does not bypass those consumer checks. A Redis that never starts causes a real failed test. |
| B11 | medium | Concurrent commit `f85419d501f279e9a813435aa73538185ad26ada` documents `statestore` for every actor app, contradicting AD-5's distinct component names for other apps in a namespace. This is pre-existing concurrent production-profile work; defer. The frozen intent excludes protected production docs changes. |
| B12 | medium | The concurrent production-profile document describes `ProductionProfileValidator.Validate` and canonical codec behavior, but this commit provides records only and no such implementation. Defer to that independently owned production-profile delivery; do not add it to authentication work. |
| E1 | medium | The SDK extraction path has managed `finally` cleanup but no authentication-owner label; a killed worker cannot execute it. Patch; same demonstrated leak as B1. |
| E2 | medium | A listed container can disappear before inspection/removal because Docker owns auto-removal; the first failure currently prevents remaining cleanup attempts. Patch; same defect as B2. |
| E3 | medium | The C# ownership check and removal both target a reusable name rather than the inspected immutable ID. Patch; same defect as B3. |
| E4 | medium | The SDK rejects custody beneath any enclosing Git checkout. Choosing only the inner repository's parent therefore fails a reachable nested layout. Patch; same custody selection defect as B5. |
| V1 | medium | Pre-verified broken-verification gap: the reserved client grants only `system`, while the request targets `tenant-a`; ordinary missing membership independently returns 403. Patch the real token to contain both grants and assert both before the existing refusal/persistence checks. |
| V2 | medium | The extraction containers have durable receipts and a transport label but are outside the new authentication cleanup inventory. Patch; same demonstrated leak as B1/E1. |
| V3 | medium | The reviewer reproduced a late untracked `late.cs` addition passing `assert_stable(..., diagnostic=True)`. Authenticated membership remains unaffected. Patch; same defect as B6. |

Grouped patch entries: extraction ownership (B1/E1/V2), cleanup continuation (B2/E2), immutable removal (B3/E3), retryable infrastructure disposal (B4), temporary custody (B5/E4), diagnostic membership (B6/V3), persisted identity assertions (B7), and mixed reserved-grant control (V1). Each is a direct internal correction for the demonstrated state, adds no public API, and preserves the approved intent. Deferred entries B11 and B12 belong to concurrent production-profile work. No frozen-intent renegotiation or spec loopback is required.

All eight grouped patches are implemented and verified. Fresh Debug/source checks passed 27/27 controls and all four authentication selectors 29/29. The actual SDK was forcibly interrupted after its first stopped extraction container was created; parent cleanup removed both it and Redis, a fresh query found zero owned containers, the workspace was removed and no matching job process remained. The complete post-review adapter passed all 21 lanes; shared Phase 4 regressions passed 264/264. The five additional stopped-extraction controls also passed. No introduced medium/high finding remains open; B11 and B12 are recorded in the deferred-work ledger for the concurrent production-profile owner.

## Design Notes

At planning, the invocation authorized scoped preparation under the execution clarification. Both investigation agents recommended integration repair before VG2. Historical logs showed missing Dapr components and foreign-lease refusal. Scanner repair was already delivered. The implementation and fresh evidence below supersede that planning-time state.

## Verification

- Establish the required Aspire baseline before edits using its lifecycle skill.
- Build the integration project in disposable Debug/source mode; invoke its assembly with xUnit single-dash selectors for affected classes.
- `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_story_5_3.py'`; run shared Phase 4 regressions after adapter changes.
- `run-with-temp python3 -B tools/validate-story-5-3-nfr.py --logs <new-ignored-log-directory>` — retain fixed Release/package-mode evidence; missing prerequisites refuse.
- `run-with-temp bash scripts/check-committed-files.sh`; `git diff --check`. Use the mandatory completion validator for any slice `done`; retain parent status.

Recorded local results, with no delivery CI link or assurance claim:

- Baseline lifecycle prerequisite: disposable `aspire start --isolated`, `aspire describe`, and `aspire stop` exited 0. Resources were Starting/Waiting; this was not a healthy baseline qualification.
- Approved-baseline diagnostic `approved-baseline-6`: Debug/source build succeeded with 0 warnings/errors; ownership/TLS/cutover controls 20/20; all four authentication selectors 29/29 in 65.137 seconds, 183,992 output bytes. Selector discovery was JWT 12, contract 9, E2E security 6, smoke 2; no skips/errors/not-run. This copy omitted only the concurrent commit's 29 additions. Its source manifest SHA-256 is `baebcfcc2cbea8cf9d76224167e04ad091dca6ccd4ed2a363b642333b0675ebb`. It is not a current-tree adapter PASS.
- Current-tree full adapter `full-current-1`: truthful FAIL. Nine builds failed with CA1822; eight test lanes were explicitly unavailable after failed builds. Load-token 6/6, script preflight 56/56 and all seven scanner capability probes passed. The complete fixed plan was retained. Inventory SHA-256: `5393fc4620061c3728de6970e9c54ae6e20b58ae1447d75b3a8168232e102053`.
- Proposed-build-fix diagnostic `proposed-build-fix-2`: all 21 lanes reported; 20 passed. Integration passed 29/29 in 70.724 seconds, 189,482 bytes. The remaining scanner failure reported four new literal-only token-call assignments, subsequently changed to the existing explicit username-variable pattern without changing scanner rules. This result includes an unapplied production-profile proposal and is not current-tree evidence.
- Adapter controls: 26/26 in 16.622 seconds; the strengthened outer-budget control also passed separately. Final broader Phase 4 controls passed 261/261 in 818.048 seconds after the outer cleanup change.
- Real timeout-cleanup probe: an intentionally blocked child exceeded five seconds after starting a genuine owned Redis container. The expected `STORY_EVIDENCE_LIMIT` occurred; exact-owner cleanup removed the container and a fresh Docker query found zero owned containers. No foreign resource was mutated.
- `full-current-2` passed all 21 lanes, but the subsequent failure-path-hardened `full-current-3` reported integration 28/29. That intermittent failure remains a genuine FAIL rather than being replaced with the earlier PASS. Response instrumentation was confined to disposable copies and is not qualification evidence.
- Corrected protected-readiness check `final-authenticated-readiness-2`: current Debug/source build succeeded with 0 warnings/errors, controls 20/20 and authentication 29/29 in 76.954 seconds. The preceding wrong-header probe was correctly refused with 401 and is retained as a failed diagnostic.
- `final-release-stability-1`: fresh Release/package build and 20 controls passed, followed by four uninstrumented cohorts of all four selectors: 29/29 each in 68.063, 72.595, 64.527 and 69.338 seconds. All 116 cases passed with no failures/skips/errors/not-run; every cohort retained the 180-second and 1 MiB bounds and completed owned cleanup.
- Pre-review `run-with-temp python3 -B tools/validate-story-5-3-nfr.py --logs _bmad-output/implementation-artifacts/evidence/private-auth-parent/full-current-4`: PASS, all 21 lanes, no gaps or diagnostics, seven of seven scanner probes. Genuine .NET cases were 689/689 and script preflight 56/56; no failures/skips/errors/not-run. Integration was 29/29 in 84.671 seconds, 168,182 output bytes. Solution Release build: 0 warnings/errors. Inventory SHA-256: `2be3d53bba7eb3e16d3bab25888d6e6d46129e0b14f0f101a87cfa40a819f025`; unchanged plan SHA-256: `b3fb8169b66b70b24248a8312b5a5b67c7ff773409437f115b0d758b68bdeea7`. This is a dirty-source local diagnostic (`root_tree: null`), not authenticated completion consumption.
- `run-with-temp bash scripts/check-committed-files.sh`: PASS, 10,619 tracked files. `git diff --check`: PASS.
- Useful logs and exact argv/source inventories are ignored scratch under `evidence/private-auth-parent/`. They are diagnostics, never a reusable approval, seal or completion authority. Startup, output-bound and incomplete-custody failures remain recorded as FAIL.


Post-review final verification (supersedes the pre-review source snapshot):

- `run-with-temp python3 -B _bmad-output/implementation-artifacts/evidence/private-auth-parent/verify-review.py post-review-debug-1`: Debug/source build PASS, zero warnings/errors; ownership/TLS/cutover controls 27/27 in 3.209 seconds; complete authentication selectors 29/29 in 93.696 seconds, 160,938 output bytes. The actual SDK interruption reached real extraction-container creation and the expected 12-second bound. Exact-owner cleanup removed the stopped extraction container and Redis; a fresh query found none remaining. The wrapper removed its workspace, and a separate process check found no matching job processes.
- Focused implementation regression driver: both integration and Server.LiveSidecar Debug/source builds passed with zero warnings/errors; ownership/custody 7/7, extraction ownership 5/5 and both changed real-Keycloak cases 2/2. A timed-test analyzer failure was corrected by linking cancellation to the test token before any runtime cases ran; no failed-build assembly was used.
- `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_phase_4*.py'`: PASS, 264/264 in 1014.074 seconds, including all 29 adapter controls. The added controls reject late untracked additions/mode drift without writing the shared index, continue after inspected/removed container disappearance, and report genuine errors after attempting remaining owned IDs.
- `run-with-temp python3 -B tools/validate-story-5-3-nfr.py --logs _bmad-output/implementation-artifacts/evidence/private-auth-parent/full-post-review-1`: PASS, all 21 lanes, no gaps or diagnostics, 689/689 .NET cases, 56/56 script cases and 7/7 scanner probes. Authentication 29/29 in 91.215 seconds, 175,408 output bytes, with exact selector discovery 12/9/6/2 and zero failures/skips/errors/not-run. Solution Release build: zero warnings/errors in 101.42 seconds. Inventory SHA-256 `203eb56142de351f2a4392d13376e753af68eb8b31e8697b15ce2ca827bcf44c`; unchanged plan SHA-256 `b3fb8169b66b70b24248a8312b5a5b67c7ff773409437f115b0d758b68bdeea7`; source count 19,280. This binds the tested dirty local source (`root_tree: null`) before these result annotations; it supplies no authenticated completion consumption or assurance authority.
- `run-with-temp bash scripts/check-committed-files.sh`: PASS, 10,619 tracked files. All disposable verification jobs exited; their owned resources and workspaces were cleaned. `git diff --check`: PASS.

Matrix audit:

| Frozen row | Executed coverage |
| --- | --- |
| Private prerequisites | `test_private_dapr_home_has_empty_components_without_ambient_copy`; bounded-process token/environment controls; complete adapter PASS |
| Authentication evidence | Four fixed selectors, positive discovery 12/9/6/2; post-review 29/29 in both Debug and Release with the fixed 180-second/1 MiB bounds; persisted tenant/aggregate/causation assertions and the signed mixed reserved-grant refusal |
| Foreign ownership | Real private-Redis foreign-marker/lease and restoration controls; exact-container-owner refusal control; TLS own/foreign certificate controls; all 27 post-review C# controls passed |
| Failure/termination | Real expected five-second timeout and owned-container removal; outer-budget ownership/retained-log control before/after startup; detached descendant/output-bound controls; actual SDK interruption during stopped-container extraction and zero remaining owned resources/processes; post-review broader Python 264/264 |

Completion writer: `python3 -B tools/validate-phase-4-story-completion.py --spec _bmad-output/initiative-eventstore/archive-v6/implementation/spec-9-2-story-5-3-private-authentication-integration.md --target spec --write` returned PASS with disposition `ordinary-slice`, derived story `9.2` and empty NFR/high-risk NFR coverage. Only this spec was marked done. The parent tracker remains unchanged at `in-progress`; VG2 and authenticated Story 5.3 consumption remain separate. No commit or push was made, as the approved frozen scope prohibits both.

### spec-9-2-story-5-3-guarded-concurrent-write-proof.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-9-2-story-5-3-guarded-concurrent-write-proof.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** VG2 requires passing Story 5.3 evidence to reach the writer's final inventory check. Existing concurrent-write coverage exercises an ordinary story; the scanner and authentication repairs now permit attempting the governed path.

**Approach:** Add an explicit integration driver exercising both completion targets in disposable repositories, with real Story 5.3 business validation and synthetic GitHub transport facts. For each target, prove an unchanged write succeeds and a concurrent business-source edit refuses completion while preserving that edit.

## Boundaries & Constraints

**Always:** Use `run-with-temp` for the proof; keep scratch beneath `$TMPDIR` and await and clean owned children/containers. Bind complete private source, root gitlinks and runtime inputs. Label synthetic approvals/runs truthfully. Preserve historical labels and parent 9.2 `in-progress`. Run the full plan afresh on every evaluation and consumption, with all existing bounds and seven scanner probes.

**Approved 2026-11-21:** Replace the retired packaging selector with a product test that publishes the Release Sample API to private output and starts that output in Production. Explicit HTTPS authority configuration with RS256 must serve a liveness probe and challenge an anonymous protected request. Omitting the algorithm must fail before serving and without echoing the generated credential. Retain the other lanes and selectors.

**Never:** Fabricate business PASS, reuse saved evidence, bypass guards, weaken coverage/budgets, skip prerequisites, modify shared Git or dependencies/submodules, dispatch workflows, post approvals, change remote settings, or claim live seals, NFR/readiness or parent closure. CI provisioning and other consumers remain separate.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|---------------|----------------------------|----------------|
| Positive, each target | Exact private subject, complete genuine evidence, synthetic valid platform facts | Real consume/write changes only intended lifecycle fields | Any failed prerequisite refuses |
| Concurrent business edit, each target | Same candidate; fresh genuine consumption; source changes during final temporary-file preparation | `SOURCE_MISMATCH`; edit preserved; destination unchanged; temporary file removed | Assert genuine PASS evidence and boundary reached |
| Incomplete environment | Missing SDK, Dapr, Docker or required input | Explicit nonzero diagnostic | No skip or fabricated result |
| Published Sample API | Release publish with complete Production authority settings, then with the algorithm omitted | Loopback liveness and protected-route challenge for the complete configuration. Explicit validation failure before listening for the incomplete configuration | Bounded child execution and cleanup |

</frozen-after-approval>

## Code Map

- `tools/phase_4_story_completion.py`: `complete`; authenticates consumption and rechecks inputs before replacement.
- `tools/phase_4_story_5_3.py`: inventory, materialization, Git-object and audited execution helpers.
- `tools/phase_4_transition.py`: `Control.evaluate`/`consume`; approval, run and candidate-equality checks.
- `tools/tests/test_phase_4_story_5_3.py`: private Git-object helpers and refusal controls.
- `tests/Hexalith.EventStore.Contracts.Tests/Packaging/PublishedProductionAuthenticationTests.cs`: exercise actual Sample API SDK publish output with the Production authentication contract. Use `samples/Hexalith.EventStore.Sample.Api/Program.cs` and the dynamic loopback binding and process-cleanup pattern from `tests/Hexalith.EventStore.Sample.Tests/SampleApi/SampleApiCatalogReadinessTests.cs`. Inspect the generated endpoint through the real server.
- `tools/phase-4-transition.schema.json`: bind the exact packaging selector under the unchanged `packaging-auth-contract` lane ID.
- `tools/tests/test_phase_4_story_completion.py`, `tools/tests/phase_4_transport_fixture.py`: ordinary concurrency and HTTP controls.
- `tests/Hexalith.EventStore.Contracts.Tests/Deployment/ProductionProfileTests.cs`, `tools/tests/test_publication_authority.py`: generated negative-fixture canaries and non-echo assertions; unambiguous credential-reference metadata lookup.
- `tests/Hexalith.EventStore.Contracts.Tests/Deployment/ProductionProfileV2Tests.cs`: equivalent runtime-generated unknown-field canary for the separately delivered v2 contract, retaining explicit schema and non-echo assertions.
- `deferred-work.md`: VG2. Latest private-authentication spec records 21 passing local lanes; rerun for new evidence.

## Tasks & Acceptance

**Execution:**
- [x] `tools/tests/check_phase_4_story_5_3_guarded_write.py` — add explicit driver with private snapshots and real commit/tree identities. Validate authored fixture messages with pinned commitlint before storing objects.
- [x] Driver and `tools/tests/phase_4_transport_fixture.py` — bind HTTP facts to private inputs and genuine candidates. Per target: evaluate, consume/write, restore private bytes, then freshly consume with a source edit at final `.story-completion-` preparation. Six business executions; scope injection to that destination/prefix. The audited replacement run passes both targets.
- [x] `tests/Hexalith.EventStore.Contracts.Tests/Packaging/PublishedProductionAuthenticationTests.cs`, `tools/phase_4_story_5_3.py`, and `tools/phase-4-transition.schema.json` — publish and directly run the real Sample API as the replacement for the retired selector, then rerun the complete guarded-write proof.
- [x] `tools/tests/test_phase_4_story_5_3.py` — fast identity, injection and preservation controls. Keep expensive execution outside ordinary discovery and the 15-minute fixture workflow.
- [x] Repair the six concurrent production-profile test-fixture scanner findings without changing scanner policy, production APIs, malformed-digest controls or assertion coverage; build/run `ProductionProfileTests`, run publication-authority controls, then run the complete scanner class before a fresh proof attempt.
- [x] This spec, `epic-9-context.md` and the VG2 ledger entry — record commands, counts, input identities, CI availability and disposition; retain history.

**Acceptance Criteria:**
- Given each target, when the driver runs, then its positive control writes only intended lifecycle fields after genuine evidence and shared consumption pass against synthetic platform facts.
- Given each positive subject, when business source changes at final temporary preparation during a fresh consumption, then completion returns `SOURCE_MISMATCH`, preserves the edit and original destination, and leaves no completion tempfile.
- Given failed or unavailable business evidence, when verification runs, then the driver fails explicitly and issues no success claim.
- Given local verification, when results are recorded, then distinguish synthetic platform facts, genuine business evidence and unavailable live assurance; parent 9.2 stays in progress.

## Implementation Notes

- Owner approved this spec and requested implementation on 2026-11-16. The frozen block matches the approved draft. The existing baseline is preserved; parent tracker already reads `in-progress` and needs no synchronization write.
- Pre-edit disposable Aspire baseline: `aspire start --isolated --non-interactive --format Json`, `aspire describe --non-interactive`, and `aspire stop --non-interactive` each exited 0. Logs remain ignored scratch under `evidence/guarded-write-parent/baseline-2/`.
- The first two full attempts retained genuine FAIL results: the fixed 180-second gateway build bound blocked both; the first also had one 15-second authentication smoke request timeout. All later passing lanes remain separate evidence and never substitute for the failed prerequisite.
- Run 3 passed the unchanged gateway build in 100.45 seconds, then genuinely executed 360 gateway cases. The reusable-content scanner refused six concurrent production-profile test-fixture locations in the two files above. The parent assessed a minimal test-only prerequisite repair as within the approved boundaries: generate endpoint/unknown-field canaries at runtime and assert non-echo of those actual values; rename the JsonNode metadata accessor `Credential` to `CredentialReference`; generate the Python unknown-field canary and assert its absence from refusal diagnostics. Fixed malformed-digest sentinels, scanner policy, production APIs, selectors and budgets remain unchanged. This clarification does not alter frozen intent or establish positive completion.
- The first fixture repair passed all 130 production-profile and 23 publication-authority cases but retained three scanner ambiguities. The follow-up keeps direct JsonNode credential-reference lookups at the three metadata call sites and removes the helper, while assigning the Python canary directly from `secrets.token_hex(32)` and reading it back for the non-echo assertion. Both C# methods retain their original sentinel assertion as well as the generated-canary assertion, preserving all existing malformed-input coverage.
- Direct Python subscript assignment still entered the scanner's embedded-literal context. The final fixture uses a plain `record.update` mapping containing only the runtime-generated canary, then reads back that value for the same explicit schema-refusal and non-echo assertions. No static canary or scanner exemption is introduced. Targeted failures remain retained under ignored scratch, and full-proof execution still requires fresh complete business evidence.
- Resumption run-5 captured the separately delivered production-profile v2 tests and found one equivalent static unknown-field canary. The parent assessed the same minimal test-only prerequisite repair as within the approved boundaries: generate the key/value at runtime, assert non-echo of that actual value, and retain the original literal non-echo assertion. Unknown/missing-field, null and duplicate-field controls, production APIs, scanner policy, malformed-digest controls, selectors and bounds are unchanged. A pre-edit disposable Aspire attempt timed out before returning resource-state evidence; exact-owned detached startup cleanup is recorded below. That baseline remains FAIL and supplies no known-good resource-state claim.
- The current package proof uses Sample API because its production startup and challenge can be exercised independently on real Kestrel within the existing lane bound. Gateway startup also writes operational indexes through Dapr. The existing gateway, Admin host, AppHost publish-model, and live authentication lanes continue to cover those hosts. The audited build and Aspire CLI archive verification fixes are already in the worktree. The implementation agent runs the focused replacement check. The parent runs the full six-execution proof and updates the verification record and lifecycle after the implementation handoff.

## Spec Change Log

- 2026-11-21. Run-audited-2 refused the first candidate because commit `9146021ff5ee6a4d17c153072c8b6b7a5450728d` retired `Packaging.ContainerPublishingGovernanceTests`. The owner approved replacing that selector and rerunning all six executions. The replacement proves the original Story 5.3 production smoke inputs against published product code. Keep the full plan, audit settings, source bindings, and both writer acceptance controls.

## Review Triage Log

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| BH1 | medium | defer | The separately committed typed-query emitter writes the assembly name directly, bypassing the existing namespace resolver; an assembly containing a hyphen produces invalid generated C#. This predates the guarded-write resumption and is outside its intent. |
| BH2 | medium | defer | The emitter dereferences the first attribute argument without a null guard; Roslyn can expose a null typed constant and abort this generator before other valid declarations emit. This is separately owned generator behavior. |
| BH3 | medium | defer | The result symbol reaches a generic type argument without rejecting void or unbound generic types; these legal attribute type expressions produce invalid generated source. This is separately owned generator behavior. |
| BH4 | medium | defer | Public generated methods expose the result type without effective-accessibility checks, so an internal result creates an inconsistent-accessibility compiler error. This is separately owned generator behavior. |
| BH5 | medium | defer | Collection accepts public static classes, which cannot be emitted as parameter or generic argument types. This is separately owned generator behavior. |
| BH6 | medium | defer | Collection traverses namespaces but not containing types, so an accessible nested attributed request gets no binding. This is separately owned generator behavior. |
| BH7 | maybe-false | defer, unverified medium | Referenced discovery intentionally names directly referenced Contracts in its API documentation and filters `.Contracts`; whether `.Requests` is also an authorized enrollment surface needs the owning generator contract/owner decision. If required, those declarations are silently omitted. |
| BH8 | medium | patch | A disposable parent probe passed a new `.git/proof` log destination through main: it created its report in Git metadata before the genuine missing-repository refusal. Reject metadata paths before creating output. |
| BH9 | medium | patch | A disposable parent probe used an existing sibling plus `..` to resolve log output inside TMPDIR while the lexical guard passed; the report was created there and would be removed with scratch. Compare resolved containment while preserving original symlink checks. |
| BH10 | medium | defer | The added correlation OnStarting behavior has no response-starting exception-path assertion. This duplicates VG2's preverified regression gap in separately committed middleware behavior. |
| EC1 | medium | patch, grouped with BH9 | The edge-case reviewer independently reproduced the same resolved-inside-TMPDIR destination and loss of retained proof artifacts. The parent reproduced the actual main path without substituting business PASS. |
| VG1 | medium | defer | Preverified: generated-query tests compile and inspect substrings but never invoke the binding; swapping tenant and aggregate arguments remains unobserved. This belongs to the separately committed generator delivery. |
| VG2 | medium | defer, grouped with BH10 | Preverified: direct middleware tests never start a response, and the real 503 test checks body correlation but not its response header; removing OnStarting leaves these assertions satisfied. This belongs to separately committed middleware behavior. |

All findings were adjudicated individually before grouping. BH9/EC1 share the missing resolved containment check; BH10/VG2 share the missing handled-exception header regression assertion. The two driver fixes are small internal patches for demonstrated destination states. No frozen intent or parent lifecycle change is needed; the complete source-bound proof must be refreshed after patching.

BH8 and BH9/EC1 are patched: main rejects the owning Git directory/common metadata paths before mkdir and compares resolved log/TMPDIR containment while retaining the original symlink checks. The four focused main-path controls pass, including linked-worktree preservation and valid persistent `..` output. Parent full adapter discovery passes 37/37 in 15.681 seconds (`post-review-adapter-controls.log`). Nine separately owned/unverified follow-ups are appended to the deferred-work ledger. Run-6 remains genuine evidence for its exact pre-patch subject; fresh complete run-7 is required before final completion of the patched driver.

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| R2-BH1 | medium | defer | The existing fixture supplies worktree bytes for Contents. A normalized worktree variant can diverge from the private Git blob. All 19 Contents objects for each audited target match both their canonical Git and exact-byte identities, so the completed proof is unaffected. |
| R2-BH2 | medium | defer | Recursive mkdir can create a directory traversed by a lexical path containing `..` even when the resolved destination is outside Git metadata. The unchanged driver received a direct persistent path in this run. |
| R2-BH3 | false | reject | The real writer checks the inventory before replacement and then performs only the selected destination replacement. The asserted collateral write has no reachable caller in the reviewed execution. |
| R2-BH4 | low | reject | A date rollover between the existing tracker writer and its oracle could fail a correct test. This rare test-only timing edge would require coordinated time handling. Both audited tracker operations completed on the same date. |
| R2-BH5 | false | reject | The schema and runtime deliberately accept the same current fixed selector and refuse stale results. Historical evidence remains tied to the recorded source and schema, which are available from the corresponding commit. Current consumption reruns the plan. |
| R2-BH6 | medium | defer | The complete proof binds the original private source. The separately advanced root dependency pins received the focused audited build and published-site behavior check. Whole-proof verification of the later subject remains distinct. |
| R2-BH7 | low | reject | The new test buffers ordinary SDK and host diagnostics for time-bounded children. All six captured package runs completed with bounded observed output. A separate byte cap would add stream coordination for a failure mode requiring unexpectedly verbose child output. |
| R2-BH8 | maybe-false | defer | An orphan retaining a redirected pipe could outlive the immediate child in standalone execution. The fixed commands reproduced no such child and the outer guarded-proof runner reaps descendants. A targeted standalone process fixture would settle reachability. |
| R2-BH9 | medium | defer | The separate route-catalog tool setup evaluates `TMPDIR` after image pulls and download. A direct invocation missing scratch can change the local image cache before refusing. |
| R2-BH10 | low | defer | The separately delivered legacy sidecar selects its scheduler port by closing a temporary listener before Docker binds it, so concurrent allocation can collide. |
| R2-EC1 | medium | defer | The unchanged proof CLI excludes superproject Git metadata only. An independently reproduced old-form direct submodule allowed result output inside its own Git directory. The audited run uses the selected evidence directory outside Git metadata. |
| R2-EC2 | medium | defer | The existing package scan follows a symlinked ID or version parent. The canonical archive change leaves that behavior unchanged. The completed run uses a fresh private NuGet cache created by the SDK. |
| R2-EC3 | low | reject | The same existing midnight oracle edge as R2-BH4. The driver ran both tracker controls with a consistent date. |
| R2-EC4 | false | reject | The mock is active only within one sequential call to `complete`. That call makes exactly one matching temporary-file request, so a second destination cannot be attributed to the selected operation. |
| R2-EC5 | medium | defer | The separate offline product hook installs ApiCompat and invokes its tests without staging the exact control reference metadata. The legacy job separately stages the reference package and passes `RELEASE_API_CONTROL_PACKAGES`. |
| R2-EC6 | medium | defer | The separate folded-snapshot job now installs the SDK from `global.json` and still executes a net10.0 legacy consumer. A worker without the older runtime cannot start that consumer. |
| R2-EC7 | medium | defer | carried BH1. The same typed-query emitter still uses the assembly name verbatim for a generated namespace. |
| R2-EC8 | medium | defer | carried BH2. The separate generator still indexes and casts the constructor arguments with no null validation. |
| R2-VG1 | low | reject | No restore warning is generated by the healthy dependency set. The six builds ran with the configured audit policy. A synthetic vulnerability-feed refusal fixture adds a separate test setup and exercises a counterfactual regression. |
| R2-VG2 | low | defer | The canonical archive recheck has no intra-inventory mutation test. Existing controls cover changes between passes and the adapter rebinds the private cache throughout execution. |
| R2-VG3 | medium | defer | carried VG1. The separately owned typed-query tests still omit an invocation that asserts all emitted routing fields. |
| R2-VG4 | medium | defer | Independent reproduction of the same separately initialized submodule metadata destination as R2-EC1. |

The review grouped overlapping findings after individual triage. The selected package and authentication proof uses the direct persistent output path, canonical Contents bytes and a fresh private cache. Follow-ups cover the previously existing driver and cache edge cases, independent deliveries, and validation of the externally advanced dependency subject.

## Verification

- Baseline source is `a40642d90bcf11dc866c0e1204d32eb78a7c238e`; private fixture messages passed the owning pinned commitlint CLI with zero problems or warnings before new tree/commit storage. All nine root gitlinks and complete required source/runtime inputs are retained in each ignored diagnostic inventory.
- `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_story_5_3.py' -v`: updated suite 35/35 PASS (20.892s); six focused driver controls also pass, including an actual missing-repository-input failure through `main` with nonzero FAIL, no PASS/skip and preserved diagnostic.
- Individual completion discovery through `run-with-temp`: 32/32 PASS (102.119s). Initial transition discovery: 43 cases, 23 PASS/20 FAIL (1266.356s), all failures `PREDECESSOR_LIMIT` under high host contention. The serialized `-k test_real_oq8_evaluation_then_authenticated_consumption` representative later passes 1/1 (22.597s) with unchanged limits; this does not relabel the broad failed run.
- Initial full driver commands use `--logs _bmad-output/implementation-artifacts/evidence/story-9-2-guarded-write/run-1`, `run-2` and `run-3`, all through `run-with-temp`; all exit 1 without a positive candidate or writer invocation. Run 1 has 18/20 executed lane records PASS, 328/329 executed .NET cases PASS, scripts 56/56 and probes 7/7. Run 2 has 19/20 records PASS and all 329 executed .NET cases PASS, scripts 56/56 and probes 7/7. Run 3 executes all 21 records: 20 PASS/1 FAIL, 688/689 .NET cases PASS, scripts 56/56 and probes 7/7; its only gap is the genuine reusable-content scanner finding described above. Missing gateway tests in runs 1–2 remain explicit gaps.
- Private run-1 head/tree: `17f8ce04f5538579a33f6f6a1ec7eeeebda49532` / `cfbd7f1d3a5e92debc6dac985e9e76dc4fcb7f43`; inventory `92741c1b271ca6ea22fa8509f2d0e583b5aa67f6b939ae3ce6a9cd54ad3a623c`. Runs 2–3 head/tree: `95e346e0ba133c0d04e3e13065783cdb194b5f98` / `f0d0b5736ad654b4e38c8ea9396f3ef062e401eb`; inventory `f9a0b00c8490e599c0b47e39dc8a9879049d24e543319550f19e887deeab8a21`. Each binds 19,299 source files, with unchanged submodule-membership digest `047164279aafbc528ed2c6095eb2d7a7a7f21c2e0538125c4b672291bfef36c8`. No failed evidence is reused.
- Fixture prerequisites were checked serially in fresh wrapper-private snapshots with unchanged fixed Release build options and native 180-second bounds. Direct `-class Hexalith.EventStore.Contracts.Tests.Deployment.ProductionProfileTests` passes 130/130; individual publication-authority discovery passes 23/23; final direct `-class Hexalith.EventStore.Server.Tests.Security.SecretsProtectionTests` passes all 299/299. The exact wrapper commands and child invocations are retained in ignored `verify_fixture_repairs_2.py` and `verify_fixture_repairs_4.py` diagnostics beside their logs. Earlier partial scanner refusals and one ad hoc runner tuple error remain historical failures. No production/scanner code, selectors, coverage or budgets were changed.
- `run-with-temp python3 -B tools/tests/check_phase_4_story_5_3_guarded_write.py --logs _bmad-output/implementation-artifacts/evidence/story-9-2-guarded-write/run-4` exits 1 after four fresh business executions. Executions 1–3 each PASS all 21 fixed lanes, 689/689 .NET cases, scripts 56/56 and all seven scanner probes. The real spec write passes exact shared consumption and changes only intended lifecycle bytes; the next fresh consumption reaches final temporary preparation exactly once, returns `SOURCE_MISMATCH`, preserves the business edit and original destination, and removes its completion tempfile. The driver restores and rechecks its owned private inputs between targets. The tracker evaluation then executes all 21 lanes but FAILS `integration-auth:STORY_EVIDENCE_FAILED`: 28/29 authentication cases pass and `KeycloakAuthenticationTests.ConcurrentTenantCommands_EventsRemainIsolated` hits the unchanged 15-second `HttpClient.Timeout` (134.771s cohort). Its other 20 lanes pass, giving 688/689 .NET cases, scripts 56/56 and probes 7/7. Tracker candidate, positive write and concurrent-write boundary are not reached; executions 5–6 remain unproven. Host load rose from 17.20 at launch to approximately 79 during tracker authentication. This is a partial local proof, not a complete VG2 PASS.
- Run-4 private head/tree is `f21ddd9cc0a59019569b0582e872d486fae9ee30` / `62151abf8c04f596b928e8b2111632d197e82951`; all four reports bind inventory `224ea7c7a527e2ca42f0cbf571e34bdc987570282962fbd8147133b68b9bbf85`, 19,299 source files and all nine root gitlinks. All four have identical package digest `89fad1c6c99a09c9673e511b88a398eea917264be6255809a01f8733bf13a50c` and toolchain digest `de0d197f32e813c21f0053d4a3b71eab5ef06481a0e35f4c94a463eb9510b1de`. `spec-outcome.json` retains the observed spec boundary result; failed tracker evidence remains separate. The command and all owned children exited, and wrapper-private scratch was removed.
- Concurrent shared history is preserved separately: `70bf20dceaafd37229236e11d279a5d6ea434759` adds the separately owned 75-line Story 3.19 infrastructure-scope spec; later `0be0c922883d4ea61b18e843e24472162261d934` adds typed Gateway query bindings, its contract attribute/emitter/tests and correlation middleware changes. Approved baseline/frontmatter and ongoing private input identities remain unchanged. The captured private proof does not validate that later production head; a future complete attempt must capture current code afresh.
- Final serial controls against current working source: individual `test_phase_4_story_5_3.py` discovery through `run-with-temp` passes 35/35 in 26.842s; individual completion discovery passes 32/32 in 76.771s; focused transition discovery with `-k test_real_oq8_evaluation_then_authenticated_consumption` passes 1/1 in 38.264s. Exact commands/logs are `final-adapter-controls.log`, `final-completion-controls.log` and `final-transition-representative.log` under the ignored diagnostic root above. No broad transition rerun or additional expensive full attempt is claimed; the original broad failure and incomplete tracker matrix remain open. All serial jobs exited and cleaned their scratch.
- Parent independently read the complete baseline diff including untracked files and separately owned concurrent commits, checked the recorded spec outcome, and verified all five changed code files match the run-4 source inventory. `run-with-temp bash scripts/check-committed-files.sh` passes for 10,651 tracked files; `git diff --check` passes. The approved frozen block is unchanged (SHA-256 `a55352ccdca8e48bde9c20ef27aa957c69d82c9de49fcae95947417b9df0a79b`). The matrix audit leaves both tracker write/race outcomes unproven, so the workflow remains at step-03 acceptance verification; step-04 review and completion have not run.
- No live approval, authenticated seal or delivery CI covers these private local subjects. The expensive driver remains outside ordinary discovery and the 15-minute fixture workflow; CI provisioning and other consumers remain separate. All completed jobs have awaited owned children and removed wrapper-private scratch.
- Resumption against clean shared HEAD `d8171e6cc18cd4b67ea310822b36e49d007fa2ec` reruns individual adapter and completion discovery through `run-with-temp`: 35/35 PASS (23.689s) and 32/32 PASS (37.452s), recorded in `resumed-adapter-controls.log` and `resumed-completion-controls.log`. Fresh full command `run-with-temp python3 -B tools/tests/check_phase_4_story_5_3_guarded_write.py --logs _bmad-output/implementation-artifacts/evidence/story-9-2-guarded-write/run-5` exits 1 after one genuine execution: all 21 lanes execute, 20 PASS/1 FAIL, 688/689 .NET cases, scripts 56/56 and probes 7/7. Authentication passes 29/29 (111.537s); the reusable-content scanner finds the static unknown-field credential canary in the concurrently delivered `ProductionProfileV2Tests.cs:288`. No candidate, positive write or concurrent-write boundary is reached. Private head/tree is `4f95a073a6ac6f06a4d741127c728f19f58000a6` / `fa25ffb3f907f040c4483c0e7e3d5c9ed95ee2ea`; inventory `0736497f0a569f41efeb7a3c28f17c7e8f924fb227889b47d02bcd4067380003` binds 19,318 source files and all nine root gitlinks. Package/toolchain digests remain `89fad1c6c99a09c9673e511b88a398eea917264be6255809a01f8733bf13a50c` / `de0d197f32e813c21f0053d4a3b71eab5ef06481a0e35f4c94a463eb9510b1de`. Owned children exited and wrapper scratch removal was independently confirmed. The original failure remains retained and does not supply passing evidence for a later repaired subject.
- Pre-edit resumption baseline command `run-with-temp python3 -B _bmad-output/implementation-artifacts/evidence/story-9-2-guarded-write/verify_resumed_baseline.py` exits 1: private-HOME `aspire start --isolated --format Json --apphost <private-project> --non-interactive` exceeds its separate 600-second diagnostic startup timeout; `describe` is not reached. Exact-target ordinary stop exits 0 but reports no running AppHost before detached startup finishes, and scratch cleanup encounters a live writer. A subsequent exact-target force stop exits 7 because the temporary project is gone. Recovery verifies detached Aspire PID/process group `810189`, start time `13473620`, session and exact wrapper `TMPDIR` before sending SIGINT to that owned group. AppHost/DCP children exit; independent process and Docker inspection finds no remaining processes or containers bound to that owned scratch, and wrapper scratch is removed. Full diagnostics and ownership/outcome observations remain under `resumed-baseline/`. This is a failed baseline attempt and an explicit resource-state verification limitation; it is not business evidence and is not repeated with that detached-start script.
- Fresh resumption fixture checks run with `run-with-temp python3 -B _bmad-output/implementation-artifacts/evidence/story-9-2-guarded-write/verify_fixture_repairs_5.py _bmad-output/implementation-artifacts/evidence/story-9-2-guarded-write/fixture-repair-checks-6` and exit 0. Direct assembly execution passes all 235 production-profile cases (v1 130/130, v2 105/105), publication-authority discovery passes the current 25/25 cases, and the complete scanner class passes 299/299. Release build options and native 180-second bounds are unchanged; exact child commands, XML counts and logs remain in that ignored directory. The prior `fixture-repair-checks-5` snapshot refused `SOURCE_MISMATCH` because verification notes changed during capture; it ran no builds/tests and remains a separate retained failure. The successful wrapper awaited children and removed scratch. These focused prerequisites do not replace the required fresh six-execution proof.
- Full individual transition discovery `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_transition.py' -v` now passes 43/43 in 806.359s; `resumed-transition-controls.log` retains this fresh broad regression result. This successful run is separate from the historical 23 PASS/20 time-bound FAIL run and does not relabel it. The job exited 0 and removed wrapper scratch.
- Fresh complete command `run-with-temp python3 -B tools/tests/check_phase_4_story_5_3_guarded_write.py --logs _bmad-output/implementation-artifacts/evidence/story-9-2-guarded-write/run-6` exits 0. All six genuine executions pass all 21 unchanged lanes apiece: 126/126 lane results, 4,134/4,134 .NET cases, 336/336 script cases and 42/42 scanner probes, with no gaps, failures, skips, errors or not-run cases. Each authentication cohort passes 29/29. Both real completion targets pass their positive write after fresh shared consumption and change only intended lifecycle/date bytes. Each subsequent fresh consumption reaches final temporary preparation exactly once, returns `SOURCE_MISMATCH` for the business-source edit, preserves that edit and the original destination, and removes its completion tempfile. The driver restores and rechecks all owned private bytes between targets. `spec-outcome.json`, `tracker-outcome.json` and `guarded-write-result.json` retain these complete local outcomes; none reuses failed or saved business evidence.
- Run-6 private head/tree is `e83513343fa13224510d834fbba0e73964b90658` / `24a05aa7561966737417a37b9735055e355413f1`, based on shared `d8171e6cc18cd4b67ea310822b36e49d007fa2ec`. Every report binds identical inventory `d063e8c0499f7fbe11bd0ac79ffd4ffeb52a22c8e34595b36849cb586683f5ad`, 19,318 source files and all nine root gitlinks; plan, package and toolchain digests are unchanged. A separate local result audit compares all six reports, both target outcomes and ten current relevant code files with the captured inventory. It confirms the approved frozen block is unchanged (SHA-256 `a55352ccdca8e48bde9c20ef27aa957c69d82c9de49fcae95947417b9df0a79b`). All six exact-owner authentication cleanup listings are empty, the owned process/scratch recheck finds none remaining, and Docker inspection finds no container bound to that scratch. The wrapper has exited and removed its private workspace.
- Final `run-with-temp bash scripts/check-committed-files.sh` passes for 10,668 tracked files (`resumed-committed-files.log`), and `git diff --check` passes. Only the v2 test fixture and the spec/context/VG2 records changed in this resumption; no shared Git state, dependencies, workflows or submodules were mutated. All execution tasks are checked, while this spec remains `in-progress` for parent workflow review and guarded completion; the parent tracker remains `in-progress`.

### Remaining assurance and workflow

- Final resumption disposition (2026-11-17): step-04 remains at failed post-patch verification. Step-05 and the completion writer are not run, this spec stays `in-review`, and parent Story 9.2 stays `in-progress`. The review rule requires HALT/escalation when verification fails and cannot be fixed within the slice. The two remaining failures occur in unchanged business tests; selectors, assertions and budgets are preserved. No failing or old-subject result is accepted as a current complete proof.
- Fresh run-8 command is `run-with-temp python3 -B tools/tests/check_phase_4_story_5_3_guarded_write.py --logs _bmad-output/implementation-artifacts/evidence/story-9-2-guarded-write/run-8`; exit 1, `STORY_EVIDENCE_FAILED`, diagnostic `genuine evidence failed: 1-spec-evaluate: sample-api-ui:STORY_EVIDENCE_FAILED`. All 21 lanes execute: 20 PASS/1 FAIL, 688/689 .NET cases, 56/56 scripts and seven probes. `SampleApiHostMiddlewareTests.Host_WhenDevelopmentHttpAuthorityRequiresHttpsMetadata_FailsBeforeServing` expects `OptionsValidationException` but WebApplicationFactory throws `ObjectDisposedException` for IServiceProvider. Authentication passes 29/29 and the final Release solution build passes. No candidate or writer is reached. All children finish, the exact-owner authentication cleanup list is empty, and wrapper scratch is removed.
- Run-8 private head/tree is `6d99a17630632fab13a926a04b25f8017ec5c710` / `889fa7a2c68fc7dcbf689f45bb0effadd53da27f`, based on concurrent shared HEAD `3b2350e7c1fff640131f8101596c78a59e31a03f`. Its inventory is `7d0649ecf0f270f52b49062e06868071850c4f611b34290513aa11ddb7f40e3d` (21,492 source files), root membership `3cb8c432561d3c98728b9fb8cf067b99578d4a51080f16653b16585ce4894377`, submodule membership `1309146cdbf6c00abd7b1455bcefb8ef431261f279deb3fd838d5ed8b2326f13`, package-input digest `04931d162e4cd8dac7de2f747c6d15c2119ab978e0055866c480485326771f40`; toolchain and fixed-plan identities remain unchanged. Every one of the nine root gitlinks differs from run-7. The external sync commit recorded below includes this workflow's code fixes; the later separate bridge refactor changes transition/schema inputs. These external changes are preserved and older PASS results do not validate them.
- Exact external revisions are `8d409495926a568c5e2679f726b76f7de5dd85d5` (sync including the reviewed code fixes and all root gitlinks) and `3b2350e7c1fff640131f8101596c78a59e31a03f` (separately owned isolated profile bridge). This workflow performed no shared Git mutation; it preserves the external commits and leaves only its final verification/context/ledger notes uncommitted.
- On current shared HEAD, `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_story_5_3.py' -k guarded_driver -v` passes 4/4 (`current-head-path-controls.log`). It covers actual Git/common metadata refusal, lexical TMPDIR refusal, real private Git-object construction and persistent-output failure reporting without executing the expensive business plan. The 37-case adapter PASS and 43-case transition PASS above remain evidence for their earlier subjects, not refreshed current-head claims. Current driver/test/v2-canary bytes match the externally committed fixes. Frozen intent remains byte-identical to task-start HEAD; no owned proof processes or wrapper scratch remain. `run-with-temp bash scripts/check-committed-files.sh` passes for 10,673 files and `git diff --check` passes.
- The advanced required Hexalith baseline was reread after detecting the concurrent gitlink changes. Its audit policy now forbids disabling dependency audits, whereas the inherited fixed diagnostic plan explicitly sets `NuGetAudit=false`. No unmodified gate, release or assurance PASS is claimed by these diagnostics. Reconcile the current plan/policy and resolve the two recorded business-test failures before another complete proof; no more full proof is scheduled in this stopped review.

- Post-review fresh run-7 (`run-with-temp python3 -B tools/tests/check_phase_4_story_5_3_guarded_write.py --logs _bmad-output/implementation-artifacts/evidence/story-9-2-guarded-write/run-7`) exits 1. Five executions pass all 21 lanes; the final tracker-race consumption executes the unchanged complete plan but authentication passes only 28/29: `KeycloakAuthenticationTests.ConcurrentTenantCommands_EventsRemainIsolated` hits its unchanged 15-second HttpClient timeout. Aggregate evidence is 125/126 passing lanes, 4,133/4,134 .NET cases, 336/336 scripts and 42/42 probes. Both positive writes and the spec race pass, but tracker race injection is never reached. Final diagnostic is `STORY_EVIDENCE_FAILED: concurrent write failed before source boundary: STORY_EVIDENCE_FAILED`; no final tracker race or patched-driver completion is claimed. Private head/tree is `072df084c0401982d81da3e563c106df561bdb1a` / `1d744def9b6da8eea500362730e17ac0b0e56e04`, common inventory `654586c31a6bfc7ecce175a6c741c5f737efd2ad11979e94537fdc056badbf15` (19,318 files and nine root gitlinks). The wrapper/children exit and scratch removal is confirmed. The historical run-6 PASS remains bound only to its pre-patch subject. The patch keeps all selectors/budgets unchanged; a fresh complete run-8 is required, with this failure retained independently.

- Parent acceptance audit read the complete unified baseline diff, including separately committed work and all untracked changes. All execution tasks and matrix rows are satisfied by run-6's two positive writes/two final-preparation refusals and the executed real missing-repository-input nonzero control. The parent independently inspected all six complete reports and both boundary outcomes and confirmed wrapper scratch removal. The frozen intent and original baseline remain unchanged. Step-04 independent review follows; the parent tracker remains `in-progress`.

- Run-6 completes the local two-target/six-execution VG2 proof. Workflow review remains pending; no live approval, authenticated seal or delivery CI covers these private subjects. No workflow was dispatched or remote setting changed.
- The pre-edit Aspire resource-state baseline remains a retained FAIL and explicit limitation despite exact-owned recovery. It supplies no resource-health or known-good-baseline claim.
- Historical failures remain FAIL. CI provisioning, other consumers/adapters, whole-NFR and readiness authority remain separate; parent Story 9.2 stays `in-progress`.

### Audit-enabled resumption on 2026-11-21

- Shared source began at `147159db98074b7769645ccc4aaaf0099df03326`. The pre-edit `aspire run --isolated --non-interactive --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj` started from a disposable copy. `aspire describe` reported resources including waiting dependencies, and the exact isolated AppHost stopped. The wrapper removed its scratch and the local Docker inventory returned to its starting set.
- Project builds now inherit the repository NuGet audit policy. The isolated scanner project enables direct and transitive auditing at all severities, with audit warnings treated as errors. The first audited run refused seven lanes. It exposed Aspire 17's unversioned CLI archive copies and unrelated compiler warnings promoted by the initial standalone probe settings. The verifier now binds the canonical versioned archives and accepts a CLI copy only when its bytes match that verified archive. The scanner treats only its audit warnings as errors. A focused test checks a valid copy, altered bytes, an unexpected archive and missing canonical input.
- `run-with-temp python3 -B tools/tests/check_phase_4_story_5_3_guarded_write.py --logs _bmad-output/implementation-artifacts/evidence/story-9-2-guarded-write/resume-2026-11-21/run-audited-2` exited 1 at the first evaluation. All nine project builds and the Release solution build passed. Twenty of 21 lanes passed, including 635 .NET cases, the 29-case live authentication lane, 56 script cases, and all seven scanner probes. The retired packaging selector discovered zero tests, so the driver refused before producing a candidate. The private head and tree were `022a90c014357bd4661c38325843d76489c78ac2` and `2b71b1f1b561f2bf699591104c7548fa6ec0c5a7`. Inventory `079969f6779cbd594bf7530c77b02d14793c1d7459bad904c0f707fb2b398cb2` binds 21,612 source files and ten root gitlinks. The retained report SHA-256 is `591f77d057681565a4c1210165881363cc983c6a6fd415da8ca628f9db95eef9`.
- The prior Sample API startup failure did not recur. Four focused executions of the former failure and all eight tests in its class passed. Both audited driver attempts before the selector replacement passed the full 48-case Sample API/UI lane. The live authentication cases in run-audited-2 passed within their original limits. Historical failures remain recorded against their respective subjects.
- After owner approval, the replacement packaging test passed against fresh Release publish output in a disposable snapshot with the private head and tree `5771c976f9ff018a8a896b957cda56f6b5c12131` and `aeeadfc482e5c6dc61452d4ae945d447c50f31a1`. The initial focused attempt exposed a JSON console parser error. The successful rerun consumed the structured listening event and passed the liveness, challenge, early startup rejection, and non-echo checks. The complete scanner passed 299/299. Exact build and test arguments are recorded under the ignored `evidence/story-9-2-guarded-write/focused-published-api-2/` directory. The canonical selector is bound in both the adapter and transition schema. All 18 schema cases passed with the new selector.
- Earlier in this resumption the individual adapter, completion, transition and risk-matrix fixture suites passed 38/38, 32/32, 43/43 and 147/147. The live matrix CLI separately exited 1 for missing assurance evidence. These fixture results and the private publish result have no live CI seal or owner attestation.
- `run-with-temp python3 -B tools/tests/check_phase_4_story_5_3_guarded_write.py --logs _bmad-output/implementation-artifacts/evidence/story-9-2-guarded-write/resume-2026-11-21/run-audited-3` exited 0 with NuGet auditing enabled. All six fresh executions passed all 21 lanes. They executed 3,816 .NET cases, 336 script cases and 42 scanner probes with zero failures, errors, skips or not-run cases. Each live authentication lane passed 29/29 and each published-app test passed. Both guarded writes changed only their intended lifecycle bytes. Both concurrent runs reached final preparation exactly once, refused with `SOURCE_MISMATCH`, preserved the new business bytes and original destination, and removed their temporary completion file.
- The full run binds private head `5771c976f9ff018a8a896b957cda56f6b5c12131`, tree `aeeadfc482e5c6dc61452d4ae945d447c50f31a1`, and source/runtime inventory `a95371495b05125f390d16f0318cb02da87fe2be6331ffb46ff443ddcc2d7f52` with 21,613 source files and ten root gitlinks. All six reports agree on the plan digest `3e5f359f83052febb1f5917ea778a9c44d65ccf5f878aef49623a2a36faec302`, package digest `f38928c97eb44742255a61345cedce84bae9341710faf0fbe4acc7a038933793`, and toolchain digest `de0d197f32e813c21f0053d4a3b71eab5ef06481a0e35f4c94a463eb9510b1de`. The overall report SHA-256 is `409d364ae30980596bf2f1435691fdf11ee597408af0c184d57c9189250e9b92`. A separate audit validated the six reports and both candidates against the updated schema, checked both outcomes, and matched the current driver, writer, adapter, tests and schema bytes against the source inventory. All six exact-owner cleanup listings were empty and the wrapper scratch was removed.
- Shared HEAD advanced to `dfcf5e9cc5f018714ec6befdb13ae90cb925cab4` while the private run was underway. The captured proof remains specific to its original source and dependency pins. A focused audited Release Contracts build and the published-app test passed separately on a disposable copy of the newer pinned source with the same test bytes. That check archived the locally available direct submodule objects at their declared commits and left shared checkout state intact. Log and pin records are in `resume-2026-11-21/advanced-source-*`. The fixture run uses synthetic GitHub platform facts. The live matrix still fails for missing assurance evidence and the tracker completion CLI refuses parent 9.2 with `BUSINESS_PREREQUISITE_MISSING`.
- The completion writer passed with `--target spec --write` and recorded this slice as done. The parent tracker still records Story 9.2 as in progress. The audited proof, review and current package check are retained in the working tree and ignored evidence logs.

### spec-9-2-tenant-gate-business-evidence.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-9-2-tenant-gate-business-evidence.md

<frozen-after-approval reason="BMAD implementation scope">

## Intent

Give the G-TENANT gate a business evidence adapter. A gate decision must identify the EventStore and Tenants revisions that passed the Story 2.14 qualification and authenticate the corresponding CI evidence, seal and human attestation.

## Boundaries & Constraints

On 22 November the owner approved a current-source gate. Both EventStore runs must qualify the exact EventStore head being evaluated. The qualifying Tenants source and package runs must share an exact Tenants head whose EventStore gitlink matches that SDK head.

Use the gate's declared subjects, required roles, assurance level and 24-hour rule. Re-fetch business evidence during consumption. The Story 2.14 owner supplies its NFR2 completion adapter. The Product and Test owners define the readiness decision. Both stories retain their current tracker status during this change.

| Input | Expected outcome |
| --- | --- |
| Four verified runs, matching SDK, required successful jobs and cases, verified fresh-backend receipts, valid approval and completed seal | Issue one G-TENANT decision identifying both repositories, their revisions and the verified artifact |
| Wrong repository, head, attempt, workflow, package cohort, SDK gitlink or required case | Refuse the decision |
| Missing, expired, modified or incomplete receipt, failed persistence/readback or missing attestation or seal | Refuse the decision and report the failed check |
| G-OQ8 request at its existing availability entry point | Continue to require fresh OQ8 verification |

</frozen-after-approval>

## Code Map

- `tools/phase_4_transition.py` binds the request, current commit, approvals and seal. Its GitHub client reads evidence from EventStore and Tenants. `tools/phase_4_tenant_gate.py` verifies the four business runs and their archived evidence.
- `tools/phase_4_gate_decision.py` and `tools/phase-4-transition.schema.json` define the decision contract. The dedicated gate workflow enables G-TENANT, and the OQ8 availability workflow uses the CLI's OQ8-only default.
- `_bmad-output/implementation-artifacts/phase-4-gate-risk-matrix.json` defines the 75 subject paths, four hosted lanes, required cases and owner roles. The Story 2.14 spec identifies the qualified SDK, Tenants revision, selected Builds revision, package cohort, artifact ID and digest.
- Tenants' `.github/workflows/source-reference.yml` produces `tenants-source-backend.json` and `tenants-source-catalog-result.json`. Its production checks and the Story 2.14 handoff define the fields and their expected relationships.

## Tasks & Acceptance

- [x] Extend the transition contract and add a fixed G-TENANT adapter under `tools/`. Verify EventStore CI and Integration, and Tenants source-reference and package CI, against the expected repositories, run attempts, revisions, workflow digests, authenticated jobs and required test outcomes. Check both receipt bodies, including their common producer, fresh backend, readback, audit outcomes and zero remaining leases. Bind the adapter and evidence identities to the approval and seal.
- [x] Extend the gate decision consumer and its closed report. Preserve the OQ8-only scope at the OQ8 entry point. Require a fresh authenticated evaluation for each decision.
- [x] Exercise positive and refusal paths in the transition and gate-decision suites. Verify both Story 2.14 completion targets continue to refuse while the owner adapter is missing.
- Given a complete qualification on the approved subjects, when the dedicated workflow consumes the matching sealed run, then the decision reports the verified subject and computed assurance level.
- Given any changed subject, missing proof or revoked qualification, when the same decision is attempted, then it refuses. A previously saved decision supplies no evidence.

## Implementation Notes

At intake, the qualification record named EventStore `2ec21f631a2e292fba8c5537fe665ab275ed1081` and Tenants `50f9a4acefccab31a5023b091997bf5b251f87b8`. Five of 75 gate-bound files differed on the newly pulled EventStore main, including both EventStore workflows. The approved decision requires fresh runs for that source.

The historical source-run artifact is `tenants-source-catalog-owner-profile` (ID `14707106934`). Its source-run reference and hash are recorded below.

## Verification

Run the complete Phase 4 transition and gate-decision suites and report the live matrix separately. Check wrong-subject and missing-attestation cases. Record the local and authenticated results with their exact source revisions.


### Implementation verification, 22 November 2026

The local implementation was tested on top of EventStore `6214575ca07e3bd5212d32c045c7fc32e711617d`. Four focused transition tests and the dedicated workflow decision test passed. The workflow test evaluated and consumed a sealed synthetic four-run qualification, then refused after the Tenants source attempt changed. It also exercised the OQ8 entry point, missing seal and saved-decision replay. The transition tests covered missing attestation, wrong revision, job, attempt, package, artifact and theory arguments, along with failed backend, readback and lease checks. The JSON Schema validator accepted the resulting request, candidate and sealed report and rejected extra properties and a cross-gate substitution.

Before job-level checkout and upload verification was added, the adapter passed a read-only replay of the four historical first attempts on EventStore `2ec21f631a2e292fba8c5537fe665ab275ed1081` and Tenants `50f9a4acefccab31a5023b091997bf5b251f87b8`. GitHub run, workflow, job, check, commit and artifact records and seven downloaded archives supplied the evidence. The source receipts and the Release package manifests agreed on EventStore 5.4.0. The manifests identified McpCli 3.0.0. Tenants selected Builds `055d7df5b49669d5b705ce163b0b2e187ecb9a50`. The adapter verified the source receipt archive's ID `14707106934` and SHA-256 `c7284f92b20466dc56001309ac51709c3065a1bf51b3a6e8add5f1a531b11046`. Applying these run pins to the synced EventStore revision returned `RUN_INVALID`.

The live matrix on the local checkout returned exit 1. G-TENANT reported `SEAL_MISSING`, `ATTESTATION_MISSING` and `ACHIEVED_BELOW_REQUIRED`. Both Story 2.14 completion targets returned exit 1 with `ADAPTER_UNAVAILABLE` for NFR2. A current decision requires new qualification and registered-human approval on its bound subjects. The dedicated workflow accepts the optional `PHASE4_TENANTS_READ_TOKEN` secret for cross-repository read access to Tenants Actions evidence.


### Job provenance verification after review

Seven focused transition tests and two gate-decision tests passed on changes based on `6214575ca07e3bd5212d32c045c7fc32e711617d`. The revised adapter accepted the Release assembly and case records in 10 historical TRXs. The authenticated EventStore Contracts, build-and-test and published-compatibility logs confirmed the expected checkout and pinned artifact uploads.

The historical Tenants qualification now refuses with `SOURCE_MISMATCH`. The owner-profile, Projection provenance, Published catalog HTTP and Aspire job logs show checkout `fbc30e4f04ea6080fe8a20a6224d8ecc7447044a`. The PR run metadata identifies `50f9a4acefccab31a5023b091997bf5b251f87b8`. A qualifying PR attempt must establish its original target through the attempt’s own PR association or a successful runner read of `GITHUB_BASE_REF` and must check out the exact claimed source in each credited job. A present-day PR lookup cannot supply the original association.

### Final regression results

All 52 tests discovered from `tools/tests/test_phase_4_transition.py` passed across two isolated unittest processes. All 18 tests in `tools/tests/test_phase_4_gate_decision.py` passed. The adjacent checks passed all 147 risk-matrix fixtures and 32 story-completion tests. Three independent reviewers reported 23 findings. The implementation and tests address all 23.

The live matrix returned exit 1 on the local checkout. Five standard controls passed and all 12 high-risk gates reported insufficient assurance. On synced EventStore `2ca76828bf1b9e666b1ed309da4a96f7252290b2`, the transition CLI rejected the historical four-run request with `RUN_INVALID`, achieved level `none` and an empty seal. The parent tracker remains `in-progress`.

## Spec Change Log

The review established a difference between GitHub’s PR head and the actual tested checkout, and between run-level artifact metadata and job-level upload provenance. The owner-approved exact-source decision requires verifying both at the job boundary. The pre-review archive parser result covers its original checks only.

## Review Triage Log

| Finding | Verdict | Evidence and disposition |
| --- | --- | --- |
| Blind 1, checkout revision | High | The Tenants Projection provenance, Published catalog HTTP and Aspire job logs all show checkout `fbc30e4f04ea6080fe8a20a6224d8ecc7447044a`. Run metadata reports `50f9a4acefccab31a5023b091997bf5b251f87b8`. Require the executed revision. |
| Blind 2, PR target | High | The run returned an empty PR list. A subsequent commit-to-PR lookup yields the PR's current target. Require historical trigger provenance where the two can differ. |
| Blind 3, artifact producer | High | Jobs overlap within a run. The authenticated upload step records the artifact name, ID and size. Bind the decision to that job record. |
| Blind 4, rerun archives | Medium | Multiple attempts share the run artifact listing. Select the exact pinned ID and verify its job and attempt. |
| Blind 5, compiled assembly | High | Archived TRXs identify the assembly and Release path in both storage and codeBase. Check these fields for credited rows. |
| Blind 6, REST coverage | High | The real REST report has nine cases. A class count alone can hide a missing mandatory read or refusal case. Require their identities. |
| Blind 7, theory coverage | High | The Admin platform-list test has two distinct required inputs. Check the actual inputs for required theory outcomes. |
| Blind 8, runtime receipt provenance | Medium | The runtime JSON does not independently name the fresh backend. The pinned source workflow writes the two paths on one hosted job and uploads them together. Require proof of that producing job, its qualification steps and its exact archive. |
| Blind 9, later attempt | High | Business validation spans multiple downloads. Recheck the four attempts after verifying all evidence. |
| Blind 10, timestamp diagnostics | Low | An invalid calendar value can reach datetime parsing. Return the relevant evidence refusal. |
| Blind 11, mislabeled failure | Medium | The dedicated CLI labeled a known tenant request with invalid coordinates as OQ8. Preserve its gate identity in the diagnostic. |
| Blind 12, coupled fixture | Medium | The fixture derives test coverage and jobs from the adapter tables. Add independent named controls for the signed-requester case and producer steps. |
| Edge 1, PR checkout | High | Hosted checkout logs establish the revision mismatch described in Blind 1. |
| Edge 2, changing attempt | High | The initial attempt lookup cannot detect a later retry while verifying another lane. Exercise late supersession. |
| Edge 3, retained rerun artifact | Medium | Matching a name across all attempts can discard a uniquely pinned current archive. |
| Edge 4, overlapping jobs | High | A creation time can match more than one job. Verify the original upload identity. |
| Edge 5, missing theory cases | High | The required behavior includes specific permission and denial branches. Exercise a substituted input with the same passing count. |
| Edge 6, XML encoding | Medium | An unsupported encoding can raise LookupError before a structured diagnostic is written. Handle it at the TRX boundary. |
| Edge 7, gate diagnostic | Medium | A known tenant request must retain its gate and scope on invalid input. |
| Verification 1, repository credentials | Medium | Earlier fixtures used the same credential for both repositories. Check distinct credentials at their respective HTTP boundaries. |
| Verification 2, workload-gateway case | High | Removing the signed-requester method from a verifier-derived fixture also removes it from its expected inventory. Add an independently named refusal. |
| Verification 3, downloaded bytes | High | The listing and approved pins can remain identical while downloaded bytes differ. Test a same-length archive change. |
| Verification 4, invalid coordinates | Medium | The real dedicated CLI returned exit 2 with the OQ8 identity for invalid tenant seal coordinates. Check the emitted tenant report. |


## Intake evidence

GitHub's read-only API reported successful first attempts for the recorded EventStore [CI](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/44487369142) and [Integration](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/44487368442) runs, and for the recorded Tenants [source](https://github.com/Hexalith/Hexalith.Tenants/actions/runs/44903471996) and [package](https://github.com/Hexalith/Hexalith.Tenants/actions/runs/44903472422) runs. The Tenants source artifact metadata matched ID `14707106934`, size 2,804 bytes and SHA-256 `c7284f92b20466dc56001309ac51709c3065a1bf51b3a6e8add5f1a531b11046`. The GitHub connector retrieved the archive. An independent SHA-256 check matched the API digest. Both JSON receipts identify SDK 5.4.0 at the recorded producer revision. The backend receipt binds Builds `055d7df5b49669d5b705ce163b0b2e187ecb9a50`. The runtime receipt lists four hosts, 24 operations, seven REST reads, successful tenant persistence, distinct audit-owner readback, public-system refusal and zero outstanding leases.

The newer EventStore CI failed its folded-snapshot compatibility, checkpointed package and build-and-test jobs. Both Story 2.14 completion dry runs returned `ADAPTER_UNAVAILABLE` for NFR2. [EventStore CI on the synced revision](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/45002034760)

### spec-9-2-transition-refusal-fixtures.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-9-2-transition-refusal-fixtures.md

<frozen-after-approval reason="20 November sprint amendment to Story 9.2">

## Intent

Exercise three independent gate requests through the Phase 4 evaluator. An unbound business gate and the deferred runtime parity gate must each return `GATE_UNBOUND`. A request missing the tenant gate's declared subjects must return `SUBJECT_MISMATCH`. Observe whether the evaluator starts a command in each case and exercise the observer against the real OQ8 positive control. Run the complete transition suite and the live matrix separately.

</frozen-after-approval>

## Implementation Notes

The three cases run the real CLI with the production matrix and synthetic GitHub responses. The tenant request includes a valid tenant subject and omits other required paths. The OQ8 positive case observes the validator and fixture scripts in separate subprocess launches.

The live matrix command `python3 -B tools/validate-phase-4-gate-risk-matrix.py _bmad-output/implementation-artifacts/phase-4-gate-risk-matrix.json` exited 1 at the baseline. Five standard controls passed. All twelve high-risk gates had achieved assurance of none. G-TENANT reported a missing seal, missing attestation and assurance below the required level.

The pre-edit isolated Aspire run built the AppHost. The CLI could not create its connection directory at the read-only path `/home/agent/.aspire` and exited 2. The resource query returned no running AppHost. These fixtures exercise the Python transition CLI and its subprocess boundary.

All 45 tests discovered from `tools/tests/test_phase_4_transition.py` passed in two isolated `python3 -B -m unittest -v` workers (23 and 22 tests). In a disposable test checkout, adding a harmless Python subprocess immediately before the normal G-APPEND refusal made the new refusal test fail. The observer recorded that exact command.

`python3 -B -m unittest discover -s tools/tests -p test_phase_4_gate_risk_matrix.py` passed 147/147. Two gate-decision CLI controls also passed.

## Review Triage Log

- Medium, fixed observer reinstallation truncating the command log. A nested Python process that installed the fixture again preserved its parent's launch record.
- Medium, fixed the positive control accepting a script filename in an unrelated argument. It checks both script positions on separate isolated Python invocations. The focused real OQ8 consumption test passed.
- Medium, removed environment-based observer activation. Only the four opted-in fixture interpreters install the observer in their temporary startup file. Running the positive test with a pre-existing caller log preserved its bytes.

### spec-9-2-readiness-decision.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-9-2-readiness-decision.md

<frozen-after-approval reason="Product and Test owner approval of readiness scope">

## Intent

Define the first sealable readiness request and the subsequent authenticated decision required by PRD §11.4. Use the existing dedicated workflow to evaluate the candidate and authenticate the completed attempt. A Product owner can record readiness only after the same approved baseline passes every mandatory gate.

## Boundaries & Constraints

The request binds one clean, approved baseline and exact head, the matrix and owner registry, the readiness workflow and verifier, and the command, subject, evidence, result and applicable approval identities for each of the 15 prerequisites:

G-BASELINE, G-OQ8, G-TENANT, G-STATUS-ID, G-APPEND, G-CLAUSE, G-NFR8, G-COMPAT, G-AUTH-HOSTS, G-RUNTIME-PARITY, G-PUBLICATION-AUTH, G-CONSUMER, G-NFR18, G-NFR-OWNERSHIP and G-MVP-COVERAGE.

Evaluation verifies those inputs and the bound owner approval under the registry level and 24-hour rule. Consumption authenticates the completed successful evaluation and verifies the same inputs again. Compute G-HIGH-RISK from the assurance records, including the sealed readiness attempt, before recording G-READINESS from the 16 predecessor results. Then derive READY from all 17 passing rows at the lowest achieved assurance across the applicable high-risk inputs. The candidate request and seal contain the prerequisite identities and do not depend on the downstream READY record.

On 22 November the user selected staged delivery. Exercise the full decision sequence with synthetic fixtures. Enable live acceptance only through fixed, authenticated owner-provided evidence bindings for all 15 gates. An unimplemented binding returns Reject. Gate owners retain their business validators, including the 9.3 baseline and 9.5 coverage controls. Story 2.14 retains its NFR2 completion adapter. Real missing, unavailable, conflicting, stale or failed evidence yields Reject. Product and Test scope approval is distinct from the registered Product owner's authenticated attestation on an actual decision.

| Scenario | Expected outcome |
| --- | --- |
| Exact approved inputs and authenticated completed attempt | G-HIGH-RISK, G-READINESS and READY are derived in order for the same source set |
| Omitted or duplicated prerequisite, changed subject, lost approval or unavailable evidence | Reject, with the blocking input identified |
| Wrong attempt, unsuccessful run or candidate output alone | Reject at authenticated consumption |

</frozen-after-approval>

## Code Map

- `_bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md` §11.4 and OR1 define the ordered decision and the evidence requirements per gate.
- `tools/phase_4_transition.py` provides `Control.evaluate`, `Control.consume` and pinned predecessor reruns. Before this slice its readiness branch returned `BUSINESS_PREREQUISITE_MISSING`.
- `tools/phase-4-transition.schema.json` defines the closed request and result formats. `.github/workflows/phase-4-readiness.yml` already dispatches evaluate and consume with read-only permissions.
- `tools/validate-phase-4-gate-risk-matrix.py` provides the gate inventory and downstream minimum rules. The offline matrix result provides structural diagnostics.

## Tasks & Acceptance

- [x] Extend `tools/phase-4-transition.schema.json` and `tools/phase_4_transition.py` with a readiness-specific evidence contract and verifier. Resolve each gate through its owning validator and authenticate its required evidence.
- [x] Connect the readiness consume path to the ordered G-HIGH-RISK, G-READINESS and READY decision and return a content-bound decision with per-gate refusals.
- [x] Extend `tools/tests/test_phase_4_transition.py` with a positive control and refusal fixtures for incomplete inventory, source drift, stale evidence, missing approval and failed seal.
- Given a failed readiness input, when evaluating or consuming the request, then the decision identifies the blocked input and preserves Reject.

## Implementation Notes

The dedicated readiness workflow now accepts a request for one clean source tree and 15 named prerequisites. The OQ8 and Tenant consumers authenticate their evidence. Each of the other 13 prerequisites returns a named refusal until its owner supplies a verifier. Consumption checks the completed attempt, reruns the evidence checks and emits the three ordered records. Candidate evaluation supplies no final decision.

On the pre-edit Aspire baseline, the AppHost built and startup exited 2 because the CLI could not write `/home/agent/.aspire`. The resource query reported no running AppHost. The readiness controls run through the Python transition CLI.

## Spec Change Log

## Review Triage Log

| Review finding | Verdict and evidence |
| --- | --- |
| Blind 1 · Aggregate approval identity | High. The aggregate used role names even though the independent roster distinguishes humans by numeric ID. Verify independence against the aggregate author. |
| Blind 2 · Downstream assurance label | Medium. The READY inventory check accepted an unknown declared level. Apply the matrix's downstream validation to the stored declarations before deriving a new decision. |
| Blind 3 · Owner evidence changes during consumption | High. An early owner's attempt or approval could change while later owners were being checked. Recheck mutable references before issuing the decision. |
| Blind 4 · Empty dispatch coordinates | Medium. Argument parsing exited before the workflow could write its Reject report. Exercise empty and nonnumeric inputs at the CLI. |
| Blind 5 · Duplicate nested field | Medium. JSON decoding discarded the parent gate for a duplicate field. Preserve gate attribution in the refusal. |
| Blind 6 · Baseline tree lookup | Medium. The default diagnostic assigned a failed tree lookup to G-READINESS. Associate it with G-BASELINE. |
| Blind 7 · Gate key versus embedded identity | Medium. The result schema validated the inventory key and the nested gate independently. Require them to match. |
| Blind 8 · Assurance on a successful report | Medium. The result schema admitted a READY report with an achieved or downstream level of none. Require achieved assurance on this path. |
| Blind 9 · Two enrolled owner verifiers together | Medium. The full-sequence fixture substituted all owner results. Exercise the two enrolled consumers under the same readiness request. |
| Blind 10 · Implementation account | Low. The Code Map described the pre-implementation refusal in present tense. The Implementation Notes record the two enrolled and 13 deferred bindings. |
| Edge 1 · Thirteen unavailable owner bindings | False as a defect. The staged delivery decision explicitly requires these gates to refuse until an owner provides qualifying evidence. |
| Edge 2 · Artifact-only standard control | Medium. The initial request required a run coordinate even for an artifact approval. The implemented contract supports paired null coordinates for standard controls and checks the exact identity digests. |
| Edge 3 · Other downstream records | Medium. Checking only READY could overlook another malformed downstream record. Apply the matrix validator to every declared record. |
| Edge 4 · Missing seal coordinates | Medium. The workflow supplies empty strings to the CLI when coordinates are omitted. The structured refusal must survive argument conversion. |
| Edge 5 · Superseded owner attempt | High. A later rerun could supersede an earlier gate's qualification during consumption. Confirm current attempt IDs before issuing. |
| Edge 6 · Result under wrong gate key | Medium. The result schema could accept a nested gate ID different from its inventory key. Bind the values in the schema. |
| Verification 1 · OQ8 evidence identity | Medium. The original hosted-job test checked success and missing jobs, but did not assert that replacing a successful job alters the evidence digest and invalidates the prior claim. |
| Verification 2 · Readiness attempt changes during consumption | Medium. A static wrong-attempt fixture passed even without the final current-attempt check. Exercise a rerun between the two lookups. |
| Verification 3 · Gate-specific sealed mismatch | Medium. Existing mutations failed before candidate comparison. Change only one sealed gate record and require a refusal naming that gate. |
| Verification 4 · Dispatch diagnostics | Medium. An invocation with empty seal coordinates exited 2 and omitted the JSON report. Assert the machine-readable Reject on the normal dispatch arguments. |

## Verification

Baseline on `10c716a4fa885a0c2a30574373e44944788560c8`: 147 risk-matrix, 18 gate-decision and 32 story-completion fixtures passed. The live matrix exited 1. Five structural standard controls passed and all 12 high-risk gates lacked achieved assurance.

The reviewed implementation passed 260 local tests on changes based on the recorded source revision:

| Local command or suite | Result |
| --- | --- |
| `python3 -B -m unittest discover -s tools/tests -p test_phase_4_transition.py` | All 62 discovered cases passed in isolated workers, including the 10 readiness cases |
| `python3 -B -m unittest discover -s tools/tests -p test_phase_4_gate_decision.py` | 18 passed |
| `python3 -B -m unittest discover -s tools/tests -p test_phase_4_gate_risk_matrix.py` | 147 passed |
| `python3 -B -m unittest discover -s tools/tests -p test_phase_4_story_completion.py` | 32 passed |
| `python3 -B tools/tests/check_phase_4_readiness_schema.py` | 1 passed, including positive and negative Draft 2020-12 checks |

The combined fixture ran the actual OQ8 and Tenant consumers against synthetic platform responses and supplied synthetic owner results for the remaining 13 gates. It exercised authenticated consumption and late changes to run attempts and comments. The live matrix command, `python3 -B tools/validate-phase-4-gate-risk-matrix.py _bmad-output/implementation-artifacts/phase-4-gate-risk-matrix.json`, exited 1. Five standard controls passed. All 12 high-risk rows reported achieved assurance of none. G-READINESS reported missing seal and attestation. Parent Story 9.2 remains in progress.
