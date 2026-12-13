# Deferred Work

### DW-1: Follow-up review still recommended for 1-7-domainservice-packaging-and-guardrails after the review budget was exhausted
origin: review-budget-followup
source_spec: `spec-1-7-domainservice-packaging-and-guardrails.md`
severity: low
reason: Review budget (3 cycles) was exhausted with the story finalized (status: done, verify green) while the review pass kept recommending an independent follow-up. The work was committed by bmad-loop run 20260707-071516-abab; this entry preserves the lingering follow-up recommendation for a deliberate later review.
status: accepted 2026-07-07 (correct-course, sprint-change-proposal-2026-07-07-story-1-7-followup-review-disposition)
resolution: A terminating follow-up review pass was run per the Epic 1 retro action item. Deliverable green — `DomainModuleAuthoringGuardrailTests` 25/25, `ReleasePackageManifestTests` 8/8. All remaining findings are the regex-scan-completeness/soundness class already captured by the two substantive Story 1.7 deferred entries above (broad DAPR/host-wiring ban; cross-file/computed canonical route resolution). A fifth regex patch would re-arm the non-converging loop and fail the retro completion criterion ("no open follow-up-review-only item for Story 1.7"). Future closure of the finding class = a scoped Roslyn/convention-level guardrail story, not another follow-up review. `spec-1-7` `followup_review_recommended` cleared to false.

### DW-2: Follow-up review still recommended for 2-2-rest-api-generator-discovery-and-controller-emission after the review budget was exhausted
origin: review-budget-followup
source_spec: `spec-2-2-rest-api-generator-discovery-and-controller-emission.md`
severity: low
reason: Review budget (3 cycles) was exhausted with the story finalized (status: done, verify green) while the review pass kept recommending an independent follow-up. The work was committed by bmad-loop run 20260707-112402-3779; this entry preserves the lingering follow-up recommendation for a deliberate later review.
status: accepted (deliberate acceptance 2026-07-07)
disposition: Correct-Course deliberate acceptance — no further blocking review required. Reviews converged to 0 HIGH; all substantive residuals are separately tracked (generated command request-size limit, command-rejection extension forwarding, status Location policy, query ArgumentException sanitization) under the REST generator hardening and command-status Location action items (owner: Winston). Evidence: `dotnet test tests/Hexalith.EventStore.RestApi.Generators.Tests/` → 108/108 passed on 2026-07-07 at HEAD fc0f1de8. See `sprint-change-proposal-2026-07-07-followup-review-disposition-2-2-2-3.md`.

### DW-3: Follow-up review still recommended for 2-3-sample-external-api-host-proof after the review budget was exhausted
origin: review-budget-followup
source_spec: `spec-2-3-sample-external-api-host-proof.md`
severity: low
reason: Review budget (3 cycles) was exhausted with the story finalized (status: done, verify green) while the review pass kept recommending an independent follow-up. The work was committed by bmad-loop run 20260707-112402-3779; this entry preserves the lingering follow-up recommendation for a deliberate later review.
status: accepted (deliberate acceptance 2026-07-07)
disposition: Correct-Course deliberate acceptance — no further blocking review required. Reviews converged to 0 HIGH; the substantive residuals (status Location dependency, Sample DAPR app-id header append-vs-replace) are separately tracked under the command-status Location policy (owner: Winston) and outbound DAPR routing-header policy (owner: Amelia) action items. Evidence: `dotnet test tests/Hexalith.EventStore.Sample.Tests/` → 115/115 passed on 2026-07-07 at HEAD fc0f1de8. See `sprint-change-proposal-2026-07-07-followup-review-disposition-2-2-2-3.md`.

### DW-4: Follow-up review still recommended for 3-4-aspire-security-resource-naming after the damping cap was spent

status: done 2026-09-06
origin: review-budget-followup
source_spec: `spec-3-4-aspire-security-resource-naming.md`
archived: 2026-09-18

### DW-5: Follow-up review still recommended for 3-6-manifest-driven-release-packaging after the damping cap was spent

status: done 2026-09-06
origin: review-budget-followup
source_spec: `spec-3-6-manifest-driven-release-packaging.md`
archived: 2026-09-18

### DW-6: The final owner-record limitation-ID comparison is asymmetric across the WORM boundary. Block 15's `validate_final_owner_record` dedupes the record's IDs with `LC_ALL=C sort -u` before diffing them against the expected set, while block 16's `validate_committed_owner_record` uses a plain `LC_ALL=C sort` and separately asserts uniqueness in jq (`length == (map(.id) | unique | length)`). A final approval record carrying a duplicate limitation ID therefore passes approval validation and only fails during A/B/C verification.

origin: migrated from legacy ledger ("Deferred from: Story 1.20 pre-gate paired-contract audit (2026-07-25)"), 2026-08-30
location: n/a
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md` summary: The final owner-record limitation-ID comparison is asymmetric across the WORM boundary. Block 15's `validate_final_owner_record` dedupes the record's IDs with `LC_ALL=C sort -u` before diffing them against the expected set, while block 16's `validate_committed_owner_record` uses a plain `LC_ALL=C sort` and separately asserts uniqueness in jq (`length == (map(.id) | unique | length)`). A final approval record carrying a duplicate limitation ID therefore passes approval validation and only fails during A/B/C verification. evidence: Block 15 `diff -u "$EXPECTED_LIMITATION_IDS" <(jq -er '.limitations[].id' "$record" | LC_ALL=C sort -u)` versus block 16 `diff -u "$A_EXPECTED_LIMITATION_IDS" <(jq -er '.limitations[].id' "$record" | LC_ALL=C sort)`. Block 15 also derives its expected set from the generated approval subject while block 16 compares against a hard-coded literal list; the two were verified equal on 2026-07-25 at 9 capability IDs and 32 limitation IDs with no duplicates, so the asymmetry cannot fire against the current packet literal. severity: low status: accepted (deliberate acceptance 2026-07-25) — not fixed during the Story 1.20 closure run because the defect is unreachable with the committed approval-subject literal, and every packet edit forces a new candidate SHA and a complete ~50-minute Phase-1 re-gate. Fix by making block 15 use the same plain `sort` plus an explicit jq uniqueness assertion, so a duplicate ID is rejected before the irreversible WORM upload rather than after it. Fold into the next packet change rather than spending a dedicated cycle.
status: open

### DW-7: The reusable release workflow silently produces a green run that publishes nothing when `main` advances between release dispatch and the `Semantic Release` step. `actions/checkout` pins the dispatched `github.sha`; semantic-release then does its own `git fetch`, sees the live `origin/main` is ahead, prints `ℹ The local branch main is behind the remote one, therefore a new version won't be published.`, and exits 0. The operator sees a successful Release run and reasonably assumes a release was cut. Harden `domain-release.yml` to fail loudly (or emit an unmissable error annotation + non-success outcome) when the checked-out release SHA is no longer the live `main` tip at semantic-release time, instead of a silent no-op green.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: release-skip race diagnosis (2026-07-21, run 29799288142)"), 2026-08-30
archived: 2026-09-18

### DW-8: Add a guardrail test asserting the `postgres:18.4` tag in `.github/workflows/integration.yml`'s "Pull PostgreSQL container image" step matches `Oq8PostgresqlFixture.PostgresImage`, so the two literals cannot silently drift.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: live-sidecar PostgreSQL image pull CI fix (2026-07-20)"), 2026-08-30
archived: 2026-09-18

### DW-9: Add a `docker` ecosystem entry to `.github/dependabot.yml` so `postgres:18.4` bumps get automated PRs like the existing `nuget`/`npm`/`github-actions` ecosystems.

origin: migrated from legacy ledger ("Deferred from: live-sidecar PostgreSQL image pull CI fix (2026-07-20)"), 2026-08-30
location: github/dependabot.yml
reason: source_spec: `_bmad-output/implementation-artifacts/spec-gh-29738838856-fix-ci-cd.md` summary: Add a `docker` ecosystem entry to `.github/dependabot.yml` so `postgres:18.4` bumps get automated PRs like the existing `nuget`/`npm`/`github-actions` ecosystems. evidence: Blind-hunter review of the CI fix -- Dependabot currently cannot see or bump the Postgres image tag in either the workflow or the fixture, so the sync in the item above would otherwise be 100% manual forever.
status: open

### DW-10: Pin the live-sidecar PostgreSQL image by digest (`postgres@sha256:...`) instead of the mutable `18.4` tag, with a documented rotation process.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: live-sidecar PostgreSQL image pull CI fix (2026-07-20)"), 2026-08-30
archived: 2026-09-18

### DW-11: Cache the pulled `postgres:18.4` image (or layer) across `integration.yml` runs instead of re-pulling on every push/PR to `main`.

origin: migrated from legacy ledger ("Deferred from: live-sidecar PostgreSQL image pull CI fix (2026-07-20)"), 2026-08-30
location: integration.yml
reason: source_spec: `_bmad-output/implementation-artifacts/spec-gh-29738838856-fix-ci-cd.md` summary: Cache the pulled `postgres:18.4` image (or layer) across `integration.yml` runs instead of re-pulling on every push/PR to `main`. evidence: Blind-hunter review of the CI fix -- the image rarely changes but is currently re-pulled in full on every job run with no `actions/cache` or registry mirror.
status: open

### DW-12: Evaluate replacing `Oq8PostgresqlFixture`'s manual `docker run`/`docker image inspect` orchestration with GitHub Actions' native `services:` container support (or an equivalent declarative approach), which would pull, health-check, and manage the Postgres container without a hand-rolled prerequisite check.

origin: migrated from legacy ledger ("Deferred from: live-sidecar PostgreSQL image pull CI fix (2026-07-20)"), 2026-08-30
location: Oq8PostgresqlFixture
reason: source_spec: `_bmad-output/implementation-artifacts/spec-gh-29738838856-fix-ci-cd.md` summary: Evaluate replacing `Oq8PostgresqlFixture`'s manual `docker run`/`docker image inspect` orchestration with GitHub Actions' native `services:` container support (or an equivalent declarative approach), which would pull, health-check, and manage the Postgres container without a hand-rolled prerequisite check. evidence: Blind-hunter review of the CI fix -- this fix patches the one workflow that currently exercises the fixture; the next new workflow, self-hosted runner, or Tier-3 job that reuses `Oq8PostgresqlFixture` will hit the identical "no such image" failure unless the fixture's own contract is revisited.
status: done 2026-11-24
resolution: Document the GitHub job-service tradeoff and retain the fixture-owned PostgreSQL lifecycle for local and hosted isolation, container-identity assertions, and cleanup on initialization failure. The existing runtime qualifier passed against the pinned disposable PostgreSQL container.

### DW-13: Generalize the reusable publication preflight's hard-coded EventStore package count of exactly 14 so other callers can supply their own immutable expected inventory size without weakening EventStore's manifest contract.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: immutable manual release hardening (2026-07-20)"), 2026-08-30
archived: 2026-09-18

### DW-14: Give each container mapping its own frozen repository identity and phase evidence when multiple container mappings share one release invocation.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: immutable manual release hardening (2026-07-20)"), 2026-08-30
archived: 2026-09-18

### DW-15: Close the non-atomic gap between the final Zot tag-absence proof and the subsequent registry write.

origin: migrated from legacy ledger ("Deferred from: immutable manual release hardening (2026-07-20)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-simplify-release-architecture.md` summary: Close the non-atomic gap between the final Zot tag-absence proof and the subsequent registry write. evidence: The final read-only `HEAD` check fails closed on collisions and ambiguous responses, but another writer can still create the tag after absence is observed and before .NET SDK publication begins; Zot absence and write are not atomic.
status: open

### DW-16: Make a safe-denial route registration's `Domain`/`QueryType` casing mismatch against real wire values operator-visible (today only the registered-route list itself is logged, not whether any entry actually matches a query type that ever occurs).

origin: migrated from legacy ledger ("Existing deferred work"), 2026-08-30
location: QueryType
reason: source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p2-dual-principal-query-envelope-safe-denial.md` summary: Make a safe-denial route registration's `Domain`/`QueryType` casing mismatch against real wire values operator-visible (today only the registered-route list itself is logged, not whether any entry actually matches a query type that ever occurs). evidence: Round-2 blind-hunter review of 6.1-P2 -- ordinal case-sensitive route matching means a typo'd-casing registration silently gets no safe-denial protection, same failure mode the round-1 startup-logging fix targeted, but closing it needs a canonical registry of valid domain/queryType pairs to cross-check against, which doesn't exist anywhere in this codebase today -- out of proportion for a patch-level fix.
status: done 2026-11-24
resolution: Warn once per configured route when a successful query uses different casing and has no exact opt-in. Preserve ordinal policy matching and exclude already registered exact spellings. Cover domain and query-type mismatches, deduplication, exact routes and unchanged responses.
decision: 2026-08-31 Implement verified change — Implement the concrete change described by DW-16, add focused regression coverage, and update any directly affected contract or operator documentation.

### DW-17: Add an end-to-end test tying `DualPrincipalClaimsHelper`'s claim-type assumptions (`azp`/`act`/`scope`/`aud`/`client_id`, dependent on `MapInboundClaims=false`) to the real `JwtBearerHandler`/Keycloak token-issuance pipeline, not just hand-constructed `ClaimsPrincipal` unit tests.

origin: migrated from legacy ledger ("Existing deferred work"), 2026-08-30
location: tests/Hexalith.EventStore.IntegrationTests/Security/KeycloakE2ESecurityTests.cs
reason: source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p2-dual-principal-query-envelope-safe-denial.md` summary: Add an end-to-end test tying `DualPrincipalClaimsHelper`'s claim-type assumptions (`azp`/`act`/`scope`/`aud`/`client_id`, dependent on `MapInboundClaims=false`) to the real `JwtBearerHandler`/Keycloak token-issuance pipeline, not just hand-constructed `ClaimsPrincipal` unit tests. evidence: Round-2 blind-hunter review of 6.1-P2 -- this story is the first time these claim types become authorization-relevant (previously only `sub` mattered); nothing today would catch a regression if `MapInboundClaims` were flipped or a future middleware renamed these claim types. Belongs in the existing Keycloak E2E integration-test tier (`tests/Hexalith.EventStore.IntegrationTests/Security/KeycloakE2ESecurityTests.cs`), a heavier lift than this patch round's unit-level fixes.
status: done 2026-11-25
resolution: Use a run-private Keycloak issuer and the production JwtBearer configuration to verify direct and delegated claim shapes reach query identity extraction. The delegation claims are supplied by private fixture mappers.

### DW-18: Close the timing side-channel for the safe-denial adapter (Forbidden vs. genuine not-found currently have different latency profiles -- actor-activation-then-403 vs. actor-lookup-failure -- with no constant-time/padding normalization).

origin: migrated from legacy ledger ("Existing deferred work"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p2-dual-principal-query-envelope-safe-denial.md` summary: Close the timing side-channel for the safe-denial adapter (Forbidden vs. genuine not-found currently have different latency profiles -- actor-activation-then-403 vs. actor-lookup-failure -- with no constant-time/padding normalization). evidence: Blind-hunter review of 6.1-P2 found no timing normalization despite the story's original AC naming "timing-observable behavior" indistinguishability; full closure requires platform-level work (DAPR actor activation, network jitter) beyond what a query-router decorator controls, so the AC was narrowed to shape/status indistinguishability only and this was split out as separate future hardening.
status: open
decision: 2026-09-06 Keep deferred
decision: 2026-09-06 Keep deferred
decision: 2026-09-01 Keep deferred

### DW-19: Expose an authoritative persisted global-position/watermark to projections and `QueryCursorScope`, consumed by Hexalith.Projects Story 6.1-P2's watermark-replay/restart requirement.

status: done 2026-08-31
origin: migrated from legacy ledger ("Existing deferred work"), 2026-08-30
archived: 2026-09-18

### DW-20: Epic D retrospective follow-through requires a dedicated REST generator hardening story or backlog item. Scope it from the D5/D7 deferred items below rather than scattering generator diagnostics into unrelated security, correctness, or UI stories. Minimum scope: unsupported contract-shape diagnostics, duplicate command JSON-name diagnostics, invalid `RestQueryBinding` source diagnostics, empty constant binding diagnostics, route-template constraint behavior, case-insensitive route/JSON-name matching, referenced-contract incrementality, and generated external API error-semantics coverage.

status: done 2026-09-06
origin: migrated from legacy ledger ("Existing deferred work"), 2026-08-30
archived: 2026-09-18

### DW-21: Query freshness/projection metadata needed a platform-owned gateway contract before UI or generated REST stories could treat stale/current state or projection version as production-backed evidence. RESOLVED 2026-07-11 by Story 2.8 / AD-15 for EventStore route provenance, route-aware ETags, and fail-safe consumers. Genuine persisted-age evidence remains the separate D6 handoff; the Tenants producer cleanup remains Story 4.7.

status: done 2026-07-11
origin: migrated from legacy ledger ("Existing deferred work"), 2026-08-30
archived: 2026-09-18

### DW-22: Generated API proof stories need a reusable DAPR/Aspire smoke preflight that reports placement/scheduler availability, generated API endpoint URLs, DAPR sidecar state, and support-safe failure details before accepting a live-smoke blocker. → tracked as Story 3.8 (Epic 3, companion to 3.1); re-homed from TEST-1.1 on 2026-07-07. RESOLVED 2026-07-07 by Story 3.8 — `scripts/generated-api-smoke-preflight.sh`; AC10 live-topology gate met (generated API endpoints, DAPR sidecar readiness, placement/scheduler readiness, support-safe failure details).

status: done 2026-07-07
origin: migrated from legacy ledger ("Existing deferred work"), 2026-08-30
archived: 2026-09-18

### DW-23: Packaging governance tests hard-code external dependency patch versions. Consider a lower-maintenance guard that still proves central version pins and emitted package metadata stay aligned, so routine published package bumps do not require brittle test-only edits.

status: done 2026-09-06
origin: migrated from legacy ledger ("Existing deferred work"), 2026-08-30
archived: 2026-09-18

### DW-24: Handler-backed query routes need explicit provenance so the gateway can decide whether projection ETags are valid for the response.

status: done 2026-08-31
origin: migrated from legacy ledger ("Existing deferred work"), 2026-08-30
archived: 2026-09-18

### DW-25: The EventStore platform portion of AD-15 is owned and implemented by Story 2.8: additive provenance contract, authoritative router stamping, route-first conditional evaluation, projection-only freshness/ETag evidence, and fail-safe client/generated REST behavior.

status: done 2026-08-31
origin: migrated from legacy ledger ("Route-provenance contract reconciliation (updated 2026-07-11)"), 2026-08-30
archived: 2026-09-18

### DW-26: The 2026-07-05 gateway-contract prerequisite is superseded for metadata propagation by AD-14 + Stories 1.2/1.3/2.2, and for EventStore route provenance enforcement by AD-15 + Story 2.8.

status: done 2026-08-31
origin: migrated from legacy ledger ("Route-provenance contract reconciliation (updated 2026-07-11)"), 2026-08-30
archived: 2026-09-18

### DW-27: Story 4.7 is now Tenants-only follow-up.

status: done 2026-09-06
origin: migrated from legacy ledger ("Route-provenance contract reconciliation (updated 2026-07-11)"), 2026-08-30
archived: 2026-09-18

### DW-28: The D6 read-model-freshness handoff remains a separate deferred platform item (persisted projection-age metadata). Until a route sources genuine freshness it is `HandlerComputed`/`Unknown` under AD-15 and consumers render `unknown`.

origin: migrated from legacy ledger ("Route-provenance contract reconciliation (updated 2026-07-11)"), 2026-08-30
location: HandlerComputed
reason: The **D6 read-model-freshness handoff** remains a separate deferred platform item (persisted projection-age metadata). Until a route sources genuine freshness it is `HandlerComputed`/`Unknown` under AD-15 and consumers render `unknown`.
status: open

### DW-29: Malformed projection payload throws inside `CounterStatusResult.ParseCountFromPayload` (`Convert.FromBase64String` / `JsonDocument.Parse` / `GetInt32`) instead of failing safe. Pre-existing behavior carried over from the deleted `CounterQueryService`; becomes invisible once the refresh-error patch lands.

origin: migrated from legacy ledger ("Deferred from: code review of D-5-proof-sample-blazorui-queries (2026-07-02)"), 2026-08-30
location: CounterStatusResult.ParseCountFromPayload
reason: Malformed projection payload throws inside `CounterStatusResult.ParseCountFromPayload` (`Convert.FromBase64String` / `JsonDocument.Parse` / `GetInt32`) instead of failing safe. Pre-existing behavior carried over from the deleted `CounterQueryService`; becomes invisible once the refresh-error patch lands.
status: done 2026-11-24
resolution: Validate object and base64 projection payloads without leaking contents or throwing on bad data. Keep the previous value and validator, show a bounded error, and avoid treating the invalid response as a fresh history entry. Cover direct, encoded and malformed payloads, including invalid Unicode.

### DW-30: Concurrent/re-entrant refresh has no in-flight guard, and the in-flight `GetAsync` is never cancelled on component disposal (leading to a possible post-dispose `StateHasChanged`). `GetAsync` already exposes an unused `CancellationToken`. Demo-UI hardening across the four Counter components; `SilentReloadPattern` partially mitigates via debounce.

origin: migrated from legacy ledger ("Deferred from: code review of D-5-proof-sample-blazorui-queries (2026-07-02)"), 2026-08-30
location: GetAsync
reason: Concurrent/re-entrant refresh has no in-flight guard, and the in-flight `GetAsync` is never cancelled on component disposal (leading to a possible post-dispose `StateHasChanged`). `GetAsync` already exposes an unused `CancellationToken`. Demo-UI hardening across the four Counter components; `SilentReloadPattern` partially mitigates via debounce.
status: done 2026-11-24
resolution: Serialize refreshes, keep the newest pending request, pass the component lifetime into gateway reads, and suppress post-disposal work in all four components. Keep SignalR registration interactive and preserve silent debounce and the notification retry action. Verify coalescing and cancellation in focused tests.

### DW-31: REST generator silently drops a `record struct` contract carrying `[RestRoute]` (the `TypeKind != Class` check returns null) with no HESREST diagnostic — inconsistent with every other unsupported-shape path, which reports a diagnostic. Add a diagnostic or explicitly support the shape.

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: code review of D-5-proof-sample-blazorui-queries (2026-07-02)"), 2026-08-30
archived: 2026-09-18

### DW-32: Referenced-message discovery (`RestApiMessageParser.ParseReferenced`) is driven off `CompilationProvider` and emits a reference-equality `ImmutableArray`, so it re-runs the referenced-assembly walk on every compilation and weakens IDE incrementality. Consistent with the generator's pre-existing CompilationProvider usage; perf-only. Consider an equatable model/comparer if editor responsiveness regresses.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: code review of D-5-proof-sample-blazorui-queries (2026-07-02)"), 2026-08-30
archived: 2026-09-18

### DW-33: Blazor components treat "no projection yet" only as HTTP 404; a gateway `Success==false` semantic failure surfaces as `EventStoreGatewayException.StatusCode == 200` and falls through to the generic catch. Matches the old code's 404-only behavior, so no regression, but the empty-state contract could be made explicit.

origin: migrated from legacy ledger ("Deferred from: code review of D-5-proof-sample-blazorui-queries (2026-07-02)"), 2026-08-30
location: n/a
reason: Blazor components treat "no projection yet" only as HTTP 404; a gateway `Success==false` semantic failure surfaces as `EventStoreGatewayException.StatusCode == 200` and falls through to the generic catch. Matches the old code's 404-only behavior, so no regression, but the empty-state contract could be made explicit.
status: done 2026-11-24
resolution: Name the empty-state contract in `CounterQueryFailure`: only a 404 carrying `query_projection_missing` renders the empty counter in the four components, any other 404 is an error, and a gateway semantic failure (status 200, `Query semantic failure`) is shown as a failed query with its correlation ID. Verify the classification and messages in focused tests.

### DW-34: AC8 scope hygiene: the generator command-route mapping (`TryFindUnmappedCommandRouteParameter`) was changed and a command diagnostic test added inside a query-only story (defensible as generator enablement), and the broader D5 branch/working-tree carries CI/CD, `tools/release-*`, `.releaserc.json`, and submodule-pointer changes that belong to D7/D8. Split those out of the D5 change set.

origin: migrated from legacy ledger ("Deferred from: code review of D-5-proof-sample-blazorui-queries (2026-07-02)"), 2026-08-30
location: tools/release-*
reason: AC8 scope hygiene: the generator command-route mapping (`TryFindUnmappedCommandRouteParameter`) was changed and a command diagnostic test added inside a query-only story (defensible as generator enablement), and the broader D5 branch/working-tree carries CI/CD, `tools/release-*`, `.releaserc.json`, and submodule-pointer changes that belong to D7/D8. Split those out of the D5 change set.
status: open

### DW-35: `CounterHistoryGrid` inserts a history row on every refresh, including HTTP 304 (no change), producing duplicate rows. Deferred (user decision B3): intent is ambiguous — value-change log (skip 304s) vs. polling/ETag-activity log (current behavior is fine). Decide the grid's purpose before changing it.

origin: migrated from legacy ledger ("Deferred from: code review of D-5-proof-sample-blazorui-queries (2026-07-02)"), 2026-08-30
location: CounterHistoryGrid
reason: `CounterHistoryGrid` inserts a history row on every refresh, including HTTP 304 (no change), producing duplicate rows. Deferred (user decision B3): intent is ambiguous — value-change log (skip 304s) vs. polling/ETag-activity log (current behavior is fine). Decide the grid's purpose before changing it.
status: done 2026-11-25
resolution: Keep the original row on a confirmed 304 or repeated missing projection and add a row for a newly fetched projection. Test the cached validator, unchanged response, new response, and missing projection.

### DW-36: Command contracts with duplicate JSON property names are not diagnosed; the new duplicate JSON-name check only runs for queries, so generated command serialization/model-binding can still fail later. Deferred as command/generator hardening outside the D5 query proof.

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: code review of D-5-proof-sample-blazorui-queries (2026-07-03)"), 2026-08-30
archived: 2026-09-18

### DW-37: Referenced contracts that rely on convention routing rather than `[RestRoute]` are not discovered by `ParseReferenced`, even though source contracts without `[RestRoute]` still get default routes. Deferred as generator hardening outside the D5 query proof.

origin: migrated from legacy ledger ("Deferred from: code review of D-5-proof-sample-blazorui-queries (2026-07-03)"), 2026-08-30
location: RestRoute
reason: Referenced contracts that rely on convention routing rather than `[RestRoute]` are not discovered by `ParseReferenced`, even though source contracts without `[RestRoute]` still get default routes. Deferred as generator hardening outside the D5 query proof.
status: open

### DW-38: Query JSON names are deduplicated with `StringComparer.Ordinal`; names differing only by case can still bind ambiguously through query string/model-binding conventions. Deferred as generator hardening outside the D5 query proof.

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: code review of D-5-proof-sample-blazorui-queries (2026-07-03)"), 2026-08-30
archived: 2026-09-18

### DW-39: Route-template validator (`RestApiRouteTemplateParser.GetTemplateError`) false-rejects legitimate inline route constraints containing braces, e.g. `{id:regex(^\d{3}$)}`: `close` binds to the constraint's inner `}`, so the parameter text contains `{` and is rejected as "unescaped brace". Generator hardening; no D5 route uses constraints.

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: code review of D-5-proof-sample-blazorui-queries (2026-07-03, re-review)"), 2026-08-30
archived: 2026-09-18

### DW-40: `RestApiControllerEmitter.RouteParameterMatchesProperty` compares the C# Name with `OrdinalIgnoreCase` but the JsonName with `Ordinal`, while route binding is case-insensitive. A route token matching a property's JsonName only case-insensitively is not excluded from the emitted query payload → phantom / double-bound parameter. Generator hardening; not exercised by D5.

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: code review of D-5-proof-sample-blazorui-queries (2026-07-03, re-review)"), 2026-08-30
archived: 2026-09-18

### DW-41: Query-binding expression (`RestApiControllerEmitter.GetQueryBindingExpression`) silently falls back to aggregate `"index"` / empty entity when `AggregateSource`/`EntitySource` is neither `Constant` nor `Route` (malformed `[RestQueryBinding]` or a future enum member); the validator only guards the `"Route"`-missing case, so no HESREST diagnostic is emitted. Same silent-drop class the diagnostics work aims to close. Generator hardening; `[RestQueryBinding]` not used by D5.

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: code review of D-5-proof-sample-blazorui-queries (2026-07-03, re-review)"), 2026-08-30
archived: 2026-09-18

### DW-42: `[RestQueryBinding]` with `Constant` entity source and no supplied value produces a silent empty-string entity id (`binding.EntityValue ?? string.Empty` → `Literal("")`). Generator hardening; not used by D5.

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: code review of D-5-proof-sample-blazorui-queries (2026-07-03, re-review)"), 2026-08-30
archived: 2026-09-18

### DW-43: `CounterStatusResult.FromQueryResult` returns a fabricated `count 0` when the gateway reports `IsNotModified` but `cachedResult` is null. The four sample components avoid this (they pass a null ETag on first load), but the general-purpose `EventStoreProjectionQueryClient.GetAsync` accepts an arbitrary `If-None-Match` and has no guard. Demo-UI hardening.

origin: migrated from legacy ledger ("Deferred from: code review of D-5-proof-sample-blazorui-queries (2026-07-03, re-review)"), 2026-08-30
location: CounterStatusResult.FromQueryResult
reason: `CounterStatusResult.FromQueryResult` returns a fabricated `count 0` when the gateway reports `IsNotModified` but `cachedResult` is null. The four sample components avoid this (they pass a null ETag on first load), but the general-purpose `EventStoreProjectionQueryClient.GetAsync` accepts an arbitrary `If-None-Match` and has no guard. Demo-UI hardening.
status: done 2026-11-24
resolution: Accept a 304 only when it confirms the cached state's validator. Without a cache, over the empty state, or for another validator the response is unusable and no invented count or validator is kept; `FromQueryResult` returns the last valid state or `Empty`. Verify the four 304 paths in focused tests.

### DW-44: Empty (as opposed to absent) `DAPR_HTTP_PORT` yields the base address `http://localhost:` and `new Uri(...)` throws `UriFormatException` at startup with an opaque message, in both `Sample.Api` and `Sample.BlazorUI`. The `?? "3500"` fallback only guards null. Minor robustness.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of D-5-proof-sample-blazorui-queries (2026-07-03, re-review)"), 2026-08-30
archived: 2026-09-18

### DW-45: `InboundBearerForwardingHandler` forwards a multi-valued inbound `Authorization` header comma-joined (via the `StringValues`→`string` implicit conversion), producing a malformed bearer that is rejected opaquely by the gateway rather than up front. Adversarial/rare.

origin: migrated from legacy ledger ("Deferred from: code review of D-5-proof-sample-blazorui-queries (2026-07-03, re-review)"), 2026-08-30
location: InboundBearerForwardingHandler
reason: `InboundBearerForwardingHandler` forwards a multi-valued inbound `Authorization` header comma-joined (via the `StringValues`→`string` implicit conversion), producing a malformed bearer that is rejected opaquely by the gateway rather than up front. Adversarial/rare.
status: done 2026-11-24
resolution: Forward only a single non-blank inbound `Authorization` value; repeated, blank or absent headers forward no credential. Inbound JwtBearer validation already rejects a repeated header with 401 before a generated controller runs, so the handler can no longer emit a comma-joined bearer. Verify each case in focused tests.

### DW-46: HIGH — RESOLVED/SUPERSEDED. AD-14 added `QueryRouterResult.Metadata` and the carrier path; Story 2.8 / AD-15 now stamps route provenance, preserves genuine producer freshness/version evidence only for `ProjectionBacked`, and gates generated headers accordingly. D6 remains responsible for additional persisted-age production sources, while Story 4.7 retains only the Tenants `ProjectionVersion := ETag` producer cleanup.

status: done 2026-07-11
origin: migrated from legacy ledger ("Deferred from: code review of D-7-proof-tenants-ui-host-submodule (2026-07-04)"), 2026-08-30
archived: 2026-09-18

### DW-47: MEDIUM — Generator: `{tenantId}` route parameter is unvalidated under `RestTenantSource.System`. `IsTenantParameter` (`src/Hexalith.EventStore.RestApi.Generators/RestApiControllerEmitter.cs:1143`) is name-based and not gated on tenant source, so the tenant-named route segment is excluded from route/body mismatch checks and, under System source, is decorative — a URL/body tenant mismatch silently executes against the body tenant (still bearer-authorized, so no escalation). Recommend validating tenant-named route params against the body when tenant source ≠ Route.

status: done 2026-11-22
origin: migrated from legacy ledger ("Deferred from: code review of D-7-proof-tenants-ui-host-submodule (2026-07-04)"), 2026-08-30
archived: 2026-11-23

### DW-48: MEDIUM — External REST error-semantics coverage gap. The 2054-line `TenantsQueryControllerIntegrationTests` was replaced by a 296-line generated-controller test covering 401/request-shape/freshness/ETag-304 but not 403/RBAC, gateway-failure → problem-details, or invalid-cursor at the generated surface. Add once the transport-fault and 400-vs-500 patches land.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: code review of D-7-proof-tenants-ui-host-submodule (2026-07-04)"), 2026-08-30
archived: 2026-09-18

### DW-49: LOW — Generator silently falls back to aggregate `"index"` for invalid `[RestQueryBinding]` sources (None / out-of-range enum / empty Constant) with no HESREST diagnostic, and `RestApiQueryBindingDescriptor.GetHashCode` can NRE on a null constant value. Re-logged from the D5 review; now exercised by D7 `[RestQueryBinding]` usage so worth prioritizing.

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: code review of D-7-proof-tenants-ui-host-submodule (2026-07-04)"), 2026-08-30
archived: 2026-09-18

### DW-50: LOW — RESOLVED 2026-07-31 by Story 2.12. `Hexalith.Tenants.csproj` now gives Gateway and DomainService complementary source/package edges under the shared dependency-mode contract. The current graph cannot mix source Gateway with package DomainService. After the Tenants solution restore hit `MSB3202` on forbidden/uninitialized nested submodule projects, package-mode validation covered all 17 tracked Tenants projects individually with zero warnings or errors.

status: done 2026-07-31
origin: migrated from legacy ledger ("Deferred from: code review of D-7-proof-tenants-ui-host-submodule (2026-07-04)"), 2026-08-30
archived: 2026-09-18

### DW-51: LOW (supply-chain) — `PackageGovernanceTests` now require the local workflows to reference shared `Hexalith.Builds` reusable workflows by mutable `@main` (previously enforced full-SHA pinning). Deliberate org CI decision ("main for stability"), not D7 work. Whoever controls `Hexalith.Builds@main` controls this repo's release step (holds `NUGET_API_KEY`); pinning is delegated to the shared repo and unenforced here.

origin: migrated from legacy ledger ("Deferred from: code review of D-7-proof-tenants-ui-host-submodule (2026-07-04)"), 2026-08-30
location: PackageGovernanceTests
reason: LOW (supply-chain) — `PackageGovernanceTests` now require the local workflows to reference shared `Hexalith.Builds` reusable workflows by mutable `@main` (previously enforced full-SHA pinning). Deliberate org CI decision ("main for stability"), not D7 work. Whoever controls `Hexalith.Builds@main` controls this repo's release step (holds `NUGET_API_KEY`); pinning is delegated to the shared repo and unenforced here.
status: open

### DW-52: MEDIUM — `ListByCursorAsync` (`references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs:482-488`) lets a `StatusCode = 200` `EventStoreGatewayException` (null/JSON-`null`/shape-mismatch payload from the generic `SubmitQueryAsync<T>`) escape into the Blazor circuit — it catches only `IsUnauthorized` and `IsUnavailableOrInvalid` (`>= 400`), unlike the sibling methods' unfiltered catch-all. Undermines AC7 fail-closed. Pre-existing pattern carried through the migration (filters unchanged by D7); trivially patchable by mirroring the sibling catch-all. Low likelihood — needs a malformed 200 (projection/contract bug).

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of D-7-proof-tenants-ui-host-submodule (2026-07-04, re-review round 2)"), 2026-08-30
archived: 2026-09-18

### DW-53: LOW — Tenant-list path has no invalid-cursor recovery (`TenantQueryGateway.cs:485-487, 936`): `IsUnavailableOrInvalid` treats every `>= 400` alike, so a 400 invalid/expired list cursor surfaces as "gateway unavailable" instead of resetting to page 1 (as `GetTenantAuditAsync` does via `IsInvalidAuditCursor`). Low likelihood — list cursors are server-issued protected cursors.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of D-7-proof-tenants-ui-host-submodule (2026-07-04, re-review round 2)"), 2026-08-30
archived: 2026-09-18

### DW-54: (re-confirms existing D7 entry) LOW — empty `Constant` `[RestQueryBinding]` value emits an empty aggregate id with no HESREST diagnostic (`RestApiControllerEmitter.cs:376`). Same silent-drop class as the already-listed generator-diagnostic hardening item; the GetHashCode-NRE sub-claim was refuted (`GetString` never returns null).

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: code review of D-7-proof-tenants-ui-host-submodule (2026-07-04, re-review round 2)"), 2026-08-30
archived: 2026-09-18

### DW-55: (re-confirms existing D7 entry) — RESOLVED/SUPERSEDED by Story 2.8 / AD-15 for EventStore provenance enforcement and generated header gating; see the reconciled HIGH item above. D6 and the Tenants-only Story 4.7 producer cleanup remain separate.

status: done 2026-07-11
origin: migrated from legacy ledger ("Deferred from: code review of D-7-proof-tenants-ui-host-submodule (2026-07-04, re-review round 2)"), 2026-08-30
archived: 2026-09-18

### DW-56: MEDIUM (CI coverage) — `HotReloadTests` (`tests/Hexalith.EventStore.IntegrationTests/ContractTests/HotReloadTests.cs`) now owns and disposes an isolated Aspire fixture per test, contains three live tests, and successfully exercises DCP sample stop/start on this WSL2 host. The remaining pre-existing gap is CI execution: no PR/push workflow runs the Tier-3 `Hexalith.EventStore.IntegrationTests` project, so hot-reload readiness regressions can merge without exercising the real stop/restart path. The dedicated Aspire-in-CI follow-up in `sprint-change-proposal-2026-06-22-ci-release-retier.md` retains ownership.

origin: migrated from legacy ledger ("Deferred from: integration + E2E test-suite recovery (2026-07-06, spec-integration-e2e-test-recovery)"), 2026-08-30
location: tests/Hexalith.EventStore.IntegrationTests/ContractTests/HotReloadTests.cs
reason: MEDIUM (CI coverage) — `HotReloadTests` (`tests/Hexalith.EventStore.IntegrationTests/ContractTests/HotReloadTests.cs`) now owns and disposes an isolated Aspire fixture per test, contains three live tests, and successfully exercises DCP sample stop/start on this WSL2 host. The remaining pre-existing gap is CI execution: no PR/push workflow runs the Tier-3 `Hexalith.EventStore.IntegrationTests` project, so hot-reload readiness regressions can merge without exercising the real stop/restart path. The dedicated Aspire-in-CI follow-up in `sprint-change-proposal-2026-06-22-ci-release-retier.md` retains ownership.
status: open

### DW-57: LOW (test isolation) — Only `AggregateActor` type name is per-run randomized (`EventStore__Actors__AggregateActorTypeName`); `ProjectionActor`/`ETagActor`/`GlobalPositionActor` use fixed const type names (`QueryRouter.ProjectionActorTypeName`, `ETagActor.ETagActorTypeName`, `GlobalPositionActor.ActorTypeName`). On a shared, long-lived Dapr placement (e.g. a sibling repo's AppHost also built on EventStore), a stale/dead host for those fixed names makes actor invocations block ~60s (client `HttpClient.Timeout`) instead of resolving. Integration runs need either a dedicated placement per run or per-run randomization of those three actor type names. Root cause of the initial "projection queries hang 60s" symptom (compounded by the now-fixed `QueryResult` deserialization bug).

origin: migrated from legacy ledger ("Deferred from: integration + E2E test-suite recovery (2026-07-06, spec-integration-e2e-test-recovery)"), 2026-08-30
location: AggregateActor
reason: LOW (test isolation) — Only `AggregateActor` type name is per-run randomized (`EventStore__Actors__AggregateActorTypeName`); `ProjectionActor`/`ETagActor`/`GlobalPositionActor` use fixed const type names (`QueryRouter.ProjectionActorTypeName`, `ETagActor.ETagActorTypeName`, `GlobalPositionActor.ActorTypeName`). On a shared, long-lived Dapr placement (e.g. a sibling repo's AppHost also built on EventStore), a stale/dead host for those fixed names makes actor invocations block ~60s (client `HttpClient.Timeout`) instead of resolving. Integration runs need either a dedicated placement per run or per-run randomization of those three actor type names. Root cause of the initial "projection queries hang 60s" symptom (compounded by the now-fixed `QueryResult` deserialization bug).
status: open

### DW-58: The default full-replay projection path forwards generic paging but only enforces cursors, silently ignoring `Offset`/`PageSize` it cannot honor, and the caching actor keys on paging the default actor never applies — so distinct un-honorable offsets create identical duplicate cache entries and, past the 32-entry cap, evict other query types on the shared actor.

origin: migrated from legacy ledger ("Deferred from: follow-up review of spec-1-3-generic-read-models-and-query-cursors (2026-07-06)"), 2026-08-30
location: src/Hexalith.EventStore.Server/Actors/EventReplayProjectionActor.cs:90-92
reason: source_spec: `_bmad-output/implementation-artifacts/spec-1-3-generic-read-models-and-query-cursors.md` summary: The default full-replay projection path forwards generic paging but only enforces cursors, silently ignoring `Offset`/`PageSize` it cannot honor, and the caching actor keys on paging the default actor never applies — so distinct un-honorable offsets create identical duplicate cache entries and, past the 32-entry cap, evict other query types on the shared actor. evidence: `EventReplayProjectionActor.ExecuteQueryAsync` (`src/Hexalith.EventStore.Server/Actors/EventReplayProjectionActor.cs:90-92`) hard-fails a nonblank `Paging.Cursor` with the `invalid-cursor` sentinel (→ HTTP 400) but takes no action on `Paging.Offset`/`PageSize`; a validator-passing `paging={offset:50}` returns the entire unpaged singleton state with no signal offset was dropped. `CachingProjectionActor` (`Actors/CachingProjectionActor.cs:62-66,204-209`) folds `ComputePagingChecksum(envelope.Paging)` into `CacheEntryKey`, so each distinct ignored offset/pageSize occupies a separate identical entry and the `MaxCacheEntries=32` overflow guard's `_payloadCache.Clear()` then evicts unrelated cached query types on the same shared actor. Two independent reviewers converged on this paging-enforcement asymmetry; low severity (bounded per-actor, singleton state, cursor-only was the story's in-scope path), but a genuine platform-level consistency gap for offset paging against actors/handlers that do not honor it. Cursor-only forwarding to domain handlers/projections for downstream validation is by-design per the intent contract; this entry concerns only the un-honorable-offset asymmetry and its cache-fragmentation consequence.
status: done 2026-11-24
resolution: Report a non-zero offset on the default replay actor as `invalid-page`, the documented unsupported-paging contract, and key its cache only on paging that can change the outcome. Page-size variants share the unpaged entry, while cursor and offset requests never reach it. The hook is `private protected` and subclasses keep the default keying. Verify sharing, rejection after a cached success, subclass keying and default base keying in focused tests.

### DW-59: Domain-event processor message-level markers cannot make multiple independently side-effecting handlers atomic; a later handler failure may replay earlier successful handlers.

origin: migrated from legacy ledger ("Deferred from: review of spec-1-4-projection-and-domain-event-consumer-seams (2026-07-06)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-1-4-projection-and-domain-event-consumer-seams.md` summary: Domain-event processor message-level markers cannot make multiple independently side-effecting handlers atomic; a later handler failure may replay earlier successful handlers. evidence: `EventStoreDomainEventProcessor.DispatchAsync` invokes all registered `IEventStoreDomainEventHandler<TEvent>` handlers sequentially under one message marker. If handler A commits a side effect and handler B throws, the processor releases the message marker so DAPR can redeliver, and handler A can run again. Stronger guarantees need per-handler markers or a transactional/composite handler contract; this story documents handler idempotency and keeps the marker seam message-level.
status: open

### DW-60: A misconfigured (non-existent) `PayloadAggregateIdPropertyName` silently drops every consumed event as an aggregate mismatch, indistinguishable from a legitimate value mismatch and with no distinct diagnostic.

origin: migrated from legacy ledger ("Deferred from: follow-up review of spec-1-4-projection-and-domain-event-consumer-seams (2026-07-06, review pass 2)"), 2026-08-30
location: PayloadAggregateIdPropertyName
reason: source_spec: `_bmad-output/implementation-artifacts/spec-1-4-projection-and-domain-event-consumer-seams.md` summary: A misconfigured (non-existent) `PayloadAggregateIdPropertyName` silently drops every consumed event as an aggregate mismatch, indistinguishable from a legitimate value mismatch and with no distinct diagnostic. evidence: `EventStoreDomainEventProcessor.TryGetPayloadId` resolves the configured property via reflection; a name that is not a public instance property resolves to a cached null `PropertyInfo`, so `TryGetPayloadId` returns false for every payload. The caller (the `_payloadAggregateIdPropertyName is not null && (!TryGetPayloadId(...) || !string.Equals(...))` branch in `ProcessAsync`) then treats every event as `SkippedAggregateMismatch`, acknowledges it (HTTP 200), and logs only at Information — so a typo silently discards the entire subscription's traffic. The property-resolution feature pre-dates this story (this diff only re-keyed the reflection cache by (event type, property name)); the silent-drop-on-missing-property behavior was surfaced incidentally by the review, not introduced here. A fix would distinguish "property not resolvable on a resolved event type" (misconfiguration → fail fast at startup or emit a distinct warning) from a legitimate per-event value mismatch.
status: done 2026-11-24
resolution: Resolve the configured property once per event type and accept any readable public property that can hold a string. Warn at construction when no registered event type has the property, and once per CLR event type when a consumed type lacks it, with a distinct per-event skip message; the acknowledged skip stays for shared topics. Verify warnings, quiet value mismatches and non-string properties in focused tests. A `new`-hidden property is deferred as DW-546.

### DW-61: Query/projection-handler domain discovery for telemetry only recognizes handlers that carry `[EventStoreDomain]` or expose a public parameterless constructor; a DI-constructed handler with no attribute is silently dropped (its domain gets no diagnostics), and the parameterless path reflectively instantiates handler types at host-build time.

origin: migrated from legacy ledger ("Deferred from: follow-up review of spec-1-5-domain-module-hosting-observability (2026-07-06)"), 2026-08-30
location: src/Hexalith.EventStore.DomainService/EventStoreDomainServiceExtensions.cs:214-240
reason: source_spec: `_bmad-output/implementation-artifacts/spec-1-5-domain-module-hosting-observability.md` summary: Query/projection-handler domain discovery for telemetry only recognizes handlers that carry `[EventStoreDomain]` or expose a public parameterless constructor; a DI-constructed handler with no attribute is silently dropped (its domain gets no diagnostics), and the parameterless path reflectively instantiates handler types at host-build time. evidence: `GetHandlerDomainNames<THandler>` (`src/Hexalith.EventStore.DomainService/EventStoreDomainServiceExtensions.cs:214-240`) yields a domain name only when the handler type has `[EventStoreDomain]` or a public parameterless ctor it can `Activator.CreateInstance`; a handler with only a dependency-injecting ctor and no attribute hits `continue` and is skipped, so its domain never gets an `EventStoreDomainDiagnostics`/keyed service/OTel source — and `GetRequiredKeyedService<EventStoreDomainDiagnostics>(domain)` then throws for that domain's own code while its admission telemetry is silently absent. The parameterless path also executes the handler constructor at host-build time (aborts startup if it throws; leaks a throwaway if the handler is `IDisposable`), and the `handler switch { IDomainQueryHandler => ..., IDomainProjectionHandler => ... }` matches the query branch first, so a type implementing both handler interfaces with divergent domains never registers its projection domain. The spec's residual-risk note accepts the `[EventStoreDomain]` requirement for dependency-heavy handlers; a robust fix resolves domain names from DI-materialized handlers or a static metadata seam rather than reflective construction. Two independent reviewers converged; genuine but requires a design decision, hence deferred rather than auto-patched.
status: done 2026-11-25
resolution: Discover telemetry from EventStoreDomain attributes on registered handlers without constructing them, and warn at startup when a known handler type lacks the attribute. Update the sample, documentation, and discovery tests.

### DW-62: Health endpoints do not declare an explicit anonymous-access contract, so a future global fallback authorization policy could block DAPR app-health probes even when the probe targets `/alive`.

origin: migrated from legacy ledger ("Deferred from: follow-up review of spec-1-5-domain-module-hosting-observability (2026-07-06)"), 2026-08-30
location: /alive
reason: source_spec: `_bmad-output/implementation-artifacts/spec-1-6-sample-and-tenants-domain-centric-adoption-2.md` summary: Health endpoints do not declare an explicit anonymous-access contract, so a future global fallback authorization policy could block DAPR app-health probes even when the probe targets `/alive`. evidence: Story 1.6 follow-up switches the public Aspire domain-module sidecar app-health default from `/ready` to `/alive`, resolving the sidecar-dependent readiness feedback loop, but `MapDefaultEndpoints` still maps `/health`, `/alive`, and `/ready` without explicit `AllowAnonymous()` metadata. Current EventStore tests show unauthenticated health calls succeed under today's auth setup, but adding a global fallback policy later could make DAPR mark modules unhealthy unless health endpoint anonymity is made an intentional contract. resolution: Contract defined as architecture invariant AD-16 (health/liveness/readiness endpoints `/health`, `/alive`, `/ready` are explicitly `AllowAnonymous` + support-safe; any global fallback authorization policy lands in the same-or-earlier slice and is never weakened to reach probes) via `sprint-change-proposal-2026-07-07-health-endpoint-anonymous-access-contract.md`. Enforcement carried by Stories 5.3, 5.5, and 7.3 (AD-16 acceptance criteria + positive-probe/negative-protected-endpoint test). status: RESOLVED 2026-07-07 (correct-course).
status: open

### DW-63: A single `EventStoreDomainDiagnostics` instance is owned and disposed by the registry yet also returned from the keyed and single-domain DI factories, so the container double/triple-disposes it at teardown — harmless today only because `ActivitySource`/`Meter` disposal is idempotent.

origin: migrated from legacy ledger ("Deferred from: follow-up review of spec-1-5-domain-module-hosting-observability (2026-07-06)"), 2026-08-30
location: src/Hexalith.EventStore.DomainService/EventStoreDomainDiagnosticsRegistry.cs
reason: source_spec: `_bmad-output/implementation-artifacts/spec-1-5-domain-module-hosting-observability.md` summary: A single `EventStoreDomainDiagnostics` instance is owned and disposed by the registry yet also returned from the keyed and single-domain DI factories, so the container double/triple-disposes it at teardown — harmless today only because `ActivitySource`/`Meter` disposal is idempotent. evidence: `EventStoreDomainDiagnosticsRegistry` constructs each `EventStoreDomainDiagnostics` with `new` and disposes them in its own `Dispose()` (`src/Hexalith.EventStore.DomainService/EventStoreDomainDiagnosticsRegistry.cs`), while the keyed factory and the single-domain non-keyed factory (`src/Hexalith.EventStore.DomainService/EventStoreDomainTelemetryExtensions.cs`) both return the registry-owned instance. MS.DI tracks any `IDisposable` returned from a singleton factory and disposes it at container teardown, so the same instance is disposed by the registry plus once per resolved factory. It is benign today only because `ActivitySource.Dispose()`/`Meter.Dispose()` are idempotent and the type holds no other disposable state — an incidental guarantee, not a guarded one. Resolve by clarifying ownership: either the registry does not dispose instances it hands out through DI, or the factories return non-owned wrappers / the type gets an idempotent dispose guard. Both reviewers independently flagged this; low current severity.
status: done 2026-11-24
resolution: Keep the registry as the owner and make `EventStoreDomainDiagnostics.Dispose` explicitly idempotent, so the extra container disposals are guarded rather than incidental, and document the ownership on both types. Verify that provider teardown completes the instruments once.

### DW-64: Domain-module guardrails still cannot broadly ban all direct DAPR/host wiring while the initialized Tenants domain-service host carries transitional `AddDaprClient`, `UseCloudEvents`, controller, MediatR, and router composition.

origin: migrated from legacy ledger ("Deferred from: follow-up review of spec-1-5-domain-module-hosting-observability (2026-07-06)"), 2026-08-30
location: references/Hexalith.Tenants/src/Hexalith.Tenants/Program.cs
reason: source_spec: `_bmad-output/implementation-artifacts/spec-1-7-domainservice-packaging-and-guardrails.md` summary: Domain-module guardrails still cannot broadly ban all direct DAPR/host wiring while the initialized Tenants domain-service host carries transitional `AddDaprClient`, `UseCloudEvents`, controller, MediatR, and router composition. evidence: Story 1.7 strengthens the clean Sample reference and platform-owned state/cursor/telemetry/health/endpoint checks, but a broad scan for all DAPR/host wiring markers would fail current `references/Hexalith.Tenants/src/Hexalith.Tenants/Program.cs`. Enforce the broader rule after the remaining Tenants host composition has moved behind EventStore platform seams or has an explicit permanent exception.
status: open

### DW-65: Domain-module endpoint guardrails still rely on lightweight same-file route resolution and do not prove canonical route values passed through cross-file constants or variables.

origin: migrated from legacy ledger ("Deferred from: follow-up review of spec-1-5-domain-module-hosting-observability (2026-07-06)"), 2026-08-30
location: tests/Hexalith.EventStore.DomainService.Tests/DomainModuleAuthoringGuardrailTests.cs
reason: source_spec: `_bmad-output/implementation-artifacts/spec-1-7-domainservice-packaging-and-guardrails.md` summary: Domain-module endpoint guardrails still rely on lightweight same-file route resolution and do not prove canonical route values passed through cross-file constants or variables. evidence: The follow-up review hardened direct literal, same-file constant, repeated-constant, and simple `MapGroup` route detection in `tests/Hexalith.EventStore.DomainService.Tests/DomainModuleAuthoringGuardrailTests.cs`, but a domain module could still hide `/process`, `/replay-state`, `/query`, `/project`, or `/admin/operational-index-metadata` behind a route value imported from another type or computed variable. Closing this completely needs a Roslyn-level syntax/semantic guardrail or an explicit convention that forbids indirect canonical endpoint route values in scanned domain roots. The same "lightweight scan cannot be complete or sound on arbitrary C#" class also covers the receiver-agnostic state-access soundness gap surfaced by the 2026-07-07 correct-course review: `ContainsInvocationOnCallResult` (`DomainModuleAuthoringGuardrailTests.cs:806-820`) matches `).<marker>(` on any call result with generic state-method names (`GetStateAsync`/`SaveStateAsync`/`SetStateAsync`/`ClearCacheAsync`), a potential false-positive on unrelated domain method chains. Both directions (false-negative indirection and false-positive over-match) are closed only by a Roslyn/convention-level guardrail, not further regex refinement — see accepted entry DW-1.
status: open

### DW-66: `RestQueryBindingAttribute` runtime construction permits `EntitySource = None` with a non-null entity value even though the generator rejects that shape.

status: done 2026-11-10
origin: migrated from legacy ledger ("Deferred from: follow-up review of spec-1-5-domain-module-hosting-observability (2026-07-06)"), 2026-08-30
archived: 2026-11-23

### DW-67: `RestQueryBindingAttribute` preserves padded route/constant binding values that can fail generator route-parameter lookup later.

status: done 2026-11-10
origin: migrated from legacy ledger ("Deferred from: follow-up review of spec-1-5-domain-module-hosting-observability (2026-07-06)"), 2026-08-30
archived: 2026-11-23

### DW-68: Undefined `RestTenantSource` values can flow through the generator as non-standard tenant-source text.

status: done 2026-11-10
origin: migrated from legacy ledger ("Deferred from: follow-up review of spec-1-5-domain-module-hosting-observability (2026-07-06)"), 2026-08-30
archived: 2026-11-23

### DW-69: Generated command endpoints do not emit the canonical 1 MiB request-body limit used by platform gateway command and query controllers.

status: done 2026-11-10
origin: migrated from legacy ledger ("Deferred from: follow-up review of spec-1-5-domain-module-hosting-observability (2026-07-06)"), 2026-08-30
archived: 2026-11-23

### DW-70: Generated command problem mapping drops safe domain-rejection extensions such as `rejectionType` and `correctiveAction`.

status: done 2026-11-22
origin: migrated from legacy ledger ("Deferred from: follow-up review of spec-1-5-domain-module-hosting-observability (2026-07-06)"), 2026-08-30
archived: 2026-11-23

### DW-71: Generated command success responses hard-code `/api/v1/commands/status/{id}` as a relative status `Location`.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: follow-up review of spec-1-5-domain-module-hosting-observability (2026-07-06)"), 2026-08-30
archived: 2026-09-18

### DW-72: Generated query actions map caught `ArgumentException` messages directly into client-facing ProblemDetails.

status: done 2026-11-10
origin: migrated from legacy ledger ("Deferred from: follow-up review of spec-1-5-domain-module-hosting-observability (2026-07-06)"), 2026-08-30
archived: 2026-11-23

### DW-73: Generated Sample API command success responses expose the generator's relative `/api/v1/commands/status/{id}` status location even though the external API host does not itself map that status route.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: follow-up review of spec-1-5-domain-module-hosting-observability (2026-07-06)"), 2026-08-30
archived: 2026-09-18

### DW-74: Sample DAPR app-id handlers append `dapr-app-id` and `dapr-api-token` headers without replacing preexisting values.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: follow-up review of spec-1-5-domain-module-hosting-observability (2026-07-06)"), 2026-08-30
archived: 2026-09-18

### DW-75: Raw SignalR hub leave calls do not validate projection type or tenant id before building and removing malformed group names.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: follow-up review of spec-1-5-domain-module-hosting-observability (2026-07-06)"), 2026-08-30
archived: 2026-09-18

### DW-76: `projectionType`/`tenantId` have no length bound and no control-character/newline rejection on either the SignalR join or leave path — only `scope` is capped (`MaxGroupScopeLength = 64`) and only colons + whitespace-only are rejected.

origin: migrated from legacy ledger ("Deferred from: code review of sprint-change-proposal-2026-07-07-signalr-hub-leave-validation (2026-07-07)"), 2026-08-30
location: "order\nlist"
reason: source_spec: `_bmad-output/planning-artifacts/sprint-change-proposal-2026-07-07-signalr-hub-leave-validation.md` reviewed_commit: `a9fff8d7` (fix(signalr): validate projectionType/tenantId on hub leave path — committed to main by the concurrent bmad-loop mid-review; reviewed content byte-identical). summary: `projectionType`/`tenantId` have no length bound and no control-character/newline rejection on either the SignalR join or leave path — only `scope` is capped (`MaxGroupScopeLength = 64`) and only colons + whitespace-only are rejected. evidence: `ProjectionChangedHub.JoinGroupCoreAsync` (`:85-90`) and the mirrored `LeaveGroupCoreAsync` (`:161-170`, added by this change) validate null/blank + colon only. An oversized or control-char value (e.g. `new string('a', 100000)`, `"order\nlist"`, a NUL segment) passes both guards, is built into a group name by `BuildGroupName`, reaches `Groups.AddToGroupAsync`/`RemoveFromGroupAsync`, and is emitted to the Debug structured logs `ClientJoinedGroup`/`ClientLeftGroup` (`Log` EventIds 1080/1081). Impact is low — on leave it is a harmless idempotent no-op and the log is Debug-level structured (field capture, not string interpolation, so no log-record forgery); on join the unbounded key is retained in the static `_connectionGroups` set. This change is faithfully symmetric with the already-shipped join guards, so the gap is pre-existing and lives on both paths. disposition: defer to a scoped follow-up that hardens BOTH join and leave together (do not single-path patch). When it lands, also (a) decide the null/blank client-error contract — both paths currently throw `ArgumentException` (generic SignalR client error) rather than the descriptive `HubException` used for colon violations; and (b) add symmetric `LeaveGroupScoped` tenant-id-colon + null/blank tests to match the raw `LeaveGroup` coverage.
status: done 2026-11-24
resolution: Validate join and leave group segments in one helper. Blank segments and every violation are descriptive `HubException`s, projection types are capped at 100 characters and reject control and format characters, tenant ids keep the canonical tenant contract, and scopes keep their colon and 64-character rules. The SDK client applies the projection-type and tenant bounds at subscribe time and treats the new rejections as permanent, so reconnect repair cannot loop. Add symmetric join, leave, scoped-leave, snapshot and client tests.

### DW-77: Guardrail evadable by a non-`*Dapr*`-named handler or a non-literal setter.

origin: migrated from legacy ledger ("Deferred from: code review of 2-7-outbound-dapr-routing-header-ownership (2026-07-10)"), 2026-08-30
location: n/a
reason: **Guardrail evadable by a non-`*Dapr*`-named handler or a non-literal setter.** The reflection guards (`SampleApiStructuralTests.SampleHostAssemblies_DeclareNoLocalDaprRoutingHandler`, `DaprRoutingHeaderOwnershipTests.AdminUiAssembly_DeclaresNoLocalDaprRoutingHandler`) key on `type.Name.Contains("Dapr")`, and the source scan (`DaprRoutingHeaderOwnershipGuardTests`, `:526`) matches only the literal `TryAddWithoutValidation("dapr-app-id"|"dapr-api-token")`. A future host handler named e.g. `SidecarHandler` that sets the header via `Headers.Add(...)`, a `const` name, `DefaultRequestHeaders`, or mixed casing (`"Dapr-App-Id"`) escapes both layers. Catches the realistic regression (a verbatim copy of the deleted `DaprAppIdHandler`) but not the full AD-18 surface. **Disposition:** do NOT extend the regex (standing regex-guardrail disposition — regex follow-ups don't converge); fold into a future scoped Roslyn/convention guardrail story.
status: open

### DW-78: Guard `hostRoots` is a hardcoded 3-entry list

origin: migrated from legacy ledger ("Deferred from: code review of 2-7-outbound-dapr-routing-header-ownership (2026-07-10)"), 2026-08-30
location: DaprRoutingHeaderOwnershipGuardTests.cs:543
reason: **Guard `hostRoots` is a hardcoded 3-entry list** (`DaprRoutingHeaderOwnershipGuardTests.cs:543`). A new host directory is scanned only by the repo-wide literal-`TryAddWithoutValidation` `setterFiles` backstop, so a new host using a non-literal setter slips the per-host loop. Same Roslyn-guardrail consolidation.
status: open

### DW-79: Source-scan enumerates `*.cs` only

origin: migrated from legacy ledger ("Deferred from: code review of 2-7-outbound-dapr-routing-header-ownership (2026-07-10)"), 2026-08-30
location: *.cs
reason: **Source-scan enumerates `*.cs` only** (`DaprRoutingHeaderOwnershipGuardTests.cs:551`), missing DAPR-header sets inside `.razor` `@code` blocks. Theoretical — routing handlers are not authored in razor markup.
status: open

### DW-80: Guard-test robustness (`DaprRoutingHeaderOwnershipGuardTests.cs:599`; `SampleApiStructuralTests.cs:33`). `RepositoryRoot()` throws `DirectoryNotFoundException` (rather than skipping) when the test binary runs detached from the source tree; the reflection guards call `Assembly.GetTypes()` without catching `ReflectionTypeLoadException`. Low likelihood; minor robustness.

origin: migrated from legacy ledger ("Deferred from: code review of 2-7-outbound-dapr-routing-header-ownership (2026-07-10)"), 2026-08-30
location: DaprRoutingHeaderOwnershipGuardTests.cs:599
reason: **Guard-test robustness** (`DaprRoutingHeaderOwnershipGuardTests.cs:599`; `SampleApiStructuralTests.cs:33`). `RepositoryRoot()` throws `DirectoryNotFoundException` (rather than skipping) when the test binary runs detached from the source tree; the reflection guards call `Assembly.GetTypes()` without catching `ReflectionTypeLoadException`. Low likelihood; minor robustness.
status: open

### DW-81: Public `AddEventStoreDaprServiceInvocation` does not format-validate `appId`

status: done 2026-11-14
origin: migrated from legacy ledger ("Deferred from: code review of 2-7-outbound-dapr-routing-header-ownership (2026-07-10)"), 2026-08-30
archived: 2026-11-23

### DW-82: `apiToken` whitespace handling inconsistent with `appId`

origin: migrated from legacy ledger ("Deferred from: code review of 2-7-outbound-dapr-routing-header-ownership (2026-07-10)"), 2026-08-30
location: DaprServiceInvocationHandler.cs:16
reason: **`apiToken` whitespace handling inconsistent with `appId`** (`DaprServiceInvocationHandler.cs:16`). `apiToken is { Length: > 0 }` forwards a whitespace-only token (`" "`) as authoritative, whereas `appId` is `ThrowIfNullOrWhiteSpace`-guarded. Matches the deleted handlers' `!string.IsNullOrEmpty` behavior (no regression); operator error fails fast at the sidecar. Optional consistency nit.
status: done 2026-11-25
resolution: Treat null, empty and whitespace-only tokens as absent while keeping replacement of request-supplied headers. Verify fixed and per-send credentials.

### DW-83: No production code calls `IProjectionStateEraser` — only the DI registration in `ServiceCollectionExtensions.cs:56`. The end-to-end read-model/checkpoint drift fix is unreachable from any wired in-tree path; it depends on a future Admin/GDPR-1 erasure trigger. Deferred as expected — the caller is exactly what the governing-contract decision (see Story 1.9 Review Findings) resolves. Do not add a caller in isolation before that decision.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of 1-9-read-model-and-projection-checkpoint-erasure (2026-07-11)"), 2026-08-30
archived: 2026-09-18

### DW-84: Complete the in-progress Story 1.9 erasure refactor so the Server and Server.Tests projects compile again.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: review of spec-gh-29184319584-fix-live-sidecar-ci (2026-07-12)"), 2026-08-30
archived: 2026-09-18

### DW-85: Preserve or explicitly version the released erasure API surface being removed by Story 1.9.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: review of spec-gh-29184319584-fix-live-sidecar-ci (2026-07-12)"), 2026-08-30
archived: 2026-09-18

### DW-86: Make Story 1.9 erasure capability DI fail closed for custom stores and checkpoint trackers.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: review of spec-gh-29184319584-fix-live-sidecar-ci (2026-07-12)"), 2026-08-30
archived: 2026-09-18

### DW-87: Wire and verify Story 1.9 projection slot discovery and canonical read-model address ownership end to end.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: review of spec-gh-29184319584-fix-live-sidecar-ci (2026-07-12)"), 2026-08-30
archived: 2026-09-18

### DW-88: Finish the Story 1.9 persisted erasure coordinator and lifecycle/admin boundary before exposing partial seams.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: review of spec-gh-29184319584-fix-live-sidecar-ci (2026-07-12)"), 2026-08-30
archived: 2026-09-18

### DW-89: Make in-memory read-model writes atomic with batch accessor ETag compare-and-set operations.

origin: migrated from legacy ledger ("Deferred from: review of spec-gh-29184319584-fix-live-sidecar-ci (2026-07-12)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-gh-29184319584-fix-live-sidecar-ci.md` summary: Make in-memory read-model writes atomic with batch accessor ETag compare-and-set operations. evidence: Pre-existing `SaveAsync`, `TrySaveAsync`, `TryEraseAsync`, and `SeedRaw` paths do not share the batch accessor's `_gate`, so a true concurrent write can occur between the fake accessor's ETag check and assignment and be overwritten while conditional success is reported.
status: done 2026-11-25
resolution: Use the batch accessor lock for every in-memory write or erase and keep serialization outside the conditional write section. Verify that both batch profiles commit during serialization and the stale write cannot overwrite them.

### DW-90: Add committed-state tests for new fail-closed / drain-identity paths (distinct messageId≠correlationId drain, Expired-outcome actor commit, SubmitCommandHandler identity guards).

origin: migrated from legacy ledger ("Deferred from: code review of 4-2-resume-and-idempotency-integrity (2026-07-12)"), 2026-08-30
location: AggregateActor.cs:173-176
reason: source_spec: `_bmad-output/implementation-artifacts/4-2-resume-and-idempotency-integrity.md` summary: Add committed-state tests for new fail-closed / drain-identity paths (distinct messageId≠correlationId drain, Expired-outcome actor commit, SubmitCommandHandler identity guards). evidence: Message-keyed drain handoff + advisory-status identity is only exercised where messageId ≡ correlationId; the actor commit of a staged Expired idempotency mutation (AggregateActor.cs:173-176) is undriven; SubmitCommandHandler fail-closed guards (SubmitCommandHandler.cs:65-71,117-124) are untested.
status: done 2026-11-25
resolution: Cover preservation of expired message-primary and legacy records after actor recreation and assert that submit identity guards preserve status, archive, and index state. The existing recovery test proves distinct message and correlation identities against committed state.

### DW-91: Cover AdminTraceQueryController correlation-index resolution/ambiguity path and accept the advisory-index not-found degradation.

origin: migrated from legacy ledger ("Deferred from: code review of 4-2-resume-and-idempotency-integrity (2026-07-12)"), 2026-08-30
location: AdminTraceQueryController.cs:59-78
reason: source_spec: `_bmad-output/implementation-artifacts/4-2-resume-and-idempotency-integrity.md` summary: Cover AdminTraceQueryController correlation-index resolution/ambiguity path and accept the advisory-index not-found degradation. evidence: The resolve→ambiguity-409→message-primary-read branch (AdminTraceQueryController.cs:59-78) is unexercised because Dw3TestUtilities.cs:185 builds the controller with a null index; not-found-when-index-missing is inherent to an advisory index queried by correlationId (state scan forbidden).
status: done 2026-11-25
resolution: Exercise message-primary trace resolution, ambiguity before status or stream lookup, and the Unknown result when a command has no advisory mapping or stream context.

### DW-92: Bound the correlation-index overflow marker so a hot shared correlationId is not permanently ambiguous.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: code review of 4-2-resume-and-idempotency-integrity (2026-07-12)"), 2026-08-30
archived: 2026-09-18

### DW-93: (Story 4.4) Prevent domain re-execution when a Recoverable (stored-but-unpublished) idempotency record expires after the retention window.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of 4-2-resume-and-idempotency-integrity (2026-07-12)"), 2026-08-30
archived: 2026-09-18

### DW-94: Correct the drain activity message-id telemetry tag for legacy correlation-keyed drain records.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of 4-2-resume-and-idempotency-integrity (2026-07-12)"), 2026-08-30
archived: 2026-09-18

### DW-95: Retained legacy aggregate-wide checkpoint feeds the empty-stream drift branch (`ProjectionUpdateOrchestrator.cs:129`). An erased/recreated identity that had a legacy checkpoint and later reads an empty stream logs spurious `CheckpointDriftDetected` (diagnostic noise only — no mutation, no suppressed delivery). Direct consequence of the human-approved Option A retained-legacy-key relaxation; revisit if diagnostic noise is a problem or if a bounded legacy-key cleanup is added.

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: code review of story-1.9 (2026-07-13)"), 2026-08-30
archived: 2026-09-18

### DW-96: `ProjectionUpdateOrchestrator` narrowed `public`→`internal` and dead erase surface. The visibility narrowing is disclosed/justified (verified no external consumer; DI via interfaces; no PublicAPI baseline). `IProjectionReadModelAddressFactory.CreateAggregateOwnedManifest` and `ProjectionEraseOutcomeKind.Denied` are currently unused; they become live only if the slot-completeness decision (Review Finding) adopts manifest-based erasure. Remove or wire per that decision.

origin: migrated from legacy ledger ("Deferred from: code review of story-1.9 (2026-07-13)"), 2026-08-30
location: ProjectionUpdateOrchestrator
reason: `ProjectionUpdateOrchestrator` narrowed `public`→`internal` and dead erase surface. The visibility narrowing is disclosed/justified (verified no external consumer; DI via interfaces; no PublicAPI baseline). `IProjectionReadModelAddressFactory.CreateAggregateOwnedManifest` and `ProjectionEraseOutcomeKind.Denied` are currently unused; they become live only if the slot-completeness decision (Review Finding) adopts manifest-based erasure. Remove or wire per that decision.
status: open
decision: 2026-08-31 Implement verified change — Implement the concrete change described by DW-96, add focused regression coverage, and update any directly affected contract or operator documentation.

### DW-97: DAPR batch accessor infers key existence from ETag presence (`DaprReadModelBatchStateAccessor.cs:23`): `string.IsNullOrEmpty(etag) ? absent : present`. An ETag-less store or value reads as absent even when a value is returned. Masked on Redis (always returns ETags), and the resumable CAS protocol fundamentally requires ETags, so no impact on the supported backend. Revisit only if a non-ETag state store is ever qualified; existence should then key off value presence, not the ETag.

origin: migrated from legacy ledger ("Deferred from: code review of 1-10-coordinated-read-model-batch-writes (2026-07-13)"), 2026-08-30
location: DaprReadModelBatchStateAccessor.cs:23
reason: DAPR batch accessor infers key existence from ETag presence (`DaprReadModelBatchStateAccessor.cs:23`): `string.IsNullOrEmpty(etag) ? absent : present`. An ETag-less store or value reads as absent even when a value is returned. Masked on Redis (always returns ETags), and the resumable CAS protocol fundamentally requires ETags, so no impact on the supported backend. Revisit only if a non-ETag state store is ever qualified; existence should then key off value presence, not the ETag.
status: open

### DW-98: Corrupt/tampered base64 in a stored envelope throws `FormatException` out of `GetAsync`/reconcile (`ReadModelBatchEnvelope.PreviousBytes`/`CandidateBytes`, lines 72-78): only `JsonException` is guarded in `FromBytes`, but the subsequent `Convert.FromBase64String` on `prev`/`cand` is unguarded. Requires storage corruption/tampering (outside the normal contract). Cheap one-line hardening (guard the base64 decode → treat as unreadable/legacy) if robustness against corrupted state is later required.

origin: migrated from legacy ledger ("Deferred from: code review of 1-10-coordinated-read-model-batch-writes (2026-07-13)"), 2026-08-30
location: FormatException
reason: Corrupt/tampered base64 in a stored envelope throws `FormatException` out of `GetAsync`/reconcile (`ReadModelBatchEnvelope.PreviousBytes`/`CandidateBytes`, lines 72-78): only `JsonException` is guarded in `FromBytes`, but the subsequent `Convert.FromBase64String` on `prev`/`cand` is unguarded. Requires storage corruption/tampering (outside the normal contract). Cheap one-line hardening (guard the base64 decode → treat as unreadable/legacy) if robustness against corrupted state is later required.
status: open

### DW-99: Orphaned foreign envelope from an abandoned/never-retried batch permanently blocks any other batch touching that logical key (`ReadModelBatchProtocol.cs:262-269`, InstallAsync foreign-envelope branch → `OptimisticConflict` with no cleanup of the foreign envelope). Inherent to the resumable no-TTL design where prepared/aborting markers and envelopes are retained until reconciled. Decision 5 explicitly defers a bounded retention/cleanup horizon to Story 1.13 (together with its production delivery-checkpoint/dedup contract).

origin: migrated from legacy ledger ("Deferred from: code review of 1-10-coordinated-read-model-batch-writes (2026-07-13)"), 2026-08-30
location: ReadModelBatchProtocol.cs:262-269
reason: Orphaned foreign envelope from an abandoned/never-retried batch permanently blocks any other batch touching that logical key (`ReadModelBatchProtocol.cs:262-269`, InstallAsync foreign-envelope branch → `OptimisticConflict` with no cleanup of the foreign envelope). Inherent to the resumable no-TTL design where prepared/aborting markers and envelopes are retained until reconciled. Decision 5 explicitly defers a bounded retention/cleanup horizon to Story 1.13 (together with its production delivery-checkpoint/dedup contract).
status: open

### DW-100: (HARD GATE for Story 1.12/1.13) Run the `ReadModelBatchLiveSidecarTests` lane in a working Tier-3 (real Redis/DAPR) environment before wiring the coordinated batch into production projection dispatch, and add the omitted Task-8 scenarios.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of 1-10-coordinated-read-model-batch-writes (2026-07-13, decision follow-up)"), 2026-08-30
gate: 1-12, 1-13
archived: 2026-09-18

### DW-101: Body-ETag fallback can surface a non-gateway validator on a `ProjectionBacked` route with no gateway ETag (`QueriesController.cs:210` `ETag: gatewayETag ?? producerMetadata?.ETag`; `EventStoreGatewayClient.cs:343` `ETag = eTag ?? normalized.ETag`). Reachable only when a non-conformant producer claims `ProjectionBacked`, omits `ProjectionType` (skipping the gateway ETag fetch) AND fabricates an ETag; the platform projection actor never sets `metadata.ETag`, and the leaked value cannot drive a false 304 (that needs the gateway-computed `currentETag`). Hardening: only surface the gateway-issued ETag as the opaque validator; do not fall back to producer body ETag.

status: done 2026-11-23
origin: migrated from legacy ledger ("Deferred from: code review of 2-8-query-response-provenance-contract-and-route-aware-gateway-etag (2026-07-13)"), 2026-08-30
archived: 2026-11-23

### DW-102: Real-path handler-vs-projection route→provenance proof (`QueryResponseProvenanceE2ETests`) runs in no CI workflow — it is Tier-3 (gated out; the dev ran it manually in source-debug mode), and the Tier-2 persistence test injects the route result rather than exercising `HandlerAwareQueryRouter`'s real handler-vs-projection selection. Pre-existing Tier-3-not-gated constraint tracked by Epic 3 Story 3.1. Lighter-weight guard: a Tier-2 `Server.Tests` test that resolves the real `HandlerAwareQueryRouter` + handler registry and asserts stamped provenance per route.

status: done 2026-11-23
origin: migrated from legacy ledger ("Deferred from: code review of 2-8-query-response-provenance-contract-and-route-aware-gateway-etag (2026-07-13)"), 2026-08-30
archived: 2026-11-23

### DW-103: Single-source the canonical provenance-name formatter — `QueriesController.cs:127` emits the `X-Hexalith-Query-Provenance` header via `Provenance.ToString()` while the client (`GetProvenanceHeader`) and generated controller use an explicit canonical `nameof` switch. Safe today only because provenance is normalized to a defined value before that line; a future path that reaches it with an out-of-range value would emit a numeric string the strict parser maps to `Unknown`.

status: done 2026-11-22
origin: migrated from legacy ledger ("Deferred from: code review of 2-8-query-response-provenance-contract-and-route-aware-gateway-etag (2026-07-13)"), 2026-08-30
archived: 2026-11-23

### DW-104: Duplicated projection-evidence sanitization across two assemblies — server `QueriesController.NormalizeProducerMetadata` and client `EventStoreGatewayClient.NormalizeMetadata` independently null `{ETag, IsNotModified, IsStale, ProjectionVersion}` for non-projection routes. Any future field added to "projection evidence" must be cleared in both, in two assemblies, or a leak/asymmetry appears. Consider a shared helper.

status: done 2026-11-23
origin: migrated from legacy ledger ("Deferred from: code review of 2-8-query-response-provenance-contract-and-route-aware-gateway-etag (2026-07-13)"), 2026-08-30
archived: 2026-11-23

### DW-105: Minor test-hardening — the converter `Write` out-of-range default branch (`QueryResponseProvenanceJsonConverter.Write` → `nameof(Unknown)`) and the `EnforceFreshnessPolicy` non-`ProjectionBacked` → 400 branch lack direct assertions; both are fail-safe downstream (values normalized before serialization; freshness fails closed regardless), so low reachability.

status: done 2026-11-23
origin: migrated from legacy ledger ("Deferred from: code review of 2-8-query-response-provenance-contract-and-route-aware-gateway-etag (2026-07-13)"), 2026-08-30
archived: 2026-11-23

### DW-106: Weak-ETag rejection is not route-aware — `EventStoreGatewayClient.GetETag` (called at `:174` on the 200 path, `:404` throw) rejects a weak `ETag` before provenance is known, failing the whole query even for a non-projection route that would discard the ETag. The EventStore server only ever emits strong ETags, so this is robustness against a header-rewriting intermediary, not a live path.

status: done 2026-11-23
origin: migrated from legacy ledger ("Deferred from: code review of 2-8-query-response-provenance-contract-and-route-aware-gateway-etag (2026-07-13)"), 2026-08-30
archived: 2026-11-23

### DW-107: `HasFailures` blast radius on named-metadata rejection — a single domain service returning malformed/version-skewed named-projection metadata sets `hasFailures`, which makes `AdminOperationalIndexHostedService.StartAsync` skip ALL admin index writes AND the named-route catalog `Replace` for every app in the refresh; this is a once-at-startup load with no periodic retry, so named dispatch is disabled process-wide until restart. The atomic all-or-nothing publish is spec-mandated (§2); the cross-app coupling + missing refresh cadence is the broader concern.

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: code review of 1-12-asynchronous-multi-projection-dispatch (2026-07-13)"), 2026-08-30
archived: 2026-09-18

### DW-108: `DomainProjectionHandlerResult.AlreadyCompleted()` has no state overload — a hand-written state-bearing named handler that returns `AlreadyCompleted()` on retry yields null state, so the coordinator advances the projection checkpoint without completing the deferred actor/ETag write (Resolved Contract #3/#5). The legacy adapter (always `Completed`+state) and batch-persistence handlers (null state, no actor write) are unaffected, so reach is narrow. Recommend adding an `AlreadyCompleted(JsonElement? state)` factory overload.

origin: migrated from legacy ledger ("Deferred from: code review of 1-12-asynchronous-multi-projection-dispatch (2026-07-13)"), 2026-08-30
location: src/Hexalith.EventStore.DomainService/DomainProjectionHandlerResult.cs:25
reason: `DomainProjectionHandlerResult.AlreadyCompleted()` has no state overload — a hand-written state-bearing named handler that returns `AlreadyCompleted()` on retry yields null state, so the coordinator advances the projection checkpoint without completing the deferred actor/ETag write (Resolved Contract #3/#5). The legacy adapter (always `Completed`+state) and batch-persistence handlers (null state, no actor write) are unaffected, so reach is narrow. Recommend adding an `AlreadyCompleted(JsonElement? state)` factory overload. [src/Hexalith.EventStore.DomainService/DomainProjectionHandlerResult.cs:25] [acceptance-auditor]
status: done 2026-11-25
resolution: Add a state-bearing AlreadyCompleted overload. Verify dispatcher state transport and recovery of the actor write, ETag and checkpoint after an interrupted delivery.

### DW-109: `ProjectionDeliveryRetryWorkItem.CreateWorkId` omits app id / service version / fingerprint — `WorkId = SHA-256(tenant/domain/aggregate/headSequence)`, so two `(appId, serviceVersion)` bindings serving the same domain+head collide on one ledger item; the second binding's app/version consistency check then fails and it defers forever. Affects blue/green or multi-version rollout of the same domain.

origin: migrated from legacy ledger ("Deferred from: code review of 1-12-asynchronous-multi-projection-dispatch (2026-07-13)"), 2026-08-30
location: WorkId = SHA-256(tenant/domain/aggregate/headSequence
reason: `ProjectionDeliveryRetryWorkItem.CreateWorkId` omits app id / service version / fingerprint — `WorkId = SHA-256(tenant/domain/aggregate/headSequence)`, so two `(appId, serviceVersion)` bindings serving the same domain+head collide on one ledger item; the second binding's app/version consistency check then fails and it defers forever. Affects blue/green or multi-version rollout of the same domain. [src/Hexalith.EventStore.Server/Projections/ProjectionDeliveryRetryWorkItem.cs:44] [blind-hunter]
status: done 2026-11-25
resolution: Separate work for each app, service version and catalog fingerprint at the same stream head. Reuse exactly matching legacy work and defer stale retries under their original binding.

### DW-110: `DomainProjectionCatalogRegistry` is in-memory and empty after a domain-service restart — until the gateway re-queries `/admin/operational-index-metadata` (a startup-only load), `Contains(fingerprint)` is false → `/project/v2` returns 400 `UnsupportedCapability` → the coordinator defers/retries. Overlaps the metadata refresh-cadence gap above.

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: code review of 1-12-asynchronous-multi-projection-dispatch (2026-07-13)"), 2026-08-30
archived: 2026-09-18

### DW-111: Retry taxonomy remainder (from code-review decision D2) — poison retry ceiling / dead-letter, catalog fingerprint/version re-bind, permanent-`4xx` handling, and terminal-only ledger cleanup for the named-projection delivery retry subsystem. Drift-ahead was made terminal in Story 1.12; the rest is deferred to Story 1.13 (poison/duplicate/dedup horizon) plus a dedicated retry-cleanup-policy story. Note a `/project/v2` `4xx` can be a transient metadata-refresh race, so terminal-`4xx` classification must be designed alongside the dedup horizon, not assumed permanent.

origin: migrated from legacy ledger ("Deferred from: code review of 1-12-asynchronous-multi-projection-dispatch (2026-07-13)"), 2026-08-30
location: /project/v2
reason: Retry taxonomy remainder (from code-review decision D2) — poison retry ceiling / dead-letter, catalog fingerprint/version re-bind, permanent-`4xx` handling, and terminal-only ledger cleanup for the named-projection delivery retry subsystem. Drift-ahead was made terminal in Story 1.12; the rest is deferred to Story 1.13 (poison/duplicate/dedup horizon) plus a dedicated retry-cleanup-policy story. Note a `/project/v2` `4xx` can be a transient metadata-refresh race, so terminal-`4xx` classification must be designed alongside the dedup horizon, not assumed permanent. [src/Hexalith.EventStore.Server/Projections/NamedProjectionDispatchCoordinator.cs:227] [blind-hunter+edge-case-hunter]
status: open
decision: 2026-08-31 Implement verified change — Implement the concrete change described by DW-111, add focused regression coverage, and update any directly affected contract or operator documentation.

### DW-112: The active-rebuild gate remains a pre-existing check-then-act race: `ProjectionEraseCoordinator` snapshots `HasActiveOperatorRebuildForDomainAsync` before lifecycle admission, so a rebuild can become active between the check and the actor call while `allowFreshBegin` remains true. Closing this requires rebuild admission to share a persisted lifecycle fence rather than relying on the existing point-in-time store query.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of 1-9-read-model-and-projection-checkpoint-erasure (2026-07-14)"), 2026-08-30
archived: 2026-09-18

### DW-113: HTTP 200 with a literal `null` metadata body is treated as a successful empty load (`AdminOperationalIndexHostedService.cs:96`), so existing admin indexes can be rewritten from an incomplete response. This behavior predates Story 1.12; harden the legacy metadata loader to classify a null success body as a failed load before any index write or catalog replacement.

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: code review of 1-12-asynchronous-multi-projection-dispatch (2026-07-14, chunk 1)"), 2026-08-30
archived: 2026-09-18

### DW-114: Activation outbox completion treats a completed named-dispatch call as durable even when `TryDispatchAsync` returns `false`, and the `finally` block can remove the activation after a later legacy delivery failure. Preserve the activation until every required delivery surface has durably completed.

origin: migrated from legacy ledger ("Deferred from: code review of 1-19-correct-paged-rebuild-and-replay-equivalence (2026-07-16)"), 2026-08-30
location: src/Hexalith.EventStore.Server/Projections/ProjectionUpdateOrchestrator.cs:183
reason: Activation outbox completion treats a completed named-dispatch call as durable even when `TryDispatchAsync` returns `false`, and the `finally` block can remove the activation after a later legacy delivery failure. Preserve the activation until every required delivery surface has durably completed. [`src/Hexalith.EventStore.Server/Projections/ProjectionUpdateOrchestrator.cs:183`]
status: done 2026-11-25
resolution: Pin the activation revision before checking guarded work and retain it when a required named or legacy delivery has no durable evidence. Cover missing handoff, legacy failures, empty-stream proof and concurrent reactivation.

### DW-115: The query lifecycle overlay recognizes `Rebuilding` but leaves an in-flight `Erasing` projection indistinguishable from its prior payload state. Define and expose the pre-existing erase-query visibility policy in the erasure lifecycle scope.

origin: migrated from legacy ledger ("Deferred from: code review of 1-19-correct-paged-rebuild-and-replay-equivalence (2026-07-16)"), 2026-08-30
location: src/Hexalith.EventStore.Server/Queries/QueryRouter.cs:199
reason: The query lifecycle overlay recognizes `Rebuilding` but leaves an in-flight `Erasing` projection indistinguishable from its prior payload state. Define and expose the pre-existing erase-query visibility policy in the erasure lifecycle scope. [`src/Hexalith.EventStore.Server/Queries/QueryRouter.cs:199`]
status: done 2026-11-25
resolution: Queries overlapping observed erasure retain their payload with Unknown provenance and lifecycle. Producer and fallback validators and freshness evidence are suppressed.

### DW-116: A blank head-event `MessageId` logs and returns from named dispatch without persisting retry work, so an aggregate with no later trigger can remain unprojected indefinitely. Add a durable malformed-identity disposition or recovery trigger.

origin: migrated from legacy ledger ("Deferred from: code review of 1-19-correct-paged-rebuild-and-replay-equivalence (2026-07-16)"), 2026-08-30
location: src/Hexalith.EventStore.Server/Projections/NamedProjectionDispatchCoordinator.cs:143
reason: A blank head-event `MessageId` logs and returns from named dispatch without persisting retry work, so an aggregate with no later trigger can remain unprojected indefinitely. Add a durable malformed-identity disposition or recovery trigger. [`src/Hexalith.EventStore.Server/Projections/NamedProjectionDispatchCoordinator.cs:143`]
status: done 2026-11-25
resolution: Malformed named dispatch refuses the handoff. The durable activation is deferred and retried against the restored committed head without another command.

### DW-117: Async projection-handler convention discovery is all-or-nothing: the presence of one manual `IAsyncDomainProjectionHandler` registration disables discovery of every other implementation. Deduplicate per implementation instead of suppressing the full scan.

origin: migrated from legacy ledger ("Deferred from: code review of 1-19-correct-paged-rebuild-and-replay-equivalence (2026-07-16)"), 2026-08-30
location: src/Hexalith.EventStore.DomainService/EventStoreDomainServiceExtensions.cs:375
reason: Async projection-handler convention discovery is all-or-nothing: the presence of one manual `IAsyncDomainProjectionHandler` registration disables discovery of every other implementation. Deduplicate per implementation instead of suppressing the full scan. [`src/Hexalith.EventStore.DomainService/EventStoreDomainServiceExtensions.cs:375`]
status: open

### DW-118: Lifecycle actor source files contain multiple enum, record, interface, and persisted-state declarations despite the repository's one-type-per-file rule. Split the pre-existing declarations during a scoped structural cleanup.

origin: migrated from legacy ledger ("Deferred from: code review of 1-19-correct-paged-rebuild-and-replay-equivalence (2026-07-16)"), 2026-08-30
location: src/Hexalith.EventStore.Server/Actors/IProjectionLifecycleActor.cs:12
reason: Lifecycle actor source files contain multiple enum, record, interface, and persisted-state declarations despite the repository's one-type-per-file rule. Split the pre-existing declarations during a scoped structural cleanup. [`src/Hexalith.EventStore.Server/Actors/IProjectionLifecycleActor.cs:12`]
status: done 2026-11-25
resolution: Moved each lifecycle enum and request or response record to its own file, preserving the actor contract and serialization.

### DW-119: Operational-index metadata request binding can deserialize `Domains` as null and then dereference `request.Domains.Count`, returning an internal error instead of a bounded malformed-request response. Add null-safe request validation.

status: done 2026-11-14
origin: migrated from legacy ledger ("Deferred from: code review of 1-19-correct-paged-rebuild-and-replay-equivalence (2026-07-16)"), 2026-08-30
archived: 2026-11-23

### DW-120: Erase lifecycle admission does not reject blank operation/digest values, and an unknown persisted phase can fall through to a fresh erase admission. Validate erase identity and fail closed on undefined lifecycle phases.

origin: migrated from legacy ledger ("Deferred from: code review of 1-19-correct-paged-rebuild-and-replay-equivalence (2026-07-16)"), 2026-08-30
location: src/Hexalith.EventStore.Server/Actors/ProjectionLifecycleActor.cs:68
reason: Erase lifecycle admission does not reject blank operation/digest values, and an unknown persisted phase can fall through to a fresh erase admission. Validate erase identity and fail closed on undefined lifecycle phases. [`src/Hexalith.EventStore.Server/Actors/ProjectionLifecycleActor.cs:68`]
status: done 2026-11-25
resolution: Erase admission requires nonblank operation and manifest identities. Undefined persisted phases refuse admission without rewriting the record or epoch.

### DW-121: Make dev-auto review finalization conditional on fail-closed artifact decisions instead of unconditionally marking every reviewed spec `done`.

origin: migrated from legacy ledger ("Deferred from: code review of 1-20-owner-approved-parity-closure-and-runtime-pin (2026-07-16)"), 2026-08-30
location: agents/skills/bmad-dev-auto/step-04-review.md
reason: source_spec: `_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-and-runtime-pin.md` summary: Make dev-auto review finalization conditional on fail-closed artifact decisions instead of unconditionally marking every reviewed spec `done`. evidence: Story 1.20 requires any `final_decision: still blocked` or `authorize_consumer_migration: false` result to remain non-`done`, but `.agents/skills/bmad-dev-auto/step-04-review.md` currently sets `status: done` unconditionally after review; a generic guard and workflow test are needed so later automation cannot mistake a non-authorizing proof packet for completed closure.
status: open

### DW-122: Repair or explicitly disposition the named-projection lifecycle cleanup defect before selecting an approved parity runtime.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: exact-SHA gate of 1-20-owner-approved-parity-closure-and-runtime-pin (2026-07-16)"), 2026-08-30
archived: 2026-09-18

### DW-123: Land the architecture AD-11 .NET/ASP.NET security baseline before selecting Story 1.20's tested runtime SHA.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: Story 1.20 correct-course readiness audit (2026-07-16)"), 2026-08-30
archived: 2026-09-18

### DW-124: Reconcile stale sample domain registrations and prove Tenants handler routing in the real source topology before selecting the Story 1.20 runtime.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: Story 1.20 current-HEAD source-topology gate (2026-07-17)"), 2026-08-30
archived: 2026-09-18

### DW-125: Reconcile the stale `Hexalith.EventStore.Server.Tests` CA2007 baseline exception in `_bmad-output/project-context.md:65`. The exception predates this review, while Story 3.1 now records an unfiltered Release run with 2,626 passed, 25 skipped, and no failure; leaving the old statement active can cause future agents to exclude a blocking deterministic lane from baseline validation.

origin: migrated from legacy ledger ("Deferred from: code review of 3-1-re-tier-live-sidecar-tests-from-release-gate.md (2026-07-18)"), 2026-08-30
location: _bmad-output/project-context.md:65
reason: Reconcile the stale `Hexalith.EventStore.Server.Tests` CA2007 baseline exception in `_bmad-output/project-context.md:65`. The exception predates this review, while Story 3.1 now records an unfiltered Release run with 2,626 passed, 25 skipped, and no failure; leaving the old statement active can cause future agents to exclude a blocking deterministic lane from baseline validation.
status: done 2026-11-25
resolution: Removed the stale CA2007 exception and documented Server.Tests as part of the baseline.

### DW-126: Reconfirmed the existing Story 1.19 erase-query visibility gap at candidate `8aa6d0f0a417034d0c46eb9506fb7196a013401b`: a stable `Erasing` lifecycle falls through `QueryRouter.ApplyPersistedLifecycle`, so producer `Current` can remain projection-confirmed and mutation-eligible while read-model targets are being erased. The policy choice (for example `Unknown`, `Unavailable`, or rejecting the query) remains intentionally deferred under the earlier Story 1.19 ledger entry; this review adds no duplicate implementation owner.

origin: migrated from legacy ledger ("Deferred from: code review of spec-1-11-complete-projection-freshness-lifecycle (2026-07-16)"), 2026-08-30
location: src/Hexalith.EventStore.Server/Queries/QueryRouter.cs:248
reason: Reconfirmed the existing Story 1.19 erase-query visibility gap at candidate `8aa6d0f0a417034d0c46eb9506fb7196a013401b`: a stable `Erasing` lifecycle falls through `QueryRouter.ApplyPersistedLifecycle`, so producer `Current` can remain projection-confirmed and mutation-eligible while read-model targets are being erased. The policy choice (for example `Unknown`, `Unavailable`, or rejecting the query) remains intentionally deferred under the earlier Story 1.19 ledger entry; this review adds no duplicate implementation owner. [`src/Hexalith.EventStore.Server/Queries/QueryRouter.cs:248`]
status: done 2026-11-25
resolution: Duplicate of DW-115. The erasure query visibility change closes both reports.

### DW-127: Commit `ba203bde` is unbuildable in isolation: it converts the only local definition of `Microsoft.Extensions.TimeProvider.Testing` to `PackageVersion Update` while `references/Hexalith.Builds` was still pinned at `edbaeaed`, whose central props do not define the package, so CPM restore of `Server.Tests`, `Server.LiveSidecar.Tests`, and `Admin.Server.Tests` fails with NU1010 at that commit; coherence arrives only with `ea6ce49b`'s Builds bump to `cfafcbf1`. Bisect/rollback hazard only — history is already on `main`, so no rewrite; note it when bisecting across 2026-07-17.

origin: migrated from legacy ledger ("Deferred from: code review of spec-1-20-add-github-approval-login (2026-07-17)"), 2026-08-30
location: references/Hexalith.Builds
reason: Commit `ba203bde` is unbuildable in isolation: it converts the only local definition of `Microsoft.Extensions.TimeProvider.Testing` to `PackageVersion Update` while `references/Hexalith.Builds` was still pinned at `edbaeaed`, whose central props do not define the package, so CPM restore of `Server.Tests`, `Server.LiveSidecar.Tests`, and `Admin.Server.Tests` fails with NU1010 at that commit; coherence arrives only with `ea6ce49b`'s Builds bump to `cfafcbf1`. Bisect/rollback hazard only — history is already on `main`, so no rewrite; note it when bisecting across 2026-07-17.
status: open

### DW-128: The GitHub login-format regex `^[A-Za-z0-9](?:[A-Za-z0-9-]{0,38})$` in the proof-packet allowlist predicate (and mirrored in spec verification command 2) accepts trailing and consecutive hyphens that GitHub forbids (`jpiquot-`, `a--b`). Pre-existing packet behavior, currently moot because the spec predicate pins exact membership `["jpiquot"]`; tighten to `^(?=[A-Za-z0-9-]{1,39}$)[A-Za-z0-9](?:-?[A-Za-z0-9])*$` next time the packet validator is opened under an approved gate-logic change (the lookahead keeps GitHub's 39-character cap; the bare `^[A-Za-z0-9](?:-?[A-Za-z0-9]){0,38}$` form previously recorded here admits logins up to 77 characters).

origin: migrated from legacy ledger ("Deferred from: code review of spec-1-20-add-github-approval-login (2026-07-17)"), 2026-08-30
location: _bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md
reason: The GitHub login-format regex `^[A-Za-z0-9](?:[A-Za-z0-9-]{0,38})$` in the proof-packet allowlist predicate (and mirrored in spec verification command 2) accepts trailing and consecutive hyphens that GitHub forbids (`jpiquot-`, `a--b`). Pre-existing packet behavior, currently moot because the spec predicate pins exact membership `["jpiquot"]`; tighten to `^(?=[A-Za-z0-9-]{1,39}$)[A-Za-z0-9](?:-?[A-Za-z0-9])*$` next time the packet validator is opened under an approved gate-logic change (the lookahead keeps GitHub's 39-character cap; the bare `^[A-Za-z0-9](?:-?[A-Za-z0-9]){0,38}$` form previously recorded here admits logins up to 77 characters). [`_bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md`]
status: open

### DW-129: The former EventStore-local `Microsoft.Playwright` declaration was removed; effective MSBuild evaluation now resolves it exactly once from Hexalith.Builds, and the import-only wrapper guard rejects future local masks.

status: done 2026-07-31
origin: migrated from legacy ledger ("Deferred from: code review of spec-1-20-add-github-approval-login (2026-07-17)"), 2026-08-30
archived: 2026-09-18

### DW-130: The shared AI-instruction baseline rewrite (`CLAUDE.md`/`AGENTS.md`/`.github/copilot-instructions.md`, commit `4ee739d6`) dropped two safeguards the previous text carried: the Agent Skills clause banning skills whose *resolved canonical path* (symlink target) lies inside `references/`, and the standalone-clone rule authorizing initialization of root-declared `references/` submodules — a fresh standalone EventStore clone now has no permitted path to the mandatory `hexalith-llm-instructions.md` baseline while being ordered to stop without it (bootstrap deadlock). The baseline is shared normalized text owned upstream in Hexalith.AI.Tools; route the fix there and re-propagate, do not edit the three entry points unilaterally.

origin: migrated from legacy ledger ("Deferred from: code review of spec-1-20-add-github-approval-login (2026-07-18)"), 2026-08-30
location: CLAUDE.md
reason: The shared AI-instruction baseline rewrite (`CLAUDE.md`/`AGENTS.md`/`.github/copilot-instructions.md`, commit `4ee739d6`) dropped two safeguards the previous text carried: the Agent Skills clause banning skills whose *resolved canonical path* (symlink target) lies inside `references/`, and the standalone-clone rule authorizing initialization of root-declared `references/` submodules — a fresh standalone EventStore clone now has no permitted path to the mandatory `hexalith-llm-instructions.md` baseline while being ordered to stop without it (bootstrap deadlock). The baseline is shared normalized text owned upstream in Hexalith.AI.Tools; route the fix there and re-propagate, do not edit the three entry points unilaterally.
status: open
decision: 2026-08-31 Implement verified change — Implement the concrete change described by DW-130, add focused regression coverage, and update any directly affected contract or operator documentation.

### DW-131: `tests/Hexalith.EventStore.DomainService.Tests/DomainModuleAuthoringGuardrailTests.cs:21,208` attributes the domain-centric rule to a CLAUDE.md "Domain-Module Authoring" section that does not exist (the rule lives in `references/Hexalith.AI.Tools/hexalith-llm-instructions.md`); pre-existing at baseline `a9718a21`, the guardrail itself enforces the rule on code and is unaffected — fix the citation next time the test file is opened.

origin: migrated from legacy ledger ("Deferred from: code review of spec-1-20-add-github-approval-login (2026-07-18)"), 2026-08-30
location: tests/Hexalith.EventStore.DomainService.Tests/DomainModuleAuthoringGuardrailTests.cs:21,208
reason: `tests/Hexalith.EventStore.DomainService.Tests/DomainModuleAuthoringGuardrailTests.cs:21,208` attributes the domain-centric rule to a CLAUDE.md "Domain-Module Authoring" section that does not exist (the rule lives in `references/Hexalith.AI.Tools/hexalith-llm-instructions.md`); pre-existing at baseline `a9718a21`, the guardrail itself enforces the rule on code and is unaffected — fix the citation next time the test file is opened.
status: done 2026-11-25
resolution: Point the guardrail documentation and failure message to the shared Hexalith LLM baseline that defines domain-module authoring.

### DW-132: The Story 1.20 exact-membership literal `["jpiquot"]`×4 now exists in four synchronized places (both packet validators, spec Verification command 2, the allowlist itself), reducing the retained key-set/non-empty/uniqueness predicates to dead code, and the evidence-commit-A validator still lacks the login-format regex the candidate-gate validator carries. Consolidate (single source or documented sync list) at the next approved gate-logic change, together with the ledgered regex tightening above.

origin: migrated from legacy ledger ("Deferred from: code review of spec-1-20-add-github-approval-login (2026-07-18)"), 2026-08-30
location: n/a
reason: The Story 1.20 exact-membership literal `["jpiquot"]`×4 now exists in four synchronized places (both packet validators, spec Verification command 2, the allowlist itself), reducing the retained key-set/non-empty/uniqueness predicates to dead code, and the evidence-commit-A validator still lacks the login-format regex the candidate-gate validator carries. Consolidate (single source or documented sync list) at the next approved gate-logic change, together with the ledgered regex tightening above.
status: open

### DW-133: Commit `01830544` ("fix: add commit message validation requirement with commitlint") is misdescribed and mixed: 377 of its 378 lines are the unrelated Story 3.5 artifact `3-5-shared-package-catalog-and-source-package-reference-modes.md`, and its 1-line Copilot entry-point edit is what desynchronized the three shared entry points (see the loop-4 Decision items in the spec). Third mixed-bundle recurrence recorded by this spec's reviews; history is already on `main`, so no rewrite — note it when bisecting across 2026-07-18.

origin: migrated from legacy ledger ("Deferred from: code review of spec-1-20-add-github-approval-login (2026-07-18, loop 4)"), 2026-08-30
location: 3-5-shared-package-catalog-and-source-package-reference-modes.md
reason: Commit `01830544` ("fix: add commit message validation requirement with commitlint") is misdescribed and mixed: 377 of its 378 lines are the unrelated Story 3.5 artifact `3-5-shared-package-catalog-and-source-package-reference-modes.md`, and its 1-line Copilot entry-point edit is what desynchronized the three shared entry points (see the loop-4 Decision items in the spec). Third mixed-bundle recurrence recorded by this spec's reviews; history is already on `main`, so no rewrite — note it when bisecting across 2026-07-18.
status: open

### DW-134: Story 3.5's dependency-mode truth table has no row for build configurations other than Debug/Release (e.g. `Staging`, case variants) with `UseHexalithProjectReferences` unset, and its required test list omits the case — implementers may choose either reference-graph edge with no specified expectation. Owned by Story 3.5's active cycle; route into its review, do not patch from a 1.20 review.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of spec-1-20-add-github-approval-login (2026-07-18, loop 4)"), 2026-08-30
archived: 2026-09-18

### DW-135: Story 3.5's contract does not define precedence when explicit `UseNuGetDeps` and explicit `UseHexalithProjectReferences` conflict ("preserve its existing mapping" vs "normalize … one authoritative boolean" with no truth-table row, AC, or test naming the winner) — contradictory caller properties could activate both or neither reference edge. Owned by Story 3.5's active cycle.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: code review of spec-1-20-add-github-approval-login (2026-07-18, loop 4)"), 2026-08-30
archived: 2026-09-18

### DW-136: The seven root-submodule source bumps ratified into `ea6ce49b` are compile-verified only: the per-project unit-test CI runs in package mode (`UseHexalithProjectReferences` defaults false), and the only source-mode lane is the filtered `tenants-source-mode` launch-settings job — a behavioral regression in bumped Commons/FrontComposer/PolymorphicSerializations/Tenants source that still compiles leaves all CI green. Consider a periodic/advisory source-mode lane running a representative unit-test subset, or record source-mode validation evidence in the ratifying artifact; CI-lane design belongs with Story 3.5's dual-mode validation scope.

origin: migrated from legacy ledger ("Deferred from: code review of spec-1-20-add-github-approval-login (2026-07-18, loop 4)"), 2026-08-30
location: UseHexalithProjectReferences
reason: The seven root-submodule source bumps ratified into `ea6ce49b` are compile-verified only: the per-project unit-test CI runs in package mode (`UseHexalithProjectReferences` defaults false), and the only source-mode lane is the filtered `tenants-source-mode` launch-settings job — a behavioral regression in bumped Commons/FrontComposer/PolymorphicSerializations/Tenants source that still compiles leaves all CI green. Consider a periodic/advisory source-mode lane running a representative unit-test subset, or record source-mode validation evidence in the ratifying artifact; CI-lane design belongs with Story 3.5's dual-mode validation scope.
status: open

### DW-137: Pin `commitlint.config.mjs` to LF in `.gitattributes` or make its exact-content contract line-ending agnostic.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of spec-1-20-add-github-approval-login (2026-07-18, loop 4)"), 2026-08-30
archived: 2026-09-18

### DW-138: Add durable process-level commitlint behavior fixtures for valid, subject-case, header-length, and body-line policies.

origin: migrated from legacy ledger ("Deferred from: code review of spec-1-20-add-github-approval-login (2026-07-18, loop 4)"), 2026-08-30
location: @commitlint/*
reason: source_spec: `_bmad-output/implementation-artifacts/spec-gh-29682903822-fix-ci-cd.md` summary: Add durable process-level commitlint behavior fixtures for valid, subject-case, header-length, and body-line policies. evidence: The existing Contracts test pins the three-line config text but does not execute commitlint, so a future grouped `@commitlint/*` update could change delegated defaults without the regression guard detecting it.
status: done 2026-11-25
resolution: Exercise the pinned commitlint CLI for accepted messages and subject-case, header-length, and body-length failures with npm run test:commitlint.

### DW-139: Reconcile the documented literal lowercase-start rule with commitlint's weaker default `subject-case` behavior.

origin: migrated from legacy ledger ("Deferred from: code review of spec-1-20-add-github-approval-login (2026-07-18, loop 4)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-gh-29682903822-fix-ci-cd.md` summary: Reconcile the documented literal lowercase-start rule with commitlint's weaker default `subject-case` behavior. evidence: The restored default rejects `fix: Update status` but accepts descriptions beginning with digits or symbols before uppercase text, despite shared guidance requiring the description to start with a lowercase letter.
status: done 2026-11-25
resolution: Require a lowercase Unicode letter at the start of the conventional description through parser options used by the pinned CLI and the shared pull request title check.

### DW-140: RESOLVED 2026-07-20 — the repository excludes `chore` and uses specific non-release types, including `build(deps)` for automated dependency maintenance.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of spec-1-20-add-github-approval-login (2026-07-18, loop 4)"), 2026-08-30
archived: 2026-09-18

### DW-141: Add an unoverridden Release property test that binds `Version` and `PackageVersion` to the repository release version.

origin: migrated from legacy ledger ("Deferred from: code review of spec-1-20-add-github-approval-login (2026-07-18, loop 4)"), 2026-08-30
location: PackageVersion
reason: source_spec: `_bmad-output/implementation-artifacts/spec-gh-29682903822-fix-ci-cd-2.md` summary: Add an unoverridden Release property test that binds `Version` and `PackageVersion` to the repository release version. evidence: The external `Hexalith.Builds` gitlink change updates `HexalithEventStoreVersion` from 3.74.0 to 3.75.0, while current tests do not assert the default evaluated version and CI package validation overrides it explicitly, allowing a stale catalog value to pass.
status: done 2026-11-25
resolution: Evaluate the Contracts project in Release with inherited version overrides removed and compare Version and PackageVersion with the default in the pinned Builds catalog.

### DW-142: Correct the nonexistent baseline SHA recorded by the Story 4.8 implementation artifact.

origin: migrated from legacy ledger ("Deferred from: code review of spec-1-20-add-github-approval-login (2026-07-18, loop 4)"), 2026-08-30
location: _bmad-output/implementation-artifacts/4-8-durable-tenant-scoped-idempotency-admission-and-expired-key-precedence.md:2
reason: source_spec: `_bmad-output/implementation-artifacts/spec-gh-29720431798-fix-ci-cd.md` summary: Correct the nonexistent baseline SHA recorded by the Story 4.8 implementation artifact. evidence: `_bmad-output/implementation-artifacts/4-8-durable-tenant-scoped-idempotency-admission-and-expired-key-precedence.md:2` records `afcc167ef277...`, while the valid baseline is `afcc167e0c539b09ecad978a58da2f756123f34e`; this originated in commit `73140382` and is unrelated to the CI gitlink repair.
status: done 2026-11-25
resolution: Correct the Story 4.8 baseline to the verified parent of the commit that introduced the artifact.

### DW-143: `idempotency-conflict` and `idempotency-key-expired` error-catalog entries in `ErrorReferenceEndpoints.ErrorModels` omit `detail`/`reasonCode` example fields that their real exception handlers (`IdempotencyConflictExceptionHandler`, `IdempotencyKeyExpiredExceptionHandler`) actually set.

origin: migrated from legacy ledger ("Deferred from: idempotency result-payload gating CI fix (2026-07-20)"), 2026-08-30
location: ErrorReferenceEndpoints.ErrorModels
reason: source_spec: `_bmad-output/implementation-artifacts/spec-gh-29745475099-idempotency-result-payload-gating.md` summary: `idempotency-conflict` and `idempotency-key-expired` error-catalog entries in `ErrorReferenceEndpoints.ErrorModels` omit `detail`/`reasonCode` example fields that their real exception handlers (`IdempotencyConflictExceptionHandler`, `IdempotencyKeyExpiredExceptionHandler`) actually set. evidence: Adversarial review of the CI fix -- pre-existing gap unrelated to today's regression; the new `idempotency-admission-failure` entry added by this fix includes both fields (matching its handler), highlighting the sibling entries' inconsistency.
status: done 2026-11-25
resolution: Publish the runtime detail and reasonCode fields in both idempotency examples and verify them through the JSON catalog endpoint.

### DW-144: No test verifies `ErrorReferenceEndpoints.ErrorModels` example content (status code, fields) against what each real `IExceptionHandler` actually emits at runtime -- only slug presence/absence is asserted.

origin: migrated from legacy ledger ("Deferred from: idempotency result-payload gating CI fix (2026-07-20)"), 2026-08-30
location: ErrorReferenceEndpoints.ErrorModels
reason: source_spec: `_bmad-output/implementation-artifacts/spec-gh-29745475099-idempotency-result-payload-gating.md` summary: No test verifies `ErrorReferenceEndpoints.ErrorModels` example content (status code, fields) against what each real `IExceptionHandler` actually emits at runtime -- only slug presence/absence is asserted. evidence: Adversarial review of the CI fix -- `AllProblemTypeUris_HaveCorrespondingErrorModel` / `AllErrorModels_HaveCorrespondingProblemTypeUri` would not have caught this fix's own status-code simplification (503 documented as primary while `idempotency_outcome_unknown` returns 409), a class of drift the catalog exists to prevent.
status: done 2026-11-25
resolution: Compare catalog examples with the ordered gateway exception handlers, add documented query and idempotency response variants, and verify HTML and JSON rendering.

### DW-145: `SubmitCommandResult` has no field distinguishing why `ResultPayload` is null (still in-flight, domain-rejected, or a durable non-retryable `PublishFailed`) -- all three look identical to callers from the response body alone.

origin: migrated from legacy ledger ("Deferred from: idempotency result-payload gating CI fix (2026-07-20)"), 2026-08-30
location: SubmitCommandResult
reason: source_spec: `_bmad-output/implementation-artifacts/spec-gh-29745475099-idempotency-result-payload-gating.md` summary: `SubmitCommandResult` has no field distinguishing why `ResultPayload` is null (still in-flight, domain-rejected, or a durable non-retryable `PublishFailed`) -- all three look identical to callers from the response body alone. evidence: Adversarial review of the CI fix -- pre-existing API design gap in the exact code path this fix restores gating for; not caused by this change.
status: done 2026-11-25
resolution: Expose an optional payload omission reason for known accepted outcomes, including pending admission and confirmed publication failure. Preserve typed domain rejection and verify the original execution identity on replay.

### DW-146: `docs/reference/command-api.md` § "Stable Idempotency Outcomes" and `ErrorReferenceEndpoints.ErrorModels` are two independently maintained sources of truth for the same idempotency-admission failure taxonomy, with no cross-link between them.

origin: migrated from legacy ledger ("Deferred from: idempotency result-payload gating CI fix (2026-07-20)"), 2026-08-30
location: docs/reference/command-api.md
reason: source_spec: `_bmad-output/implementation-artifacts/spec-gh-29745475099-idempotency-result-payload-gating.md` summary: `docs/reference/command-api.md` § "Stable Idempotency Outcomes" and `ErrorReferenceEndpoints.ErrorModels` are two independently maintained sources of truth for the same idempotency-admission failure taxonomy, with no cross-link between them. evidence: Adversarial review of the CI fix -- introduced when today's `19465ef8` commit added `ProblemTypeUris.IdempotencyAdmissionFailure` and the docs table without updating the error catalog; this fix closes the catalog gap but does not unify the two sources.
status: done 2026-11-25
resolution: Link the HTML and JSON gateway catalogs to the canonical command API table, link the table back through the published error reference, and document the missing admission outcomes.

### DW-147: No unit test asserts that AggregateActor's several `ResultPayloadWithheld` formulas (`CreatePublishFailedResult` and the terminal-completion/concurrency-conflict paths) produce the correct value for each terminal branch.

origin: migrated from legacy ledger ("Deferred from: code review of spec-gh-29740868410-fix-ci-cd.md (2026-07-20)"), 2026-08-30
location: src/Hexalith.EventStore.Server/Actors/AggregateActor.cs
reason: source_spec: `_bmad-output/implementation-artifacts/spec-gh-29740868410-fix-ci-cd.md` summary: No unit test asserts that AggregateActor's several `ResultPayloadWithheld` formulas (`CreatePublishFailedResult` and the terminal-completion/concurrency-conflict paths) produce the correct value for each terminal branch. evidence: PR #319 (`6945714b`) made `CommandProcessingResult.ResultPayloadWithheld` the sole authority for whether `SubmitCommandHandler` returns a command's result payload, but only the consumer side (`SubmitCommandHandlerResultPayloadTests`) has coverage; the producer side in `src/Hexalith.EventStore.Server/Actors/AggregateActor.cs` (around lines 2018, 2264, 2297, 2358) has no test proving its withheld formula is correct per branch, so a regression there would go undetected by any current suite.
status: done 2026-11-25
resolution: Keep payload withholding on publication failure even when the broker has no diagnostic message. Cover returned and persisted outcomes for completion, rejections, conflicts, and fresh or resumed publication failures.

### DW-148: `SubmitCommandHandler.Log.ResultPayloadDropped`'s message text ("...because final command status was not Completed...") is stale under the flag-driven withholding logic and can be logged even when the reported `FinalStatus` is `Completed`.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of spec-gh-29740868410-fix-ci-cd.md (2026-07-20)"), 2026-08-30
archived: 2026-09-18

### DW-149: [MEDIUM] Fail-closed publisher/validator/authority/smoke suite is not a PR/required check -- `Tools/test-publish-containers.ps1` runs only in Hexalith.Builds `build-release.yml` (push-to-main at reviewed SHA `9ec0a032`; `workflow_dispatch`-only, i.e. worse, at current HEAD); no `pull_request`-triggered Builds workflow runs it.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of 3-12-multi-platform-eventstore-container-publishing-correction (2026-07-21)"), 2026-08-30
archived: 2026-09-18

### DW-150: [MEDIUM] Unbounded registry response read in `RegistryClient._get` (`oci_registry_validator.py:420 response.read()`) has no size cap, unlike the 256/128 KiB caps in the authority-URL fetch -- memory-exhaustion vector from a hostile/malfunctioning registry response or config blob.

origin: migrated from legacy ledger ("Deferred from: code review of 3-12-multi-platform-eventstore-container-publishing-correction (2026-07-21)"), 2026-08-30
location: oci_registry_validator.py:420
reason: source_spec: `_bmad-output/implementation-artifacts/3-12-multi-platform-eventstore-container-publishing-correction.md` summary: [MEDIUM] Unbounded registry response read in `RegistryClient._get` (`oci_registry_validator.py:420 response.read()`) has no size cap, unlike the 256/128 KiB caps in the authority-URL fetch -- memory-exhaustion vector from a hostile/malfunctioning registry response or config blob. evidence: Story 3.12 code review (blind-hunter + edge-case-hunter). Verified still present at live HEAD (submodule `dfb2f3fd`). Defense-in-depth: the Zot registry is authenticated, but the asymmetry with the authority fetch shows the cap was considered and omitted here. Owned by the Hexalith.Builds maintainer.
status: open

### DW-151: [MEDIUM] No negative test proves a failing OCI validator or smoke aborts the publish -- gating relies entirely on `set -euo pipefail` in `publish-containers.sh` (present and functional), but every test runs the script with passing fake validate/smoke executables.

origin: migrated from legacy ledger ("Deferred from: code review of 3-12-multi-platform-eventstore-container-publishing-correction (2026-07-21)"), 2026-08-30
location: publish-containers.sh
reason: source_spec: `_bmad-output/implementation-artifacts/3-12-multi-platform-eventstore-container-publishing-correction.md` summary: [MEDIUM] No negative test proves a failing OCI validator or smoke aborts the publish -- gating relies entirely on `set -euo pipefail` in `publish-containers.sh` (present and functional), but every test runs the script with passing fake validate/smoke executables. evidence: Story 3.12 code review (verification-gap layer; edge-case-hunter confirmed pipefail is present). A regression changing `"$validator" ...` to `... || true`, capturing status in `$(...)`, or backgrounding it would publish a single-platform/digest-mismatched/dead-on-arm64 image with exit 0, and no current test observes the lost gating. Owned by the Hexalith.Builds maintainer.
status: open

### DW-152: [MEDIUM] Validator->smoke evidence schema contract is untested -- `oci_registry_validator.write_evidence` (producer) and `smoke_container_platforms._load_children` (consumer) are each asserted only against their own hand-written `oci-validation.json` fixtures.

origin: migrated from legacy ledger ("Deferred from: code review of 3-12-multi-platform-eventstore-container-publishing-correction (2026-07-21)"), 2026-08-30
location: oci-validation.json
reason: source_spec: `_bmad-output/implementation-artifacts/3-12-multi-platform-eventstore-container-publishing-correction.md` summary: [MEDIUM] Validator->smoke evidence schema contract is untested -- `oci_registry_validator.write_evidence` (producer) and `smoke_container_platforms._load_children` (consumer) are each asserted only against their own hand-written `oci-validation.json` fixtures. evidence: Story 3.12 code review (verification-gap layer). Renaming a child key (e.g. `digest`->`child_digest`) or changing the `platforms` shape on either side leaves both suites green while the real release breaks at smoke -- or silently skips a platform if the loader is simultaneously loosened. Owned by the Hexalith.Builds maintainer.
status: open

### DW-153: [LOW] The Builds-identity gate is behaviorally tested only for the SHA-mismatch branch; the repository-identity, authority-URL, and owner-allowlist branches in `domain-release.yml` are only substring-asserted, not provoked with negative env permutations.

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: code review of 3-12-multi-platform-eventstore-container-publishing-correction (2026-07-21)"), 2026-08-30
archived: 2026-09-18

### DW-154: [LOW] Redirect `Location` with an invalid or out-of-range port (e.g. `:99999`, `:abc`) makes `parsed.port` raise `ValueError` inside the redirect handler, which is not caught (only `URLError`/`TimeoutError` are) -- validator aborts with a raw traceback instead of a clean `unresolved-*` failure.

origin: migrated from legacy ledger ("Deferred from: code review of 3-12-multi-platform-eventstore-container-publishing-correction (2026-07-21)"), 2026-08-30
location: oci_registry_validator.py:41-71
reason: source_spec: `_bmad-output/implementation-artifacts/3-12-multi-platform-eventstore-container-publishing-correction.md` summary: [LOW] Redirect `Location` with an invalid or out-of-range port (e.g. `:99999`, `:abc`) makes `parsed.port` raise `ValueError` inside the redirect handler, which is not caught (only `URLError`/`TimeoutError` are) -- validator aborts with a raw traceback instead of a clean `unresolved-*` failure. evidence: Story 3.12 code review (edge-case-hunter) [`oci_registry_validator.py:41-71`]. Still fail-closed (aborts), but not the support-safe deterministic reason code the design advertises. Owned by the Hexalith.Builds maintainer.
status: open

### DW-155: [LOW] Several reachable fail-closed reason codes lack negative fixtures: `wrong-schema-version`, `wrong-child-schema-version`, `child-media-type-mismatch`, `unsupported-child/config-media-type`, `malformed-config-descriptor`, `config-digest-mismatch`, and the immutable-side `index-content-type-mismatch` / `immutable_body != tag_body` branches.

origin: migrated from legacy ledger ("Deferred from: code review of 3-12-multi-platform-eventstore-container-publishing-correction (2026-07-21)"), 2026-08-30
location: unsupported-child/config-media-type
reason: source_spec: `_bmad-output/implementation-artifacts/3-12-multi-platform-eventstore-container-publishing-correction.md` summary: [LOW] Several reachable fail-closed reason codes lack negative fixtures: `wrong-schema-version`, `wrong-child-schema-version`, `child-media-type-mismatch`, `unsupported-child/config-media-type`, `malformed-config-descriptor`, `config-digest-mismatch`, and the immutable-side `index-content-type-mismatch` / `immutable_body != tag_body` branches. evidence: Story 3.12 code review (verification-gap layer). Defense-in-depth for a supply-chain path; the headline reason codes are covered, these branches are not independently provoked. Owned by the Hexalith.Builds maintainer.
status: open

### DW-156: [LOW] Non-domain exceptions (OSError/TypeError from evidence/log file I/O, `path.read_bytes()`) can escape the `main()` handlers that catch only `ValidationError`/`AuthorityError`/`SmokeFailure`, emitting raw tracebacks; and support-safe log redaction (`_support_safe`) misses JSON-shaped secrets (`"password": "..."`) with 30-day evidence-artifact retention.

origin: migrated from legacy ledger ("Deferred from: code review of 3-12-multi-platform-eventstore-container-publishing-correction (2026-07-21)"), 2026-08-30
location: path.read_bytes
reason: source_spec: `_bmad-output/implementation-artifacts/3-12-multi-platform-eventstore-container-publishing-correction.md` summary: [LOW] Non-domain exceptions (OSError/TypeError from evidence/log file I/O, `path.read_bytes()`) can escape the `main()` handlers that catch only `ValidationError`/`AuthorityError`/`SmokeFailure`, emitting raw tracebacks; and support-safe log redaction (`_support_safe`) misses JSON-shaped secrets (`"password": "..."`) with 30-day evidence-artifact retention. evidence: Story 3.12 code review (blind-hunter). Both still fail-closed (exit != 0) and low-exposure today (smoke container carries only the non-secret JWT key), but neither matches the "deterministic support-safe" contract. Owned by the Hexalith.Builds maintainer.
status: open

### DW-157: Make `InformationLevelOnly_TracingChainStillComplete` exercise an actor logger that actually disables Debug logging instead of capturing every level and filtering the resulting list afterward.

origin: migrated from legacy ledger ("Deferred from: Story 2.10 Tier 1 logging regression unblock (2026-07-21)"), 2026-08-30
location: InformationLevelOnly_TracingChainStillComplete
reason: source_spec: `_bmad-output/implementation-artifacts/spec-2-10-unblock-server-logging-regressions.md` summary: Make `InformationLevelOnly_TracingChainStillComplete` exercise an actor logger that actually disables Debug logging instead of capturing every level and filtering the resulting list afterward. evidence: Review confirmed the pre-existing test's `TestLogger<T>.IsEnabled` always returns true, so it cannot detect incorrect runtime gating through `IsEnabled(Debug)` even though its post-capture assertions exclude Debug entries; this limitation predates and is not caused by the pooled-state capture correction.
status: done 2026-11-25
resolution: Set the actor capture logger minimum to Information and verify the correlation chain without filtering debug output afterward.

### DW-158: Validate `DomainServiceOptions.MaxEventsPerResult` and `MaxEventSizeBytes` bounds during startup instead of allowing zero or negative limits to reject otherwise valid responses at invocation time.

status: done 2026-11-14
origin: migrated from legacy ledger ("Deferred from: code review of 1-20-owner-approved-parity-closure-and-runtime-pin (2026-07-22, runtime/unit chunk)"), 2026-08-30
archived: 2026-11-23

### DW-159: [MEDIUM] `InboundBearerForwardingHandler` appends `Authorization` with a bare `TryAddWithoutValidation` and no preceding `Headers.Remove(...)` — the exact append-not-replace anti-pattern AD-18 exists to eliminate, sitting in the same outbound handler chain as the platform handler that deliberately does Remove-then-add. It also coerces the multi-valued `Request.Headers.Authorization` (`StringValues`) to `string?`, so a caller sending two `Authorization` headers is forwarded as one comma-joined value.

origin: migrated from legacy ledger ("Deferred from: code review of 2-5-dedicated-external-tenants-api-host (2026-07-26)"), 2026-08-30
location: references/Hexalith.Tenants/src/Hexalith.Tenants.Api/Services/InboundBearerForwardingHandler.cs:14
reason: source_spec: `_bmad-output/implementation-artifacts/2-5-dedicated-external-tenants-api-host.md` summary: [MEDIUM] `InboundBearerForwardingHandler` appends `Authorization` with a bare `TryAddWithoutValidation` and no preceding `Headers.Remove(...)` — the exact append-not-replace anti-pattern AD-18 exists to eliminate, sitting in the same outbound handler chain as the platform handler that deliberately does Remove-then-add. It also coerces the multi-valued `Request.Headers.Authorization` (`StringValues`) to `string?`, so a caller sending two `Authorization` headers is forwarded as one comma-joined value. evidence: Story 2.5 code review (blind-hunter) [`references/Hexalith.Tenants/src/Hexalith.Tenants.Api/Services/InboundBearerForwardingHandler.cs:14`], contrast `src/Hexalith.EventStore.Client/Handlers/DaprServiceInvocationHandler.cs:12-17`. The file is untouched by patch commit `846f988a` and the Api host sets no default `Authorization` on its gateway client today, so this is latent, not live; it becomes live the moment anything configures a default `Authorization` (as the sibling UI host already does via `AddFrontComposerGatewayAuthorization()`). The only test for this handler covers the single-value case. Owned by the Hexalith.Tenants maintainer.
status: open

### DW-160: [LOW] `DAPR_API_TOKEN` is read raw with no trim or normalization, so a mounted secret carrying a trailing newline, or a whitespace-only value, is forwarded verbatim to the sidecar; the platform handler's `apiToken is { Length: > 0 }` test passes for `" "`.

origin: migrated from legacy ledger ("Deferred from: code review of 2-5-dedicated-external-tenants-api-host (2026-07-26)"), 2026-08-30
location: references/Hexalith.Tenants/src/Hexalith.Tenants.Api/Program.cs:69
reason: source_spec: `_bmad-output/implementation-artifacts/2-5-dedicated-external-tenants-api-host.md` summary: [LOW] `DAPR_API_TOKEN` is read raw with no trim or normalization, so a mounted secret carrying a trailing newline, or a whitespace-only value, is forwarded verbatim to the sidecar; the platform handler's `apiToken is { Length: > 0 }` test passes for `" "`. evidence: Story 2.5 code review (edge-case-hunter) [`references/Hexalith.Tenants/src/Hexalith.Tenants.Api/Program.cs:69`]. Pre-existing: identical to the deleted `DaprAppIdHandler`'s `!string.IsNullOrEmpty` behavior, so not caused by this patch. Owned by the Hexalith.Tenants maintainer.
status: open

### DW-161: [LOW] The DAPR API token is captured by value at registration time, so a token rotated at runtime (secret remount, config reload) stays stale until process restart; an `IOptionsMonitor`-based handler factory would pick up rotations.

status: done 2026-11-14
origin: migrated from legacy ledger ("Deferred from: code review of 2-5-dedicated-external-tenants-api-host (2026-07-26)"), 2026-08-30
archived: 2026-11-23

### DW-162: [LOW] `DaprServiceInvocationExtension_ReplacesUntrustedRoutingHeaders` builds a synthetic named client `"dapr"` that no Tenants production code registers, so it exercises zero Tenants code and only re-tests EventStore platform behavior; the rename traded the Tenants suite's only test of Tenants-owned outbound routing for a third copy of a platform test.

origin: migrated from legacy ledger ("Deferred from: code review of 2-5-dedicated-external-tenants-api-host (2026-07-26)"), 2026-08-30
location: references/Hexalith.Tenants/tests/Hexalith.Tenants.IntegrationTests/TenantsApiGatewayHandlerTests.cs:134
reason: source_spec: `_bmad-output/implementation-artifacts/2-5-dedicated-external-tenants-api-host.md` summary: [LOW] `DaprServiceInvocationExtension_ReplacesUntrustedRoutingHeaders` builds a synthetic named client `"dapr"` that no Tenants production code registers, so it exercises zero Tenants code and only re-tests EventStore platform behavior; the rename traded the Tenants suite's only test of Tenants-owned outbound routing for a third copy of a platform test. evidence: Story 2.5 code review (blind-hunter + verification-gap) [`references/Hexalith.Tenants/tests/Hexalith.Tenants.IntegrationTests/TenantsApiGatewayHandlerTests.cs:134`]. Near-duplicate of `tests/Hexalith.EventStore.Client.Tests/Registration/DaprServiceInvocationRegistrationTests.cs` and `.../Handlers/DaprServiceInvocationHandlerTests.cs`, whose upstream versions are stronger (they inject the conflicting value through an outer handler — the actual AD-18 threat — rather than host-owned `DefaultRequestHeaders`). Test-quality only; the real-chain assertions survive in the sibling test at the same file. Owned by the Hexalith.Tenants maintainer.
status: open

### DW-163: [MEDIUM] AD-18 is opt-in and fail-open at the platform seam — `AddEventStoreGatewayClient` registers no routing-header handler, so a host that omits the separate `AddEventStoreDaprServiceInvocation` call silently gets no `dapr-app-id`/`dapr-api-token` ownership with no compile-time error, no startup validation and no runtime diagnostic. Same fail-open shape as the `ApiScope` trap already on record. Harden the platform so the seam fails closed (or emits a startup diagnostic) rather than relying on per-host convention plus source-text guard tests.

origin: migrated from legacy ledger ("Deferred from: code review of 2-5-dedicated-external-tenants-api-host (2026-07-26)"), 2026-08-30
location: src/Hexalith.EventStore.Client/Registration/EventStoreServiceCollectionExtensions.cs:43-48
reason: source_spec: `_bmad-output/implementation-artifacts/2-5-dedicated-external-tenants-api-host.md` summary: [MEDIUM] AD-18 is opt-in and fail-open at the platform seam — `AddEventStoreGatewayClient` registers no routing-header handler, so a host that omits the separate `AddEventStoreDaprServiceInvocation` call silently gets no `dapr-app-id`/`dapr-api-token` ownership with no compile-time error, no startup validation and no runtime diagnostic. Same fail-open shape as the `ApiScope` trap already on record. Harden the platform so the seam fails closed (or emits a startup diagnostic) rather than relying on per-host convention plus source-text guard tests. evidence: Story 2.5 code review (blind-hunter + acceptance-auditor) [`src/Hexalith.EventStore.Client/Registration/EventStoreServiceCollectionExtensions.cs:43-48` registers only `ICommandStatusLocationBuilder` and the typed client; the handler is added exclusively at line 63]. Owner decision 2026-07-26: out of Story 2.5 scope (that story reviews the Tenants host boundary, not platform design) — carry as a dedicated Hexalith.EventStore platform hardening story. Note `project-context.md:46` currently misstates this wiring as "wired by `AddEventStoreGatewayClient`"; that text is corrected under Story 2.5.
status: done 2026-11-25
resolution: Validate the typed gateway HTTP pipeline when it uses the configured Dapr endpoint and warn for the ambiguous default local port. Verify fixed and dynamic registration and direct gateway compatibility.

### DW-164: [LOW] `SampleApiLaunchSettingsTests.ExtractBlock` matches an LF-only marker (`";\n\nif (security is not null)"`) against `src/Hexalith.EventStore.AppHost/Program.cs`, so the test fails on any working tree where that file is checked out or rewritten with CRLF line endings. Make the marker line-ending agnostic (normalize the text, or match on a CRLF-tolerant pattern) the way the sibling `TenantsApiLaunchSettingsTests` does with its `#endif` marker.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of 2-5-dedicated-external-tenants-api-host (2026-07-26)"), 2026-08-30
archived: 2026-09-18

### DW-165: [MEDIUM] A `304` carrying `Lifecycle: Degraded` renders a normal `Ready` surface, while the identical evidence on a `200` renders `Degraded` — the same authoritative "projection degraded" claim produces two different user-visible surfaces depending only on cache validation.

origin: migrated from legacy ledger ("Deferred from: code review of 2-6-tenants-ui-client-library-alignment-and-ux-evidence (2026-07-26)"), 2026-08-30
location: references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs:1169
reason: source_spec: `_bmad-output/implementation-artifacts/2-6-tenants-ui-client-library-alignment-and-ux-evidence.md` summary: [MEDIUM] A `304` carrying `Lifecycle: Degraded` renders a normal `Ready` surface, while the identical evidence on a `200` renders `Degraded` — the same authoritative "projection degraded" claim produces two different user-visible surfaces depending only on cache validation. evidence: Story 2.6 code review (blind-hunter + edge-case-hunter) [`references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs:1169`]. On 200 the five call sites return `*.Degraded(...)` on `IsDegraded == true`; on 304 `ResolveNotModifiedFreshness` routes into `ResolveFreshness`, which returns `Unknown`, and every `Resolve*KindForFreshness` mapping collapses non-`Stale` to `Ready`/`Empty`. Pre-existing: the pre-diff predicate `metadata?.IsDegraded == true || metadata?.IsStale is not null` also routed a degraded 304 into `ResolveFreshness` for the same `Unknown` result, so the diff does not cause it. Reachable through the shipped client, which maps a degraded 304 to `IsDegraded = true` at `src/Hexalith.EventStore.Client/Gateway/EventStoreGatewayClient.cs:154-166`. Newly relevant because the diff added a theory that pins `Degraded -> TenantDetailSurfaceKind.Ready` as expected behaviour. Owned by the Hexalith.Tenants maintainer.
status: open

### DW-166: [LOW] `IsTenantManagementApiRoute` hardcodes the `api/tenants`, `api/users`, and `api/global-administrators` prefixes with no shared constant or link to the attribute that declares them, so the guard goes blind if the REST base changes.

origin: migrated from legacy ledger ("Deferred from: code review of 2-6-tenants-ui-client-library-alignment-and-ux-evidence (2026-07-26)"), 2026-08-30
location: api/tenants
reason: source_spec: `_bmad-output/implementation-artifacts/2-6-tenants-ui-client-library-alignment-and-ux-evidence.md` summary: [LOW] `IsTenantManagementApiRoute` hardcodes the `api/tenants`, `api/users`, and `api/global-administrators` prefixes with no shared constant or link to the attribute that declares them, so the guard goes blind if the REST base changes. evidence: Story 2.6 code review (blind-hunter + edge-case-hunter + verification-gap) [`references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs:559`]. Verified correct for today's surface: all 17 `[RestRoute]` templates in `src/Hexalith.Tenants.Contracts` hang off `[assembly: RestApi("api/tenants", ...)]` at `src/Hexalith.Tenants.Api/RestApiAssemblyInfo.cs:5`, plus absolute `~/api/users/{userId}/tenants` and `~/api/global-administrators`. The prefix is an attribute argument, so a change there silently defeats the matcher. Low impact because the preceding `ControllerActionDescriptor` check already catches every generated controller — the route matcher only adds value against hand-written minimal APIs, and shapes like `api/v1/tenants` or `api/tenant-configuration/...` escape it regardless. Owned by the Hexalith.Tenants maintainer.
status: open

### DW-167: [LOW] Deleting the UI source-marker scan leaves marker enforcement for the Tenants UI host running only in the EventStore repository's test suite, so the Tenants repo's own CI can no longer enforce it standalone.

origin: migrated from legacy ledger ("Deferred from: code review of 2-6-tenants-ui-client-library-alignment-and-ux-evidence (2026-07-26)"), 2026-08-30
location: references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs
reason: source_spec: `_bmad-output/implementation-artifacts/2-6-tenants-ui-client-library-alignment-and-ux-evidence.md` summary: [LOW] Deleting the UI source-marker scan leaves marker enforcement for the Tenants UI host running only in the EventStore repository's test suite, so the Tenants repo's own CI can no longer enforce it standalone. evidence: Story 2.6 code review (blind-hunter + edge-case-hunter + verification-gap + acceptance-auditor). The diff removed the `forbiddenMarkers` array from `references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs`. Mitigation verified: `tests/Hexalith.EventStore.DomainService.Tests/DomainModuleAuthoringGuardrailTests.cs:119-135` retains every deleted marker plus `AddMvc(`/`AddMvcCore(`, and scans `references/Hexalith.Tenants/src/Hexalith.Tenants.UI` at line 621. Residual gap: within the Tenants repo alone, `builder.Services.AddControllers()` plus `app.MapControllers()` with no controller type declared passes all three replacement tests (no controller types to reflect over, no `ControllerActionDescriptor` endpoints to enumerate). Split ownership between Hexalith.EventStore and the Hexalith.Tenants maintainer.
status: open

### DW-168: [LOW] Two guardrail tests were promoted into behaviours that no longer fit the Tier-1 unit tier — one boots a full Blazor Server host via `WebApplicationFactory`, the other spawns two `dotnet msbuild` child processes — inside a project the Tenants CI runs in its unit lane.

origin: migrated from legacy ledger ("Deferred from: code review of 2-6-tenants-ui-client-library-alignment-and-ux-evidence (2026-07-26)"), 2026-08-30
location: references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs:224
reason: source_spec: `_bmad-output/implementation-artifacts/2-6-tenants-ui-client-library-alignment-and-ux-evidence.md` summary: [LOW] Two guardrail tests were promoted into behaviours that no longer fit the Tier-1 unit tier — one boots a full Blazor Server host via `WebApplicationFactory`, the other spawns two `dotnet msbuild` child processes — inside a project the Tenants CI runs in its unit lane. evidence: Story 2.6 code review (verification-gap) [`references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs:224` and `:500`]. `tests/Hexalith.Tenants.UI.Tests` is listed in the Tenants `.github/workflows/ci.yml` Tier-1 unit list, while every other `WebApplicationFactory` usage in that repository lives in `tests/Hexalith.Tenants.IntegrationTests`. The unit tier now depends on an installed SDK on `PATH`, a valid restore, and the exact five-levels-up `ProjectRoot()` layout at test runtime. Owned by the Hexalith.Tenants maintainer.
status: open

### DW-169: [RESOLVED 2026-07-27] Platform prerequisite — preserve `ReadModelFreshnessState` as the independent threshold/age view and introduce the existing `ProjectionLifecycleState` alongside it in consumer UI snapshots/rows, so `Rebuilding`, `Degraded`, `Unavailable`, and `LocalOnly` receive distinct canonical treatment without corrupting freshness semantics.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of 2-6-tenants-ui-client-library-alignment-and-ux-evidence (2026-07-26, D3 owner decision)"), 2026-08-30
archived: 2026-09-18

### DW-170: [MEDIUM] Active CI operator documentation still names the superseded Hexalith.Builds release SHA and is not guarded against drifting from the immutable release pin.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of 2-6-tenants-ui-client-library-alignment-and-ux-evidence (2026-07-26, D3 owner decision)"), 2026-08-30
archived: 2026-09-18

### DW-171: [HIGH] `EnrichRowsAsync` publishes member/owner counts as `TenantCountValue.Known(...)` from a detail payload that `LoadTenantDetailAsync` returns raw — no tenant-identity check, no `Members` null guard, no `IsDegraded` check. A detail projection returning the wrong tenant attributes another tenant's member and owner counts to the row; a payload omitting `members` throws `NullReferenceException` that escapes the gateway into the Blazor render.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of 2-6-tenants-ui-client-library-alignment-and-ux-evidence (2026-07-26, second pass)"), 2026-08-30
archived: 2026-09-18

### DW-172: [HIGH] A single row's detail-enrichment failure with any status outside `{403,404,503}` unwinds past the already-successful list fetch and maps the whole page to `TenantListSurfaceKind.Error`. The most reachable trigger is the client's own `EventStoreGatewayException(200, "Query response did not contain a payload.")`.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of 2-6-tenants-ui-client-library-alignment-and-ux-evidence (2026-07-26, second pass)"), 2026-08-30
archived: 2026-09-18

### DW-173: [MEDIUM] Non-`EventStoreGatewayException` failures escape four of the six public read methods. `GetTenantAsync` and `GetConfigurationProjectionProofAsync` have a generic `catch (Exception)`; the user-tenants, global-admins, audit and list paths do not, so an unhandled exception crashes the interactive Blazor circuit instead of degrading.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of 2-6-tenants-ui-client-library-alignment-and-ux-evidence (2026-07-26, second pass)"), 2026-08-30
archived: 2026-09-18

### DW-174: [MEDIUM] Three further 304 evidence asymmetries beyond the `Degraded` one already on record: a 304 carrying no lifecycle evidence re-affirms the previous claim (so `Current` survives indefinitely where the identical 200 yields `Unknown`); per-row `Freshness` is never rewritten on any 304 branch, so row badges contradict the surface banner; and a `Degraded` surface cannot be cleared by refreshing because the server ETag is content-derived and does not change when only lifecycle recovers.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of 2-6-tenants-ui-client-library-alignment-and-ux-evidence (2026-07-26, second pass)"), 2026-08-30
archived: 2026-09-18

### DW-175: [MEDIUM] `ResolveTenantListKindForFreshness` lacks the surface-kind whitelist its three siblings open with, so an `Error`, `Unauthorized` or `Loading` previous falls through to `previous.Rows.Count == 0 ? Empty : Ready` — the surface would assert "you have no tenants" on top of a failed or denied read.

origin: migrated from legacy ledger ("Deferred from: code review of 2-6-tenants-ui-client-library-alignment-and-ux-evidence (2026-07-26, second pass)"), 2026-08-30
location: references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs:1267-1283
reason: source_spec: `_bmad-output/implementation-artifacts/2-6-tenants-ui-client-library-alignment-and-ux-evidence.md` summary: [MEDIUM] `ResolveTenantListKindForFreshness` lacks the surface-kind whitelist its three siblings open with, so an `Error`, `Unauthorized` or `Loading` previous falls through to `previous.Rows.Count == 0 ? Empty : Ready` — the surface would assert "you have no tenants" on top of a failed or denied read. evidence: Story 2.6 second-pass code review (edge-case-hunter) [`references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs:1267-1283` versus `:1185`, `:1207`, `:1229`]. Currently unreachable because `TenantListSnapshot.Error()` and `.Unauthorized()` both set `ETag = null` (`State/TenantList/TenantListSnapshot.cs:73-94`) so no 304 can follow, but the resolver itself carries no guard and the gateway is the reusable seam. Latent rather than live.
status: open

### DW-176: [MEDIUM] `ReadModelFreshnessState.Aging` is absent from the mutation-blocking set. `TenantLifecycleAvailabilityInput.Evaluate` blocks on `Freshness is Stale or Unknown`, so once the deferred persisted-projection-age work makes `Aging` reachable, aging read-model evidence will silently *permit* tenant enable/disable mutations — the opposite of the AD-15 posture applied to `Unknown` and `Stale`.

origin: migrated from legacy ledger ("Deferred from: code review of 2-6-tenants-ui-client-library-alignment-and-ux-evidence (2026-07-26, second pass)"), 2026-08-30
location: references/Hexalith.Tenants/src/Hexalith.Tenants.UI/State/TenantDetail/TenantLifecycleAvailability.cs:42
reason: source_spec: `_bmad-output/implementation-artifacts/2-6-tenants-ui-client-library-alignment-and-ux-evidence.md` summary: [MEDIUM] `ReadModelFreshnessState.Aging` is absent from the mutation-blocking set. `TenantLifecycleAvailabilityInput.Evaluate` blocks on `Freshness is Stale or Unknown`, so once the deferred persisted-projection-age work makes `Aging` reachable, aging read-model evidence will silently *permit* tenant enable/disable mutations — the opposite of the AD-15 posture applied to `Unknown` and `Stale`. evidence: Story 2.6 second-pass code review (blind-hunter) [`references/Hexalith.Tenants/src/Hexalith.Tenants.UI/State/TenantDetail/TenantLifecycleAvailability.cs:42`]. `ResolveFreshness` cannot currently emit `Aging` (`ProjectionLifecycleState` has no `Aging` member and the switch maps everything unmatched to `Unknown`), yet `Aging` branches already exist in `Components/Shared/TruthStateBadge.razor:37,45` with tests at `Components/TruthStateBadgeTests.cs:21` and `State/TenantLifecycleAvailabilityTests.cs:62`. Directly coupled to the existing D6 read-model freshness handoff and to the D3 platform deferral recorded above — close this together with them. Split ownership between Hexalith.EventStore (freshness model) and the Hexalith.Tenants maintainer (gate).
status: open

### DW-177: [LOW] A search term containing any control character is silently nulled by `CanonicalizeListRequest`, so the gateway returns an unfiltered full list with `Notice = None` while the user's search box still shows their query — the grid renders every tenant on the page as if it matched.

origin: migrated from legacy ledger ("Deferred from: code review of 2-6-tenants-ui-client-library-alignment-and-ux-evidence (2026-07-26, second pass)"), 2026-08-30
location: references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs:550-552
reason: source_spec: `_bmad-output/implementation-artifacts/2-6-tenants-ui-client-library-alignment-and-ux-evidence.md` summary: [LOW] A search term containing any control character is silently nulled by `CanonicalizeListRequest`, so the gateway returns an unfiltered full list with `Notice = None` while the user's search box still shows their query — the grid renders every tenant on the page as if it matched. evidence: Story 2.6 second-pass code review (edge-case-hunter) [`references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs:550-552`, taken with the plain cursor branch at `:499-501`]. `TenantsWorkspace.ApplyVisibleRows` (`TenantsWorkspace.razor:611-640`) applies only status and sort client-side, never the search term. Every other search failure sets `TenantListReason.SearchUnavailable` via `FallBackFromSearchAsync:769-773`, a notice the UI does render (`TenantsWorkspace.razor:376`) — this path should do the same.
status: open

### DW-178: [LOW] Test-quality cluster in `TenantQueryGatewayTests.cs`, all pre-existing: two tests pass only because the stub's `Queue<object>` underflows (`InvalidOperationException` is absorbed by a catch-all, and is separately on `IsSearchAvailabilityFailure`'s swallow list, so any under-enqueued search test silently asserts the fallback path); the fixture string `"index-only content that must never render"` is asserted nowhere; `TenantDetailSnapshot.ErrorMessage` has zero consumers in the UI so its sanitization assertions run against a tenant id; the French resource values `"Administrateurs globaux charges"` and `"Donnees d'administrateurs globaux perimees"` are missing accents and the test pins the wrong expected value; and two composition tests couple CI to documentation prose and to one exact workflow substring.

origin: migrated from legacy ledger ("Deferred from: code review of 2-6-tenants-ui-client-library-alignment-and-ux-evidence (2026-07-26, second pass)"), 2026-08-30
location: TenantQueryGatewayTests.cs
reason: source_spec: `_bmad-output/implementation-artifacts/2-6-tenants-ui-client-library-alignment-and-ux-evidence.md` summary: [LOW] Test-quality cluster in `TenantQueryGatewayTests.cs`, all pre-existing: two tests pass only because the stub's `Queue<object>` underflows (`InvalidOperationException` is absorbed by a catch-all, and is separately on `IsSearchAvailabilityFailure`'s swallow list, so any under-enqueued search test silently asserts the fallback path); the fixture string `"index-only content that must never render"` is asserted nowhere; `TenantDetailSnapshot.ErrorMessage` has zero consumers in the UI so its sanitization assertions run against a tenant id; the French resource values `"Administrateurs globaux charges"` and `"Donnees d'administrateurs globaux perimees"` are missing accents and the test pins the wrong expected value; and two composition tests couple CI to documentation prose and to one exact workflow substring. evidence: Story 2.6 second-pass code review (blind-hunter, corroborated by verification-gap) [`references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Services/Gateways/TenantQueryGatewayTests.cs:501`, `:2074`, `:2092`, `:2223`; `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Resources/TenantsResources.fr.resx:2617` and `:2623`; `references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs:357` and `:472`]. The accent defect is locked in: fixing the resx now breaks the test.
status: open

### DW-179: [HIGH] Mutation-gate fail-open in the ratified 2.11 consumer logic — the tenant correction surface enables a mutation that `ProjectionLifecyclePolicy.CanMutate` denies. `CanMutate` requires `provenance == ProjectionBacked && lifecycle == Current`, but `ResolveFreshness` also returns `Current` on the legacy fall-through (`Lifecycle == Unknown` with `IsStale == false`). `TenantCorrectionStartIntent` gates only on `Freshness is Current`, so a producer emitting no lifecycle header but legacy `IsStale: false` unlocks a correction the platform policy forbids.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of 2-6-tenants-ui-client-library-alignment-and-ux-evidence (2026-07-26, second pass — routed to Story 2.11)"), 2026-08-30
archived: 2026-09-18

### DW-180: [MEDIUM] Local build environment hazard, not a code defect — package-mode builds on this workstation block indefinitely on an interactive NuGet credential prompt, and orphaned MSBuild worker nodes accumulate until new builds wedge on reuse. Any unattended run that reaches package mode (bmad-loop dev session, local CI, release rehearsal) hangs silently and presents as "still running" rather than failing.

origin: migrated from legacy ledger ("Deferred from: code review of 2-6-tenants-ui-client-library-alignment-and-ux-evidence (2026-07-26, second pass — routed to Story 2.11)"), 2026-08-30
location: Hexalith.Builds.slnx
reason: source_spec: `_bmad-output/implementation-artifacts/2-6-tenants-ui-client-library-alignment-and-ux-evidence.md` summary: [MEDIUM] Local build environment hazard, not a code defect — package-mode builds on this workstation block indefinitely on an interactive NuGet credential prompt, and orphaned MSBuild worker nodes accumulate until new builds wedge on reuse. Any unattended run that reaches package mode (bmad-loop dev session, local CI, release rehearsal) hangs silently and presents as "still running" rather than failing. evidence: Observed directly during the Story 2.6 second-pass review, 2026-07-26. A `dotnet build -c Release` of `Hexalith.Tenants.UI.Tests` accumulated 2h36m elapsed against 7 seconds of CPU, parked in `futex_wait_queue` with `NuGet.Credentials.dll` open; a separate `dotnet restore Hexalith.Builds.slnx --interactive` sat 5h06m in state `Sl+` (terminal foreground, awaiting input). 119 orphaned `MSBuild.dll --nodemode` processes were alive, load average 37.88; after clearing them the same test project built in 7.03s. Mitigations that worked: Debug source mode with `-p:UseHexalithProjectReferences=true -p:HexalithMemoriesFromSource=false -p:HexalithCommonsFromSource=false --no-restore -nodeReuse:false`. Note `-p:HexalithCommonsFromSource=false` is required — otherwise source-built `Hexalith.Commons.UniqueIds` 3.82.0 collides with the cached 2.28.2 package and the build fails `CS1704`. Suggested durable fixes: a non-interactive credential default (`NUGET_CREDENTIALPROVIDER_*`) and `-nodeReuse:false` in local build guidance. Owned by Hexalith.EventStore tooling.
status: open

### DW-181: [MEDIUM] Four legacy Fluent v4 / FAST tokens survive in three Tenants UI stylesheets, so the "accent" callout treatment never tracks the active theme. `hexalith-ux-instructions.md` forbids `--accent-*` and `--neutral-foreground-*` outright — they belong to the previous major version and do not resolve under Fluent V5, so every occurrence falls through to its system-colour fallback and renders `LinkText` / `GrayText` in every theme with the intended accent silently absent. The UX instruction's own escape hatch requires these files to be tracked as an explicit, allowlisted migration backlog rather than silently exempted; this entry is that tracking. Migrate each to a Fluent 2 design token (or a Fluent primitive) and keep the `@media (forced-colors: active)` fallbacks.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: focused UX acceptance review of 2-6-tenants-ui-client-library-alignment-and-ux-evidence (2026-07-26, Sally)"), 2026-08-30
archived: 2026-09-18

### DW-182: [HIGH] Member, configuration, metadata, tenant-lifecycle, and global-administrator projection gates still accept `Freshness == Current` without requiring projection-confirmed lifecycle/provenance, so legacy-current/unknown-lifecycle responses can arm mutations outside the correction-start surface.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of 2-11-query-provenance-consumption-in-generated-rest-and-tenants (2026-07-27)"), 2026-08-30
archived: 2026-09-18

### DW-183: [MEDIUM] No blocking CI job restores, builds, or tests the Debug/source dependency lane, so the source half of Story 2.12's new Gateway conditional is never evaluated by an automated gate. A broken or renamed EventStore source path in the conditional `ProjectReference` surfaces only when a developer runs source mode locally.

origin: migrated from legacy ledger ("Deferred from: code review of 2-12-tenants-runtime-identity-adoption-and-package-mode-validation (2026-07-28)"), 2026-08-30
location: references/Hexalith.Tenants/Directory.Build.props:53-56
reason: source_spec: `_bmad-output/implementation-artifacts/2-12-tenants-runtime-identity-adoption-and-package-mode-validation.md` summary: [MEDIUM] No blocking CI job restores, builds, or tests the Debug/source dependency lane, so the source half of Story 2.12's new Gateway conditional is never evaluated by an automated gate. A broken or renamed EventStore source path in the conditional `ProjectReference` surfaces only when a developer runs source mode locally. evidence: Story 2.12 code review (verification-gap), verified 2026-07-28. `references/Hexalith.Tenants/Directory.Build.props:53-56` defaults `UseHexalithProjectReferences` to `false` in every unset case; `references/Hexalith.Builds/.github/workflows/domain-ci.yml:163/167/187/222` runs restore, build, and test without ever passing `-p:UseHexalithProjectReferences=true`; the only Tenants hit for that property outside tests is `scripts/publish-partial-release.sh:42`, which sets it `false`. The two tests that do evaluate both modes (`TenantsUiCompositionTests.cs:420`, `TenantsApiStructuralTests.cs:40`) target the UI and Api projects, neither of which has an edge to `src/Hexalith.Tenants`, and the latter runs in the aspire tier with `continue-on-error` defaulting to `true`. The new `PackageGovernanceTests` host rule does run blocking, but it is mode-independent XML text, so "green in both modes" carries no mode-specific information. Suggested durable fix: a `[Theory(true/false)]` over `src/Hexalith.Tenants/Hexalith.Tenants.csproj` asserting `type: project` in source mode and `type: package` in package mode, reusing the existing `ReadResolvedDependencyValuesAsync` helper. Owned by the Hexalith.Tenants maintainer.
status: open

### DW-184: [MEDIUM] Nothing durably detects EventStore gitlink drift away from a validated commit, nor a wrong-but-resolvable `HexalithEventStoreVersion`. The amended AC2/AC3 identity gate exists only as hand-run scripts in a SHA-named evidence directory, invoked by no workflow and no test. The approved sprint change proposal placed the Tenants CI reachability check out of scope as a candidate follow-up; this entry is that tracking.

origin: migrated from legacy ledger ("Deferred from: code review of 2-12-tenants-runtime-identity-adoption-and-package-mode-validation (2026-07-28)"), 2026-08-30
location: evidence/story-2-12/578770679b9d…/
reason: source_spec: `_bmad-output/implementation-artifacts/2-12-tenants-runtime-identity-adoption-and-package-mode-validation.md` summary: [MEDIUM] Nothing durably detects EventStore gitlink drift away from a validated commit, nor a wrong-but-resolvable `HexalithEventStoreVersion`. The amended AC2/AC3 identity gate exists only as hand-run scripts in a SHA-named evidence directory, invoked by no workflow and no test. The approved sprint change proposal placed the Tenants CI reachability check out of scope as a candidate follow-up; this entry is that tracking. evidence: Story 2.12 code review (verification-gap), verified 2026-07-28. A repo-wide grep for `ac2-guard`, `analyze-assets`, and `setup-lane` outside `evidence/story-2-12/578770679b9d…/` returns nothing. Tenants CI's only submodule handling is `Github/initialize-build/action.yml` → `git -c submodule.recurse=false submodule update --init`, which fails only when a gitlink is *unfetchable* — a commit on an unmerged feature branch initializes, restores, and passes every job while violating AC2's reachability requirement. On the producer side, `references/Hexalith.Builds/Tools/test-authoritative-package-catalog.ps1:70-91` asserts only catalog membership and non-blankness and never queries a feed (`validate-central-package-versions.ps1` has zero `nuget.org` occurrences), so an unpublished version is caught only by breaking a downstream repository — which already happened once with `999.1.20-proof.fa2d1c9910f8` — and a published-but-wrong version is caught nowhere. The risk is not hypothetical: the umbrella gitlink left the accepted SHA within a day, inside this story's own final commit (see the corresponding `[Review][Decision]` item in the story). Suggested durable fixes: promote `ac2-guard.sh` into `references/Hexalith.Tenants/scripts/` and call it from a Tenants CI step; extend the Builds catalog test with a flat-container existence check reusing the pattern at `Github/publish-containers/publication_preflight.py:402`. Owned by the Hexalith.Tenants and Hexalith.Builds maintainers.
status: open

### DW-185: [MEDIUM] The retained `578770679b9d…` lane logs were produced by the pre-fix `ac2-guard.sh` and are committed beside the post-fix script, with no marker distinguishing them. The guard's stdout format is unchanged by the 2026-07-28 hardening, so `logs/ac2-guard-{src,pkg}-lane.log` is byte-identical to what the corrected script would print; an auditor cannot tell "assertion 5 ran correctly" from "assertion 5 was a tautology".

origin: migrated from legacy ledger ("Deferred from: delta code review of 2-12-tenants-runtime-identity-adoption-and-package-mode-validation (2026-07-28)"), 2026-08-30
location: ac2-guard.sh
reason: source_spec: `_bmad-output/implementation-artifacts/2-12-tenants-runtime-identity-adoption-and-package-mode-validation.md` summary: [MEDIUM] The retained `578770679b9d…` lane logs were produced by the pre-fix `ac2-guard.sh` and are committed beside the post-fix script, with no marker distinguishing them. The guard's stdout format is unchanged by the 2026-07-28 hardening, so `logs/ac2-guard-{src,pkg}-lane.log` is byte-identical to what the corrected script would print; an auditor cannot tell "assertion 5 ran correctly" from "assertion 5 was a tautology". evidence: Story 2.12 delta code review (blind-hunter + verification-gap + acceptance-auditor), verified 2026-07-28. The receipt states the limitation in prose but the artifact pair carries no marker. `logs/pkg-assets.txt` is the honest counter-example — it lacks the new `invocation:` line, which does reveal its provenance. Deferred because the SHA is superseded by `f9e51c66…`, whose logs were produced by the corrected scripts. Suggested durable fix: have the lane scripts print their own sha256 into their output so a log always identifies the instrument that produced it.
status: open

### DW-186: [LOW] `ac3-catalog.txt`'s line-oriented grep cannot fail for `Hexalith.EventStore.RestApi.Generators`, whose `Condition` sits on an XML continuation line, and no durable guard asserts `PackageReference` conditions outside the domain host.

origin: migrated from legacy ledger ("Deferred from: delta code review of 2-12-tenants-runtime-identity-adoption-and-package-mode-validation (2026-07-28)"), 2026-08-30
location: logs/ac3-catalog.txt:81
reason: source_spec: `_bmad-output/implementation-artifacts/2-12-tenants-runtime-identity-adoption-and-package-mode-validation.md` summary: [LOW] `ac3-catalog.txt`'s line-oriented grep cannot fail for `Hexalith.EventStore.RestApi.Generators`, whose `Condition` sits on an XML continuation line, and no durable guard asserts `PackageReference` conditions outside the domain host. evidence: Story 2.12 delta code review (blind-hunter), verified 2026-07-28 at `logs/ac3-catalog.txt:81`. The condition genuinely exists in `src/Hexalith.Tenants.Api/Hexalith.Tenants.Api.csproj`, and the AC4 host rule reads effective conditions for `src/Hexalith.Tenants/Hexalith.Tenants.csproj`; but `No_EventStore_project_reference_is_reachable_in_package_mode` checks conditions only on `ProjectReference` items, checking `PackageReference` items solely for local version authority. Suggested durable fix: extend that rule to assert the complementary package condition on every owned project, not only the host.
status: open

### DW-187: [LOW] `setup-lane.sh` hardcodes one developer's Hexalith workspace as `REFS` and its new safety allowlist confines destinations to `/home/*/tmp-story-2-12/*`, so the already-deferred "promote `ac2-guard.sh` into Tenants CI" item cannot be executed as written — the lane the guard depends on cannot be created by that CI without editing the script.

origin: migrated from legacy ledger ("Deferred from: delta code review of 2-12-tenants-runtime-identity-adoption-and-package-mode-validation (2026-07-28)"), 2026-08-30
location: setup-lane.sh
reason: source_spec: `_bmad-output/implementation-artifacts/2-12-tenants-runtime-identity-adoption-and-package-mode-validation.md` summary: [LOW] `setup-lane.sh` hardcodes one developer's Hexalith workspace as `REFS` and its new safety allowlist confines destinations to `/home/*/tmp-story-2-12/*`, so the already-deferred "promote `ac2-guard.sh` into Tenants CI" item cannot be executed as written — the lane the guard depends on cannot be created by that CI without editing the script. evidence: Story 2.12 delta code review (blind-hunter), verified 2026-07-28 at `evidence/story-2-12/578770679b9d…/setup-lane.sh:8,29-32`. This under-specifies the drift-detector follow-up recorded in the 2026-07-28 entry above; scope the two together. Owned by the Hexalith.Tenants maintainer.
status: open

### DW-188: [MEDIUM] Nothing in EventStore invokes `analyze-assets.py`, `ac2-guard.sh`, or `setup-lane.sh`, and not one of their fail-closed branches has ever executed. Every retained run terminates in `ASSETS_OK` / `AC2_GUARD_OK`, so the unknown-mode exit, the missing-expected-version exit, the vacuous-pass guard and both mode-specific zero-edge guards are unverified against a failing input.

origin: migrated from legacy ledger ("Deferred from: delta code review of 2-12-tenants-runtime-identity-adoption-and-package-mode-validation (2026-07-28)"), 2026-08-30
location: analyze-assets.py
reason: source_spec: `_bmad-output/implementation-artifacts/2-12-tenants-runtime-identity-adoption-and-package-mode-validation.md` summary: [MEDIUM] Nothing in EventStore invokes `analyze-assets.py`, `ac2-guard.sh`, or `setup-lane.sh`, and not one of their fail-closed branches has ever executed. Every retained run terminates in `ASSETS_OK` / `AC2_GUARD_OK`, so the unknown-mode exit, the missing-expected-version exit, the vacuous-pass guard and both mode-specific zero-edge guards are unverified against a failing input. evidence: Story 2.12 delta code review (verification-gap + edge-case-hunter), verified 2026-07-28. A repo-wide grep for `analyze-assets`, `ac2-guard`, and `setup-lane` outside the `evidence/story-2-12/` directories returns only prose in the story file, the receipts, and this ledger — no workflow, test, or script invokes them. Same root cause as the drift-detector entry above. Suggested durable fix: drive the scripts from xUnit tests over small synthetic `project.assets.json` fixtures and deliberately-broken lanes, asserting exit codes — the pattern `tests/Hexalith.EventStore.Contracts.Tests/Packaging/ProofPacketValidatorIntegrityTests.cs` already uses for the AWK verifier.
status: open

### DW-189: [MEDIUM] The strengthened Story 2.12 AC4 guard has four bypasses. (1) `No_EventStore_project_reference_is_reachable_in_package_mode` iterates `GetOwnedProjectFiles`, which enumerates `*.csproj` only, while the sibling rule in the same file uses `GetPackageReferenceGovernanceFiles`, which also appends every `Directory.Build.*` — and `tests/Directory.Build.props` already declares 6 `PackageReference` items, so an ungated EventStore `ProjectReference` placed there gives every test project a live project edge in package mode with both tests still green. (2) The rule tests the effective condition with `string.Contains`, so `!('$(HexalithEventStoreFromSource)' == 'true')` and `'$(HexalithEventStoreFromSource)' == 'true' Or '$(Configuration)' == 'Release'` both satisfy it while remaining live in package mode. (3) `EventStoreReferences` matches on `Include` only, so an `Update=`-form `PackageReference` carrying a version is invisible to `HasLocalVersionAuthority`. (4) The rule accepts `UseHexalithProjectReferences == 'true'` as equivalent source intent, but `Directory.Build.props:60` sets `HexalithEventStoreFromSource` only when that property is true and the EventStore Contracts csproj exists, so a reference gated only on the former is live in a configuration where the complementary `PackageReference` is also live.

origin: migrated from legacy ledger ("Deferred from: delta code review of 2-12-tenants-runtime-identity-adoption-and-package-mode-validation (2026-07-28)"), 2026-08-30
location: *.csproj
reason: source_spec: `_bmad-output/implementation-artifacts/2-12-tenants-runtime-identity-adoption-and-package-mode-validation.md` summary: [MEDIUM] The strengthened Story 2.12 AC4 guard has four bypasses. (1) `No_EventStore_project_reference_is_reachable_in_package_mode` iterates `GetOwnedProjectFiles`, which enumerates `*.csproj` only, while the sibling rule in the same file uses `GetPackageReferenceGovernanceFiles`, which also appends every `Directory.Build.*` — and `tests/Directory.Build.props` already declares 6 `PackageReference` items, so an ungated EventStore `ProjectReference` placed there gives every test project a live project edge in package mode with both tests still green. (2) The rule tests the effective condition with `string.Contains`, so `!('$(HexalithEventStoreFromSource)' == 'true')` and `'$(HexalithEventStoreFromSource)' == 'true' Or '$(Configuration)' == 'Release'` both satisfy it while remaining live in package mode. (3) `EventStoreReferences` matches on `Include` only, so an `Update=`-form `PackageReference` carrying a version is invisible to `HasLocalVersionAuthority`. (4) The rule accepts `UseHexalithProjectReferences == 'true'` as equivalent source intent, but `Directory.Build.props:60` sets `HexalithEventStoreFromSource` only when that property is true **and** the EventStore Contracts csproj exists, so a reference gated only on the former is live in a configuration where the complementary `PackageReference` is also live. evidence: Story 2.12 delta code review (blind-hunter + edge-case-hunter + verification-gap), verified 2026-07-28 against `references/Hexalith.Tenants/tests/Hexalith.Tenants.Contracts.Tests/PackageGovernanceTests.cs:217,226-227,258-261,304-307` and `references/Hexalith.Tenants/Directory.Build.props:59-61`. Deferred by explicit owner decision on 2026-07-28: the fix lives in Hexalith.Tenants, and committing it would move Story 2.12's acceptance off `f9e51c66745557da4f267ab40f32294f2f27fae7` and re-trigger the AC5 maintainer-acceptance cycle for a third time; the guard as shipped is still a large improvement over the four-literal-name version it replaced. Suggested durable fix, smallest first: swap `GetOwnedProjectFiles` for `GetPackageReferenceGovernanceFiles` in the reachability rule, then parse the condition rather than substring-matching it, then extend `EventStoreReferences` to read `Update=` as the pre-existing rules at `:120` and `:1342` already do. Owned by the Hexalith.Tenants maintainer.
status: open

### DW-190: [LOW] A tracked stale `.lscache` under `Server.Tests` still enumerates `Fixtures/DaprTestContainerCollection.cs` and `Fixtures/DaprTestContainerFixture.cs`, committed residue from the very re-tier this story certifies. The AC1 guard cannot see it.

origin: migrated from legacy ledger ("Deferred from: code review of 3-1-re-tier-live-sidecar-tests-from-release-gate (2026-07-28)"), 2026-08-30
location: Fixtures/DaprTestContainerCollection.cs
reason: source_spec: `_bmad-output/implementation-artifacts/3-1-re-tier-live-sidecar-tests-from-release-gate.md` summary: [LOW] A tracked stale `.lscache` under `Server.Tests` still enumerates `Fixtures/DaprTestContainerCollection.cs` and `Fixtures/DaprTestContainerFixture.cs`, committed residue from the very re-tier this story certifies. The AC1 guard cannot see it. evidence: Story 3.1 closure code review (acceptance-auditor + blind-hunter), verified 2026-07-28 at `tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj.lscache:185-187`. The file is tracked (`git ls-files` confirms) and last touched by `9bafe1af`, pre-split. `ReleasePackageManifestTests.cs:429-446` filters candidates to `.cs`/`.csproj` only, so the guard structurally cannot flag it; the story's AC1 evidence (filename search + `.cs` grep) has the same blind spot. Not compiled, so lane separation is unaffected. 34 `.lscache` files are tracked repo-wide, so removing one is a repo-wide convention decision rather than a story-scoped fix. Suggested durable fix: untrack `*.lscache` via `.gitignore`, or widen the guard's file filter.
status: done 2026-11-25
resolution: Remove the tracked Server.Tests language-server cache that listed retired sidecar fixtures and ignore its locally regenerated copies.

### DW-191: [HIGH, FrontComposer-owned] The release-pin lockstep guard lives in a workflow that does not gate the release it protects. `CiGovernanceTests` carries `[Trait("Category","Governance")]`, which executes only in `quality.yml`; `release.yml` triggers on `workflow_run: workflows: [CI]` and neither needs nor triggers on Quality.

origin: migrated from legacy ledger ("Deferred from: code review of 3-1-re-tier-live-sidecar-tests-from-release-gate (2026-07-28)"), 2026-08-30
location: quality.yml
reason: source_spec: `_bmad-output/implementation-artifacts/3-1-re-tier-live-sidecar-tests-from-release-gate.md` summary: [HIGH, FrontComposer-owned] The release-pin lockstep guard lives in a workflow that does not gate the release it protects. `CiGovernanceTests` carries `[Trait("Category","Governance")]`, which executes only in `quality.yml`; `release.yml` triggers on `workflow_run: workflows: [CI]` and neither needs nor triggers on Quality. evidence: Story 3.1 closure code review (verification-gap + edge-case-hunter), verified 2026-07-28 against `references/Hexalith.FrontComposer/tests/Hexalith.FrontComposer.Shell.Tests/Governance/CiGovernanceTests.cs:438-482`, `.github/workflows/quality.yml:119`, `.github/workflows/release.yml:25-26`, and `ci.yml:32-35` (which explicitly excludes `Shell.Tests`). Demonstrated: at FrontComposer `78705260` the pin was `7708256e` while the gitlink was `79f82acc`; CI run `29804662443` = success, Quality run `29804662064` = failure with Gate 2b red. A release dispatched from that head would have been authorized by green CI while executing Builds actions from a different revision than the build inputs — split-brain. The guard also went red at the commit that introduced it (`48862e9a`, PR #74) and stayed red across two commits on main with nothing blocking either push. Owned by the Hexalith.FrontComposer maintainer. Suggested durable fix: make the release trigger depend on the Quality lane, or move `CiGovernanceTests` into a project inside `ci.yml`'s `unit-test-projects`.
status: open

### DW-192: [MEDIUM, FrontComposer-owned] Nothing validates that a newly pinned reusable workflow's input contract matches the caller. All three lockstep assertions compare SHAs, never contracts, so a Builds bump that renames or adds a required input stays green until a real publication attempt fails.

origin: migrated from legacy ledger ("Deferred from: code review of 3-1-re-tier-live-sidecar-tests-from-release-gate (2026-07-28)"), 2026-08-30
location: references/Hexalith.FrontComposer/tests/.../CiGovernanceTests.cs:454-489
reason: source_spec: `_bmad-output/implementation-artifacts/3-1-re-tier-live-sidecar-tests-from-release-gate.md` summary: [MEDIUM, FrontComposer-owned] Nothing validates that a newly pinned reusable workflow's input contract matches the caller. All three lockstep assertions compare SHAs, never contracts, so a Builds bump that renames or adds a required input stays green until a real publication attempt fails. evidence: Story 3.1 closure code review (verification-gap), verified 2026-07-28 against `references/Hexalith.FrontComposer/tests/.../CiGovernanceTests.cs:454-489`. No test opens `references/Hexalith.Builds/.github/workflows/domain-release.yml`, even though `quality.yml:39-40` initializes that submodule so the file is present. This particular bump is contract-safe — `domain-release.yml` is byte-identical between `7708256e` and `79f82acc` — but that is established by nothing in the repository. The guard's own comment claims it ties the pin to "a guaranteed-real, locally-present git commit", yet `git ls-tree HEAD` reads the gitlink without resolving the commit object. Owned by the Hexalith.FrontComposer maintainer. Suggested durable fix: parse the submodule copy of `domain-release.yml` and diff its declared `inputs`/`secrets` against the caller's `with:`/`secrets:` blocks.
status: open

### DW-193: [MEDIUM] The `generated-api-smoke-preflight.sh` exit-code contract is recorded as AC6 evidence (exit 3 = `topology-not-running`) but is executed by no automated check in either repo. Its own shell validation exists and is never invoked.

origin: migrated from legacy ledger ("Deferred from: code review of 3-1-re-tier-live-sidecar-tests-from-release-gate (2026-07-28)"), 2026-08-30
location: generated-api-smoke-preflight.sh
reason: source_spec: `_bmad-output/implementation-artifacts/3-1-re-tier-live-sidecar-tests-from-release-gate.md` summary: [MEDIUM] The `generated-api-smoke-preflight.sh` exit-code contract is recorded as AC6 evidence (exit 3 = `topology-not-running`) but is executed by no automated check in either repo. Its own shell validation exists and is never invoked. evidence: Story 3.1 closure code review (verification-gap), verified 2026-07-28. `grep -rn "generated-api-smoke-preflight" .github/workflows/` returns nothing. `scripts/tests/generated-api-smoke-preflight.test.sh` (Story 3.8 AC8) is referenced only by itself. `tests/Hexalith.EventStore.Testing.Integration.Tests/GeneratedApiSmokePreflightDiagnosticsTests.cs:16-102` asserts only redaction, output categories, message classification and port constants — it never executes the script and never asserts an exit code. Returning `1` instead of `3` would break every documented consumer with no test failing. Deferred rather than patched because AC7 forbids workflow changes in this story and the script is owned by Story 3.8. Suggested durable fix: run the existing `scripts/tests/generated-api-smoke-preflight.test.sh` as a step in `ci.yml`.
status: open

### DW-194: [MEDIUM, FrontComposer-owned] FrontComposer commit `b6efcad5` uses type `fix:`, so semantic-release will cut a patch NuGet release whose only delta is a workflow pin and a governance ledger JSON.

origin: migrated from legacy ledger ("Deferred from: code review of 3-1-re-tier-live-sidecar-tests-from-release-gate (2026-07-28)"), 2026-08-30
location: references/Hexalith.FrontComposer/.releaserc.json:5-9
reason: source_spec: `_bmad-output/implementation-artifacts/3-1-re-tier-live-sidecar-tests-from-release-gate.md` summary: [MEDIUM, FrontComposer-owned] FrontComposer commit `b6efcad5` uses type `fix:`, so semantic-release will cut a patch NuGet release whose only delta is a workflow pin and a governance ledger JSON. evidence: Story 3.1 closure code review (edge-case-hunter), verified 2026-07-28 against `references/Hexalith.FrontComposer/.releaserc.json:5-9` — `@semantic-release/commit-analyzer` with `preset: conventionalcommits` and no `releaseRules` scope or path filter. This is the same class of defect as the project rule "Don't use `feat` for refactors (false minor bump + NuGet publish)"; `ci:` or `build:` would have been the non-releasing type. The commit is already on `origin/main`, so correcting it requires a revert-and-recommit by its owner. Suggested durable fix: add `releaseRules` excluding CI-scoped commits, or use a non-releasing type for pin/ledger maintenance.
status: open

### DW-195: [MEDIUM] EventStore and FrontComposer enforce opposite invariants on the release pin. EventStore asserts the pinned Builds release SHA must differ from its `references/Hexalith.Builds` gitlink; FrontComposer asserts they must be equal. Applying the Story 3.1 fix pattern to EventStore would break EventStore's guard.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of 3-1-re-tier-live-sidecar-tests-from-release-gate (2026-07-28)"), 2026-08-30
archived: 2026-09-18

### DW-196: [LOW, FrontComposer-owned] Asymmetric supply-chain pinning: `release.yml` pins Builds to an exact SHA under the REL-6 identity rationale, while `ci.yml` and `quality.yml` both consume Builds at `@main` — the lanes that authorize the release run unpinned Builds code.

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: code review of 3-1-re-tier-live-sidecar-tests-from-release-gate (2026-07-28)"), 2026-08-30
archived: 2026-09-18

### DW-197: [MEDIUM, FrontComposer-owned] The release-pin fix duplicates work already tracked as REL-6 and landed direct-to-main against FrontComposer's own frozen spec, which lists "Committing directly to `main` instead of a `fix/` branch + PR" under Ask First.

origin: migrated from legacy ledger ("Deferred from: code review of 3-1-re-tier-live-sidecar-tests-from-release-gate (2026-07-28)"), 2026-08-30
location: fix/
reason: source_spec: `_bmad-output/implementation-artifacts/3-1-re-tier-live-sidecar-tests-from-release-gate.md` summary: [MEDIUM, FrontComposer-owned] The release-pin fix duplicates work already tracked as REL-6 and landed direct-to-main against FrontComposer's own frozen spec, which lists "Committing directly to `main` instead of a `fix/` branch + PR" under **Ask First**. evidence: Story 3.1 closure code review (blind-hunter), verified 2026-07-28. `references/Hexalith.FrontComposer/_bmad-output/implementation-artifacts/spec-fix-release-builds-execution-sha.md` is status `done` and frozen-after-approval with that Ask First entry; `b6efcad5` is a direct-to-main commit (`origin/main == b6efcad5`, no merge commit). The drift was not a fresh discovery: it is logged as REL-6 in `references/Hexalith.FrontComposer/_bmad-output/implementation-artifacts/deferred-work.md:1853` and named in that repo's `sprint-status.yaml:467` as a known pre-existing baseline failure, yet the Story 3.1 record presents it as newly root-caused and its own to fix. Owned by the Hexalith.FrontComposer maintainer.
status: open

### DW-198: [MEDIUM, FrontComposer-owned] Analyzer-ledger hardening bundle — the CA1707 fail-closed gate compares only an aggregate count and one hash, so re-attestation is indistinguishable from laundering a violation.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of 3-1-re-tier-live-sidecar-tests-from-release-gate (2026-07-28)"), 2026-08-30
archived: 2026-09-18

### DW-199: [MEDIUM] The live-sidecar lane has no placement isolation from other local EventStore hosts. Its actor type names are fixed, non-namespaced constants, so any concurrently running EventStore-derived app joins the same DAPR placement ring and a random subset of test actor IDs hash-routes to a foreign — possibly dead — host, failing the run with `connection refused` on an app port the fixture does not own.

origin: migrated from legacy ledger ("Deferred from: code review of 3-1-re-tier-live-sidecar-tests-from-release-gate (2026-07-28)"), 2026-08-30
location: dotnet test tests/Hexalith.EventStore.Server.LiveSidecar.Tests
reason: source_spec: `_bmad-output/implementation-artifacts/3-1-re-tier-live-sidecar-tests-from-release-gate.md` summary: [MEDIUM] The live-sidecar lane has no placement isolation from other local EventStore hosts. Its actor type names are fixed, non-namespaced constants, so any concurrently running EventStore-derived app joins the same DAPR placement ring and a random subset of test actor IDs hash-routes to a foreign — possibly dead — host, failing the run with `connection refused` on an app port the fixture does not own. evidence: Observed live during the Story 3.1 AC6 re-run, 2026-07-28, at root `589da8b9`. Four consecutive `dotnet test tests/Hexalith.EventStore.Server.LiveSidecar.Tests` runs on byte-identical, un-rebuilt binaries produced `3 failed / 46 passed`, then `49/49`, `49/49`, `49/49`. All three failures were in `Integration/NamedProjectionDispatchLiveSidecarTests`, clustered within 300 ms; two raised `Dapr.DaprApiException … dial tcp 127.0.0.1:37313: connect: connection refused` on `ProjectionActor.DiscardProjectionAsync` and `ProjectionLifecycleActor.BeginDeliveryWriteAsync`, and the third (`ReadStateJsonAsync … should not be null but was`) is the downstream state consequence. Port `37313` had no listener (`ss -ltnp`) and is not the fixture's own app port — `DaprTestContainerFixture.cs:875` asserts its Kestrel binding, and each test's opening `fixture.ThrowIfHostStopped()` did not trip. `docker logs dapr_placement` over the window shows eight foreign app-ids in namespace `default` (`eventstore` ×10 status reports, `tenants-api`, `tenants`, `sample`, `memories`, `eventstore-admin`, `eventstore-admin-ui`, `commandapi`) interleaved with the fixture's per-run `eventstore-live-<guid>` hosts. DAPR partitions the placement ring by namespace **and actor type**, and `ProjectionActor`/`ProjectionLifecycleActor`/`AggregateActor` are shared fixed names, so foreign hosts join the ring the fixture believes it owns; freshly generated per-run actor IDs explain why the fault is probabilistic rather than reproducible. This is the same shared-placement / fixed-name-actor constraint already known for this repo's Tier-3 suite. Classified as an environment blocker under the story's "Environment is not product behavior" guardrail — no product or test code differs between the failing and passing runs — and deferred rather than patched because Story 3.1 AC7 forbids changing the fixture, trait taxonomy, or DAPR readiness thresholds absent a proven product defect. CI exposure is lower but non-zero: `integration.yml` runs `dapr-init` on a fresh runner with no foreign EventStore hosts, so contention there would require self-inflicted concurrency. Suggested durable fix, smallest first: give the fixture a dedicated placement instance on a private port instead of the shared `dapr_placement` container; failing that, namespace the fixture's daprd (`--namespace eventstore-live-<guid>`) so its ring cannot be joined; failing that, have `VerifyPrerequisitesAsync` enumerate foreign placement members and fail closed with an environment-blocker diagnostic instead of surfacing a bare `connection refused` mid-suite.
status: done 2026-11-25
resolution: Set a unique placement namespace per live fixture and share it with its replica. Confirmed multi-host admission, persistence and failover on the live sidecars.

### DW-200: [LOW] The `docs/ci.md` publication-pin literal is unguarded, so the exact drift the Story 3.1 closure fixed (`cf04c419…` → `f75daebd…`) will recur silently at the next Builds pin advance.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: post-merge code review of 3-1-re-tier-live-sidecar-tests-from-release-gate (2026-07-28)"), 2026-08-30
archived: 2026-09-18

### DW-201: [MEDIUM] The `RequestTimeout` *behavioral* contract is unverified in every lane. Story 3.2 closed the "the value is plumbed" half; the "the value takes effect" half — a slow or unreachable actor actually failing open at the configured window — is asserted by no test anywhere.

origin: migrated from legacy ledger ("Deferred from: code review of story-3.2 (2026-07-29)"), 2026-08-30
location: references/
reason: source_spec: `_bmad-output/implementation-artifacts/3-2-harden-dapr-etag-timeout-for-integration-conditions.md` summary: [MEDIUM] The `RequestTimeout` *behavioral* contract is unverified in every lane. Story 3.2 closed the "the value is plumbed" half; the "the value takes effect" half — a slow or unreachable actor actually failing open at the configured window — is asserted by no test anywhere. evidence: Story 3.2 code review (verification-gap), verified 2026-07-29. `grep -rn "RequestTimeout" --include=*.cs` excluding `references/` touches the ETag path in exactly three places: the production assignment at `src/Hexalith.EventStore.Server/Queries/DaprETagService.cs:24` and the two unit assertions at `tests/Hexalith.EventStore.Server.Tests/Queries/DaprETagServiceTests.cs:43` and `:70`. Both assertions only inspect the `ActorProxyOptions` object handed to a **substituted** factory. The live-sidecar tests (`tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/DaprETagServiceLiveSidecarTests.cs:69,95`) supply 30s but assert only `actual.ShouldBe(expectedETag)` and `actual.ShouldBeNull()` — neither asserts elapsed time nor a timeout-induced fail-open, and no slow-actor simulation exists on this path. The documented invariant at `DaprETagService.cs:19-22` ("a slow or unreachable actor never blocks the projection read path") is relied on by `CachingProjectionActor.cs:49`. Regression that would ship green: if `ActorProxyOptions.RequestTimeout` stopped being honoured by the proxy (a plausible `Dapr.Actors` upgrade side effect — pinned at 1.18.5), a hung ETag actor would block the projection read path indefinitely while every test stays green. Suggested durable fix: a live-sidecar fact pointing `DaprETagService` at an unreachable/paused endpoint with a short override (~1s), asserting both `ShouldBeNull()` and elapsed time bounded near the configured window.
status: done 2026-11-25
resolution: Use a real Dapr proxy and a stalled loopback connection to prove the configured request window. Return no ETag on an HTTP request timeout and preserve caller cancellation.

### DW-202: [MEDIUM] `DaprETagService` always passes a non-null `ActorProxyOptions`, which wholesale-replaces the DI-configured `ActorProxyFactory.DefaultOptions` — so the ETag path can target the environment-variable default endpoint and an empty API token while every other actor call site honours the configured values. Constructor-time environment parsing also sits outside the fail-open boundary.

origin: migrated from legacy ledger ("Deferred from: code review of story-3.2 (2026-07-29)"), 2026-08-30
location: DaprETagService.cs:23-25
reason: source_spec: `_bmad-output/implementation-artifacts/3-2-harden-dapr-etag-timeout-for-integration-conditions.md` summary: [MEDIUM] `DaprETagService` always passes a non-null `ActorProxyOptions`, which wholesale-replaces the DI-configured `ActorProxyFactory.DefaultOptions` — so the ETag path can target the environment-variable default endpoint and an empty API token while every other actor call site honours the configured values. Constructor-time environment parsing also sits outside the fail-open boundary. evidence: Story 3.2 code review (edge-case-hunter), 2026-07-29. Pre-dates FR18 — before CP-5 the field was `static readonly` but equally non-null, so the bypass is not a Story 3.2 regression. `Dapr.Actors.Client.ActorProxyFactory.CreateActorProxy<T>(actorId, actorType, options)` resolves `options ?? defaultOptions`, consulting `DefaultOptions` only when `options` is null (decompiled 1.18.5 — re-verify before acting). `DaprETagService.cs:23-25` always supplies its own instance, so `HttpEndpoint`, `DaprApiToken`, `JsonSerializerOptions` and `UseJsonSerialization` fall back to `ActorProxyOptions`' own initializers (`DaprDefaults.GetDefaultHttpEndpoint(null)` / `GetDefaultDaprApiToken(null)`, which read **environment variables only** given a null `IConfiguration`). Meanwhile `src/Hexalith.EventStore.Server/Configuration/ServiceCollectionExtensions.cs:196-200` sets `options.HttpEndpoint` from `configuration["DAPR_HTTP_PORT"]`, and `AddActors` copies that into `factory.DefaultOptions`. Practical exposure is limited to deployments where `DAPR_HTTP_PORT`/`DAPR_API_TOKEN` arrive via appsettings, user-secrets or command line rather than the process environment — which the codebase does treat as a config key (`src/Hexalith.EventStore.Admin.UI/AdminUIServiceExtensions.cs:110`). Consequence there: 401/connect failure → generic catch at `DaprETagService.cs:57` → fail-open null on every fetch, ETag/304 caching permanently dead behind a Warning log. Related: the `new ActorProxyOptions { … }` field initializer runs `int.Parse` on `DAPR_HTTP_PORT` and `new Uri(...)` on `DAPR_HTTP_ENDPOINT` inside the **constructor**, before `GetCurrentETagAsync`'s try/catch exists, so a malformed value faults scope resolution under `TryAddScoped` instead of degrading. Suggested durable fix: seed `_proxyOptions` from the factory's configured defaults and override only `RequestTimeout`.
status: done 2026-11-25
resolution: Copy the registered Dapr actor proxy defaults and override only the ETag timeout within the fail-open boundary. Verify configured endpoint and API token routing, the three-second DI default and independent timeout overrides.

### DW-203: [LOW] The `requestTimeout` override parameter validates nothing. `TimeSpan.Zero`, any negative value, or a value above `int.MaxValue` ms throws inside the `try` and is swallowed into a permanent silent fail-open; `Timeout.InfiniteTimeSpan` is accepted and removes the fail-open bound the class documents as its core invariant.

status: done 2026-11-14
origin: migrated from legacy ledger ("Deferred from: code review of story-3.2 (2026-07-29)"), 2026-08-30
archived: 2026-11-23

### DW-204: [LOW] Two unguarded seams around the Tenants dependency: nothing asserts the `references/Hexalith.Tenants` gitlink is coherent with the `HexalithTenantsVersion` package pin, and no test exercises the DI construction path that supplies `DaprETagService`'s 3s production default.

origin: migrated from legacy ledger ("Deferred from: code review of story-3.2 (2026-07-29)"), 2026-08-30
location: references/Hexalith.Tenants
reason: source_spec: `_bmad-output/implementation-artifacts/3-2-harden-dapr-etag-timeout-for-integration-conditions.md` summary: [LOW] Two unguarded seams around the Tenants dependency: nothing asserts the `references/Hexalith.Tenants` gitlink is coherent with the `HexalithTenantsVersion` package pin, and no test exercises the DI construction path that supplies `DaprETagService`'s 3s production default. evidence: Story 3.2 code review (verification-gap + edge-case-hunter), verified 2026-07-29. (1) `grep -rn "HexalithTenantsVersion" --include=*.cs tests/` returns nothing; the only `.gitmodules`-reading test (`tests/Hexalith.EventStore.Contracts.Tests/Packaging/CommitMessagePolicyTests.cs:80-81`) checks solely for the `Hexalith.AI.Tools` path, and the sole source-mode lane (`.github/workflows/ci.yml:64-108`) runs exactly one filtered class, `TenantsApiLaunchSettingsTests`. A published Tenants package diverging from the pinned submodule source would ship undetected — this bit the repo in this very diff, where the Builds gitlink advanced the pin 5.0.0 → 5.1.0 with no story record. (2) `grep -rn "GetRequiredService<IETagService>\|GetService<IETagService>" tests/ src/` returns no hits: all 15 deterministic facts and both live facts use `new DaprETagService(...)`. The 3s production default therefore rests entirely on the container's `HasDefaultValue` fallback for the unregistered optional `TimeSpan?` at `src/Hexalith.EventStore.Server/Configuration/ServiceCollectionExtensions.cs:54`, asserted nowhere. Story Task 1's "confirm no `TimeSpan`/`ActorProxyOptions` service is registered" was a one-time manual read, not a durable guard: a future `services.AddSingleton(TimeSpan…)` from any Hexalith module would silently retime every production ETag fetch with all tests green. Suggested durable fix: a gitlink/pin coherence assertion in the packaging governance suite, and one fact that resolves `IETagService` from a real `ServiceCollection` and asserts the effective timeout.
status: done 2026-11-26
resolution: Verify the committed Tenants gitlink against the stable release tag selected by the shared package catalog, allowing source commits ahead of that tag. DW-202 already covers the endpoint, token and three-second timeout through server DI.

### DW-205: [MEDIUM] `RepositoryProjectPaths.GetReferencedModuleProjectPath` probes a root-level `<root>/Hexalith.<Module>/` checkout at higher precedence than `references/`, and its docstring falsely claims the candidate order mirrors `Directory.Build.props`.

status: done 2026-10-18
origin: migrated from legacy ledger ("Deferred from: code review of story-3.3 (2026-07-29)"), 2026-08-30
archived: 2026-11-23

### DW-206: [MEDIUM] AC4 was closed without any test proving that a present module under `references/` resolves; 5 of the 7 resolver candidates are entirely uncovered.

status: done 2026-10-18
origin: migrated from legacy ledger ("Deferred from: code review of story-3.3 (2026-07-29)"), 2026-08-30
archived: 2026-11-23

### DW-207: [LOW] `GetReferencedModuleProjectPath` omits the path-segment validation and root-containment check that its sibling `GetProjectPath` enforces, so a rooted segment would escape the repository root.

origin: migrated from legacy ledger ("Deferred from: code review of story-3.3 (2026-07-29)"), 2026-08-30
location: src/Hexalith.EventStore.Aspire/RepositoryProjectPaths.cs:30
reason: source_spec: `_bmad-output/implementation-artifacts/3-3-references-based-submodule-layout.md` summary: [LOW] `GetReferencedModuleProjectPath` omits the path-segment validation and root-containment check that its sibling `GetProjectPath` enforces, so a rooted segment would escape the repository root. evidence: Story 3.3 code review (blind-hunter), verified 2026-07-29. `src/Hexalith.EventStore.Aspire/RepositoryProjectPaths.cs:30` calls `ValidateRelativePathSegments` and `:38-40` rejects any result that does not resolve under the repository root; the referenced-module helper at `:55-64` performs only null/empty checks on `moduleDirectory` and an array-length check on `moduleRelativePath`. `Path.Combine` discards everything preceding a rooted segment, so a rooted `moduleRelativePath` element yields an arbitrary absolute path with no containment check. `GetProjectPath_WhenSegmentIsRooted_ThrowsArgumentException` (`RepositoryProjectPathsTests.cs:68-74`) has no counterpart for the helper AC4 explicitly names. Rated LOW because every current call site passes compile-time literals (`EventStorePlatformProjectMetadata.cs`, 3 sites). Suggested durable fix: call `ValidateRelativePathSegments(moduleRelativePath)` and apply the same rooted-prefix containment assertion to the returned candidate.
status: done 2026-11-25
resolution: Validate the dependency module name and all relative segments, then enforce containment under the chosen module root. Cover invalid inputs and the existing direct, sibling and superproject layouts.

### DW-208: [MEDIUM] `SampleApiLaunchSettingsTests` hand-rolls newline-sensitive YAML parsing that survives CRLF only by accident, while its sibling parses the same file with YamlDotNet.

origin: migrated from legacy ledger ("Deferred from: code review of story-3.3 (2026-07-29)"), 2026-08-30
location: tests/Hexalith.EventStore.AppHost.Tests/Configuration/SampleApiLaunchSettingsTests.cs:103
reason: source_spec: `_bmad-output/implementation-artifacts/3-3-references-based-submodule-layout.md` summary: [MEDIUM] `SampleApiLaunchSettingsTests` hand-rolls newline-sensitive YAML parsing that survives CRLF only by accident, while its sibling parses the same file with YamlDotNet. evidence: Story 3.3 code review (edge-case-hunter + verification-gap), verified 2026-07-29. `tests/Hexalith.EventStore.AppHost.Tests/Configuration/SampleApiLaunchSettingsTests.cs:103` splits on a bare `'\n'`, `:124` rejoins on `'\n'`, and `:135` re-splits on `'\n'`, consuming `File.ReadAllText` at `:67-72`. It tolerates CRLF only because the `.Trim()` calls at `:107` and `:137` incidentally strip the stray `\r` — nothing in the design guarantees it, and a CR-only, NEL, LS or PS terminator collapses the split to a single element, yielding zero policies and failing `:75 ShouldBe(1)`. `src/Hexalith.EventStore.AppHost/DaprComponents/accesscontrol.yaml` is `w/lf` today, but `.editorconfig` has only `[*]` and `[*.cs]` sections — no `[*.yaml]` override — so its `end_of_line = crlf` applies and a conforming editor will rewrite the file. `tests/Hexalith.EventStore.AppHost.Tests/Configuration/TenantsApiLaunchSettingsTests.cs:107-151` already parses this identical file with YamlDotNet, which is an existing `PackageReference` in the same test project. Suggested durable fix: replace `ExtractYamlPolicies`/`ExtractOperations` (`:99-167`) with the sibling's YamlDotNet parsing.
status: done 2026-11-25
resolution: Parse both external API access-control policies with the shared YAML assertion and verify the exact default-deny and POST allowlist. Cover LF, CRLF, and CR input for the Sample API.

### DW-209: [LOW] Three tracked shell scripts lack the executable bit, so direct invocation fails with exit 126; discovered during Story 3.3 Task 6, worked around, and never filed.

origin: migrated from legacy ledger ("Deferred from: code review of story-3.3 (2026-07-29)"), 2026-08-30
location: git ls-files -s scripts/*.sh
reason: source_spec: `_bmad-output/implementation-artifacts/3-3-references-based-submodule-layout.md` summary: [LOW] Three tracked shell scripts lack the executable bit, so direct invocation fails with exit 126; discovered during Story 3.3 Task 6, worked around, and never filed. evidence: Story 3.3 code review (blind-hunter + acceptance-auditor), verified 2026-07-29. `git ls-files -s scripts/*.sh` reports mode `100644` for `scripts/ci-local.sh`, `scripts/check-deferred-work.sh` and `scripts/validate-release-secrets.sh`, against `100755` for `scripts/check-doc-versions.sh`, `scripts/generated-api-smoke-preflight.sh`, `scripts/validate-docs.sh`, `scripts/validate-evidence.sh` and `scripts/validate-publication-preflight.sh`. Story 3.3 `:283` records the resulting exit 126 on `./scripts/ci-local.sh --tier 1 --skip-build` and routes around it by invoking the script through `bash`, but files nothing — so the next caller hits the same wall, and any CI step or hook that invokes these three directly rather than via an interpreter breaks. Suggested durable fix: `git update-index --chmod=+x scripts/ci-local.sh scripts/check-deferred-work.sh scripts/validate-release-secrets.sh`, plus a packaging-governance assertion that every `scripts/*.sh` is mode `100755`.
status: done 2026-11-25
resolution: Restore executable modes for the deferred-work and release-secrets wrappers and the release-source entrypoint. Verify every tracked top-level shell entrypoint has mode 100755.

### DW-210: [MEDIUM] No CI lane ever executes the source-mode (`HEXALITH_TENANTS_SOURCE`) AppHost topology, so the Tenants security dependents that `AspireSecurityResourceNamingTests` conditionally asserts are verified nowhere.

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: code review of story-3.4 (2026-07-30)"), 2026-08-30
archived: 2026-09-18

### DW-211: [MEDIUM] Documentation and agent guidance invoke `aspire run --project` / `aspire publish --project`, a flag the pinned Aspire CLI 13.4.6 does not accept.

origin: migrated from legacy ledger ("Deferred from: code review of story-3.4 (2026-07-30)"), 2026-08-30
location: deploy/README.md:195,202,282,290,333,341
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-4-aspire-security-resource-naming.md` summary: [MEDIUM] Documentation and agent guidance invoke `aspire run --project` / `aspire publish --project`, a flag the pinned Aspire CLI 13.4.6 does not accept. evidence: Story 3.4 review pass 4 (verification-gap), verified 2026-07-30 against `aspire --version` = `13.4.6+87fe259e`. `aspire run --help` and `aspire publish --help` list only `--apphost`. `--project` survives at roughly fifteen sites, including `deploy/README.md:195,202,282,290,333,341`, `docs/getting-started/quickstart.md:29`, `docs/getting-started/first-domain-service.md:203`, `docs/brownfield/development-guide.md:79,96`, `docs/guides/deployment-docker-compose.md:106,113`, `docs/guides/deployment-kubernetes.md:193,199`, `docs/guides/deployment-azure-container-apps.md:148,154`, `docs/guides/troubleshooting.md:552`, and `.claude/agents/aspire.md:62`. Story 3.4 rewrote two of these incidentally while correcting role identities, which leaves `docs/guides/troubleshooting.md` internally inconsistent. This is CLI-flag drift unrelated to the security role identity, and nothing in the repository verifies documented CLI invocations. Suggested durable fix: a docs-validation assertion that no tracked guidance passes `--project` to `aspire run`/`aspire publish`, plus a sweep of the listed sites.
status: done 2026-11-26
resolution: Fix the remaining agent instruction and audit tracked guidance and shipped diagnostics for the retired Aspire project flag, including continued shell commands.

### DW-212: [MEDIUM] New evidence only, no status change: the premise behind the earlier quickstart port deferral -- that the default non-persistent AppHost picks Keycloak host ports dynamically -- is contradicted by the implementation.

origin: migrated from legacy ledger ("Deferred from: code review of story-3.4 (2026-07-30)"), 2026-08-30
location: src/Hexalith.EventStore.Aspire/KeycloakFastStartPorts.cs:72-78
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-4-aspire-security-resource-naming.md` summary: [MEDIUM] New evidence only, no status change: the premise behind the earlier quickstart port deferral -- that the default non-persistent AppHost picks Keycloak host ports dynamically -- is contradicted by the implementation. evidence: Story 3.4 review pass 4 (blind-hunter, verified 2026-07-30). `KeycloakFastStartPorts.ResolveDynamic` (`src/Hexalith.EventStore.Aspire/KeycloakFastStartPorts.cs:72-78`) calls `FindAvailablePort(DefaultHttpPort /* 8180 */, [])` and `FindAvailablePort(DefaultManagementPort /* 8543 */, [httpPort])`, each of which returns the preferred port unless it is occupied; `HexalithEventStoreSecurityExtensions.cs:82-86` binds both endpoints proxyless in the non-persistent branch as well. The extension's own comment at `:47-52` states the default "prefers 8180/8543 and moving forward when either port is busy". `docs/getting-started/quickstart.md:44`'s `localhost:8180` is therefore correct for the default topology in the ordinary case. Recorded as new evidence against an existing entry; the orchestrator owns that entry's status and resolution. Review pass 4 separately corrected the same wrong premise where this story had introduced it into `docs/guides/troubleshooting.md`.
status: open
decision: 2026-11-26 Skipped in this batch. The current quickstart uses dashboard-discovered endpoints and has no fixed Keycloak port instructions.

### DW-213: [MEDIUM] The Docker Compose deployment guide still shows stale dependency-version examples (Keycloak 26.4, Aspire SDK 13.1.x) that no check covers.

origin: migrated from legacy ledger ("Deferred from: code review of story-3.4 (2026-07-30, review pass 5)"), 2026-08-30
location: docs/guides/deployment-docker-compose.md:144
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-4-aspire-security-resource-naming.md` summary: [MEDIUM] The Docker Compose deployment guide still shows stale dependency-version examples (Keycloak 26.4, Aspire SDK 13.1.x) that no check covers. evidence: Story 3.4 review pass 3 deferral, never propagated to this ledger; re-verified 2026-07-30 at review pass 5. `docs/guides/deployment-docker-compose.md:144` shows `image: "quay.io/keycloak/keycloak:26.4"` and `:155` says "Exact field names and structure depend on the Aspire SDK version (currently 13.1.x)", while the story's own scratch `aspire publish` evidence records Keycloak 26.6 in the generated artifact and the pinned CLI/AppHost as 13.4.6. `scripts/check-doc-versions.sh` validates only the four Dapr rows in `docs/reference/nuget-packages.md`, so nothing detects this drift. Refreshing dependency-version examples is pre-existing documentation maintenance, independent of the security role-identity reconciliation. Suggested durable fix: extend `scripts/check-doc-versions.sh` to assert documented Keycloak image tags and Aspire SDK versions against `Directory.Packages.props` / the generated Compose artifact, then refresh the two sites.
status: done 2026-11-26
resolution: Link all deployment publisher guides to the AppHost SDK pin and guard those links against duplicated versions. The Compose guide already documents external OIDC and omits the local Keycloak image.

### DW-214: [MEDIUM] New evidence only, no status change: the `aspire run --project` drift also exists in production source and in more sites than the earlier entry counts.

origin: migrated from legacy ledger ("Deferred from: code review of story-3.4 (2026-07-30, review pass 5)"), 2026-08-30
location: src/Hexalith.EventStore.Admin.UI/AdminUIServiceExtensions.cs:150
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-4-aspire-security-resource-naming.md` summary: [MEDIUM] New evidence only, no status change: the `aspire run --project` drift also exists in production source and in more sites than the earlier entry counts. evidence: Story 3.4 review pass 5 (blind-hunter, verified 2026-07-30). `src/Hexalith.EventStore.Admin.UI/AdminUIServiceExtensions.cs:150` emits `" aspire run --project src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj"` in a runtime diagnostic message, so the invalid flag reaches users from shipped code, not only from documentation; a documentation-only sweep would leave it behind. `docs/guides/configuration-reference.md:597,600,610` additionally use `dotnet run --project src/Hexalith.EventStore.AppHost`, the same form this story replaced in `docs/guides/troubleshooting.md`, and `scripts/generated-api-smoke-preflight.sh` passes `--project` at three sites. The tracked total is therefore higher than the "roughly fifteen sites" the earlier entry records. Recorded as new evidence against that entry; the orchestrator owns its status and resolution.
status: open
decision: 2026-11-26 Skipped in this batch. Evidence-only companion to DW-211. The shipped admin diagnostic and smoke launcher already use the supported AppHost option.

### DW-215: [MEDIUM] Building the real AppHost model inside a unit test mutates a machine-wide temp directory, so the AppHost suite can disturb a concurrently running `aspire run`.

origin: migrated from legacy ledger ("Deferred from: code review of story-3.4 (2026-07-30, review pass 5)"), 2026-08-30
location: src/Hexalith.EventStore.AppHost/Program.cs
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-4-aspire-security-resource-naming.md` summary: [MEDIUM] Building the real AppHost model inside a unit test mutates a machine-wide temp directory, so the AppHost suite can disturb a concurrently running `aspire run`. evidence: Story 3.4 review pass 5 (blind-hunter, verified 2026-07-30). `AspireSecurityResourceNamingTests` calls `DistributedApplicationTestingBuilder.CreateAsync<Projects.Hexalith_EventStore_AppHost>()`, which executes `src/Hexalith.EventStore.AppHost/Program.cs` top to bottom, including `ResolveIsolatedDaprComponentPath` at `Program.cs:249-266`. That helper deletes every `*.yaml` under `Path.GetTempPath()/hexalith-eventstore-dapr-components/statestore` (`:259-261`) and re-copies the component. The path is isolated from the repository, not per process, and `AspireEnvironmentMutationCollection` serialises only in-process environment mutation. Running the AppHost test assembly while a live topology is up therefore deletes and recreates the component file the running sidecars were started from; the end state is byte-identical, so the window is narrow, but a sidecar starting inside it can fail to read its state-store component. Pre-existing AppHost behaviour; the new exposure is that a normal test run now executes it. Suggested durable fix: give `ResolveIsolatedDaprComponentPath` a per-instance subdirectory (or an env-var override the test can point at a temp path), which requires touching production AppHost source and so falls outside this story's boundary.
status: done 2026-11-26
resolution: Own the Dapr component copy and empty sidecar resources per AppHost instance. Verify concurrent model isolation and cleanup, and retain the files referenced by a generated manifest beside that manifest.

### DW-216: The vendor-managed WSL `codex-node-repl` launcher has no process-group shutdown contract for its Windows `node_repl.exe` descendant, so a native runtime that ignores forwarded termination could outlive a forcibly killed JavaScript launcher.

origin: migrated from legacy ledger ("Deferred from: code review of story-3.4 (2026-07-30, review pass 5)"), 2026-08-30
location: /mnt/c/Users/<windows-user>/AppData/Roaming/npm/codex-node-repl.js
reason: source_spec: `_bmad-output/implementation-artifacts/spec-fix-mcp-startup.md` summary: The vendor-managed WSL `codex-node-repl` launcher has no process-group shutdown contract for its Windows `node_repl.exe` descendant, so a native runtime that ignores forwarded termination could outlive a forcibly killed JavaScript launcher. evidence: Review of the MCP startup fix found that `/mnt/c/Users/<windows-user>/AppData/Roaming/npm/codex-node-repl.js` spawns `node_repl.exe` and forwards only SIGINT, SIGTERM, and SIGHUP to that immediate child; the user-scoped proxy now maps SIGQUIT, preserves caller signal status, and bounds its own immediate-child shutdown, but cannot guarantee descendant cleanup without modifying the vendor bridge or establishing a tested cross-WSL process-group mechanism, both outside this fix's boundary.
status: open
decision: 2026-11-26 Skipped in this batch. The affected WSL launcher is vendor-managed outside this repository.

### DW-217: [MEDIUM] Semantic-release uploads GitHub Release assets with the unscoped glob `nupkgs/*.nupkg`, so the exact-scope guarantee AC3 pins on the NuGet push command has no equivalent on the second publication channel.

origin: migrated from legacy ledger ("Deferred from: code review of story-3.6 (2026-07-31, follow-up review pass)"), 2026-08-30
location: nupkgs/*.nupkg
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-6-manifest-driven-release-packaging.md` summary: [MEDIUM] Semantic-release uploads GitHub Release assets with the unscoped glob `nupkgs/*.nupkg`, so the exact-scope guarantee AC3 pins on the NuGet push command has no equivalent on the second publication channel. evidence: Story 3.6 follow-up review (2026-07-31). `.releaserc.json:12` publishes to NuGet with `dotnet nuget push "./nupkgs/Hexalith.EventStore.*.nupkg"`, and `ReleasePackageManifestTests.Semantic_release_publish_command_pushes_scoped_packages` now asserts that glob appears exactly once and that the unscoped form is absent. `.releaserc.json:18` still declares `"assets": ["nupkgs/*.nupkg"]` for the `@semantic-release/github` plugin, which is untouched by this story's diff and uncovered by the new exact-scope assertion. The live risk is currently mitigated, not eliminated: `tools/validate-release-packages.py` runs in `prepareCmd` before publish and fails closed on any archive in `./nupkgs` outside the 14-entry manifest, so the unscoped glob can only match manifest packages on a successful release. It is pre-existing configuration, independent of the archive-metadata contract this story delivered. Suggested durable fix: narrow the asset glob to `nupkgs/Hexalith.EventStore.*.nupkg` and extend the publish-governance test to assert both publication channels are EventStore-scoped.
status: done 2026-11-26
resolution: Scope GitHub Release assets to the EventStore package glob. Verify both publication paths and the manifest validation order.

### DW-218: [LOW] New evidence only, no status change: the 2026-07-31 story-3.6 asset-glob entry above cites a test name that does not exist, so its evidence trail is unfollowable.

origin: migrated from legacy ledger ("Deferred from: code review of story-3.6 (2026-07-31, follow-up review pass 2)"), 2026-08-30
location: tests/Hexalith.EventStore.Contracts.Tests/Packaging/ReleasePackageManifestTests.cs
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-6-manifest-driven-release-packaging.md` summary: [LOW] New evidence only, no status change: the 2026-07-31 story-3.6 asset-glob entry above cites a test name that does not exist, so its evidence trail is unfollowable. evidence: Story 3.6 follow-up review pass 2 (2026-07-31, verified against `tests/Hexalith.EventStore.Contracts.Tests/Packaging/ReleasePackageManifestTests.cs`). That entry attributes the exact-scope publish assertion to `ReleasePackageManifestTests.Semantic_release_publish_command_pushes_scoped_packages`; no test of that name exists in the repository. The assertion is real but lives in `Semantic_release_delegates_package_inventory_to_manifest_scripts`, which now also pins that `tools/pack-release-packages.py` precedes `tools/validate-release-packages.py` in `prepareCmd` — the command ordering the earlier entry's stated mitigation depends on and which nothing previously asserted. The deferred finding itself (the unscoped `nupkgs/*.nupkg` GitHub asset glob at `.releaserc.json:18`) is unchanged and still open. Recorded as new evidence against that entry; the orchestrator owns its status and resolution.
status: open
decision: 2026-11-26 Skipped in this batch. Historical evidence attached to DW-217. The new release-scope test directly covers the underlying finding.

### DW-219: [MEDIUM] Reconcile `epic-2: in-progress` with all listed Epic 2 stories and its retrospective marked `done`. Source: `_bmad-output/implementation-artifacts/sprint-status.yaml:79`. Pre-existing sprint-tracking inconsistency outside Story 8.1.

origin: migrated from legacy ledger ("Deferred from: code review of 8-1-shared-payload-protection-security-spec-and-adr (2026-08-01)"), 2026-08-30
location: _bmad-output/implementation-artifacts/sprint-status.yaml:79
severity: medium
reason: [MEDIUM] Reconcile `epic-2: in-progress` with all listed Epic 2 stories and its retrospective marked `done`. Source: `_bmad-output/implementation-artifacts/sprint-status.yaml:79`. Pre-existing sprint-tracking inconsistency outside Story 8.1.
status: open
decision: 2026-11-26 Skipped in this batch. Epic 2 now contains two active or in-review stories and two backlog stories, so in-progress reflects the current tracker.

### DW-220: [LOW] Add the intentionally preserved `awaiting-operator` value to the sprint-status schema comments. Source: `_bmad-output/implementation-artifacts/sprint-status.yaml:19,205`. Pre-existing schema-comment drift outside Story 8.1.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: code review of 8-1-shared-payload-protection-security-spec-and-adr (2026-08-01)"), 2026-08-30
archived: 2026-09-18

### DW-221: [MEDIUM] Separate unrelated Epic 1-7 tracking changes from the Story 8.1 baseline evidence so scope attribution is reviewable. Source: `_bmad-output/implementation-artifacts/sprint-status.yaml:51`. The shared sprint file accumulated concurrent story updates after the recorded baseline.

origin: migrated from legacy ledger ("Deferred from: code review of 8-1-shared-payload-protection-security-spec-and-adr (2026-08-01)"), 2026-08-30
location: _bmad-output/implementation-artifacts/sprint-status.yaml:51
severity: medium
reason: [MEDIUM] Separate unrelated Epic 1-7 tracking changes from the Story 8.1 baseline evidence so scope attribution is reviewable. Source: `_bmad-output/implementation-artifacts/sprint-status.yaml:51`. The shared sprint file accumulated concurrent story updates after the recorded baseline.
status: done 2026-11-24
resolution: Record the activation and approval tracker deltas separately and identify the earlier Epic 1–7 changes in the shared tracker.

### DW-222: [LOW] `review_loop_iteration: 1` was not incremented despite two documented hardening passes recorded in the same file's Spec Change Log.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of story-3.13 (2026-08-04)"), 2026-08-30
archived: 2026-09-18

### DW-223: [LOW] The story's File List omits several evidence files the tests and crosswalk already depend on and validate.

origin: migrated from legacy ledger ("Deferred from: code review of story-3.13 (2026-08-04)"), 2026-08-30
location: 3-13-deployed-runtime-parity-closure.md:588
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: [LOW] The story's File List omits several evidence files the tests and crosswalk already depend on and validate. evidence: `3-13-deployed-runtime-parity-closure.md:588` lists only a bare evidence-directory reference plus `reviewer-roster.json`, but `DeployedRuntimeParityClosureTests.cs` and `identity-crosswalk.json` reference and validate additional files (e.g. `deployment-authority.json`, `deployment-authority-source.json`, `release-provenance.json`, and further smoke/log files) not named in the File List. Documentation completeness only, not a functional gap.
status: open
decision: 2026-11-26 Skipped in this batch. The historical Story 3.13 evidence directory and its verifier were removed in 6a0b6441f.

### DW-224: [MEDIUM] Three event-payload writers disagree on serializer options, so persisted payload casing depends on which path produced the event.

origin: migrated from legacy ledger ("Deferred from: code review of story-4.3 loop 1 (2026-08-07)"), 2026-08-30
location: src/Hexalith.EventStore.Contracts/Results/DomainServiceWireResult.cs:29
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-3-deterministic-replay-dispatch-and-serialization.md` summary: [MEDIUM] Three event-payload writers disagree on serializer options, so persisted payload casing depends on which path produced the event. evidence: `src/Hexalith.EventStore.Contracts/Results/DomainServiceWireResult.cs:29`, `src/Hexalith.EventStore.Server/Events/EventPersister.cs:71` and `src/Hexalith.EventStore.Testing/Fakes/FakeEventPersister.cs:61` all call `JsonSerializer.SerializeToUtf8Bytes` with implicit options. On the deployed DAPR topology `DomainServiceWireResult` is the real writer — `DaprDomainServiceInvoker.cs:192-198` wraps its bytes as `SerializedEventPayload` and `EventPersister.cs:70-71` passes them through untouched — so a future change to `EventPersister`'s options is inert in production. Harmless today (all readers are case-insensitive after Story 4.3), but any converter or naming-policy change applies to one writer only. Story 4.3 was deliberately narrowed to readers-only on 2026-08-07 rather than change a cross-process wire format; unifying the writers needs its own story with a rollout plan.
status: done 2026-11-26
resolution: Use one legacy payload writer for the wire response, server persistence and test fake. Verify typed JSON compatibility, serialized bytes and formats, payload versions and failed-batch atomicity. Document mixed-version rollout.

### DW-225: [LOW] The shared payload options are frozen with no extension seam, so a domain cannot register a converter for its own payload types.

origin: migrated from legacy ledger ("Deferred from: code review of story-4.3 loop 1 (2026-08-07)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-3-deterministic-replay-dispatch-and-serialization.md` summary: [LOW] The shared payload options are frozen with no extension seam, so a domain cannot register a converter for its own payload types. evidence: `EventStorePayloadSerialization.Options` is made read-only in its static initializer with the reflection resolver baked in. Domains needing enum-as-string, value-object or polymorphic payload converters have no supported way to contribute one, and no `JsonSerializerContext` can be chained in. This is not a regression — every call site previously used its own bare Web options with the same limitation — but centralizing makes it a single explicit decision point. AOT/trimming remain out of scope per the Epic 4 context (reflection-based dispatch is load-bearing).
status: open

### DW-226: [LOW] `EventStoreProjection.Project`'s typed overload silently skips events with no matching Apply method.

origin: migrated from legacy ledger ("Deferred from: code review of story-4.3 loop 1 (2026-08-07)"), 2026-08-30
location: src/Hexalith.EventStore.Client/Aggregates/EventStoreProjection.cs:89-92
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-3-deterministic-replay-dispatch-and-serialization.md` summary: [LOW] `EventStoreProjection.Project`'s typed overload silently skips events with no matching Apply method. evidence: `src/Hexalith.EventStore.Client/Aggregates/EventStoreProjection.cs:89-92` does `evt.GetType().Name` plus a plain `TryGetValue` with no fallback and no diagnostic, so an unmatched typed event is dropped without a log or throw and the read model is built with missing state. The sibling JSON path throws. Explicitly excluded from Story 4.3 scope to keep the change to type-name resolution and serializer options.
status: open

### DW-227: [LOW] The static Apply-method registry cache is unbounded and roots `Type` objects for process lifetime.

origin: migrated from legacy ledger ("Deferred from: code review of story-4.3 loop 1 (2026-08-07)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-3-deterministic-replay-dispatch-and-serialization.md` summary: [LOW] The static Apply-method registry cache is unbounded and roots `Type` objects for process lifetime. evidence: The per-state registry cache keyed by `Type` is never evicted, which blocks collectible-assembly unload in plugin or hot-reload hosts. Pre-existing shape — both `DomainProcessorStateRehydrator` and `EventStoreProjection` already held process-wide static caches before Story 4.3; the story consolidates them without changing the lifetime policy.
status: open

### DW-228: [MEDIUM] `AggregateReconstructionErrorCategory` has no member for apply-method ambiguity, so replay reports it as `UnknownEventType`.

origin: migrated from legacy ledger ("Deferred from: code review of story-4.3 loop 2 (2026-08-07)"), 2026-08-30
location: AggregateReconstructionErrorCategory
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-3-deterministic-replay-dispatch-and-serialization.md` summary: [MEDIUM] `AggregateReconstructionErrorCategory` has no member for apply-method ambiguity, so replay reports it as `UnknownEventType`. evidence: `AggregateReplayer` maps `AmbiguousApplyMethodException` onto `AggregateReconstructionErrorCategory.UnknownEventType`, but the type is not unknown — it is known twice, and the two failures have completely different operator remediations ("this stream references a type I have never heard of" versus "your state type has colliding Apply overloads"). Admin and RFC 7807 consumers cannot distinguish them. Adding an `AmbiguousEventType` member changes a public enum in `Hexalith.EventStore.Contracts`, which is a package contract change and was outside Story 4.3's stated scope.
status: done 2026-12-12
resolution: Added `AggregateReconstructionErrorCategory.AmbiguousEventType = 11`, mapped `AmbiguousApplyMethodException` in `AggregateReplayer` to `AmbiguousEventType`, mapped it in `AdminStreamQueryController` to HTTP 422 (`urn:hexalith:eventstore:replay:ambiguous-event-type`, title "Ambiguous event type"), and updated/added Contracts, Client, and Server unit tests.

### DW-229: [LOW] Private `JsonSerializerDefaults.Web` options copies survive outside the four Client reader paths that Story 4.3 unified.

origin: migrated from legacy ledger ("Deferred from: code review of story-4.3 loop 2 (2026-08-07)"), 2026-08-30
location: src/Hexalith.EventStore.DomainService/DomainProjectionDispatcher.cs:18
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-3-deterministic-replay-dispatch-and-serialization.md` summary: [LOW] Private `JsonSerializerDefaults.Web` options copies survive outside the four Client reader paths that Story 4.3 unified. evidence: `src/Hexalith.EventStore.DomainService/DomainProjectionDispatcher.cs:18` and `src/Hexalith.EventStore.Server/Projections/NamedProjectionDispatchCoordinator.cs:35` each construct their own `new(JsonSerializerDefaults.Web)`. Both are behaviourally identical to the shared instance today, so there is no live drift, but they are outside the guardrail and would not follow a future converter change. Story 4.3 deliberately scoped to event/command payload binding; these serialize dispatch envelopes, not payloads.
status: open

### DW-230: [LOW] The anchored suffix scan is O(registered keys) per event with no memoization.

origin: migrated from legacy ledger ("Deferred from: code review of story-4.3 loop 2 (2026-08-07)"), 2026-08-30
location: perf/
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-3-deterministic-replay-dispatch-and-serialization.md` summary: [LOW] The anchored suffix scan is O(registered keys) per event with no memoization. evidence: A stored name that misses both exact maps walks the whole `SuffixKeys` list on every event of every replay or projection pass. Impact is much smaller than it looks — Story 4.3 registers the fully qualified name, so the exact-match lookup now hits on the normal path where it previously always missed, making the scan the rare branch rather than the hot one. A per-table resolution cache keyed on the stored name would restore O(1) if it ever matters. No benchmark accompanies the change despite `perf/` existing.
status: open

### DW-231: [LOW] Checked-in generated API reference does not list the new public types.

origin: migrated from legacy ledger ("Deferred from: code review of story-4.3 loop 2 (2026-08-07)"), 2026-08-30
location: docs/reference/api/Hexalith.EventStore.Client/Hexalith.EventStore.Client.Aggregates.md
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-3-deterministic-replay-dispatch-and-serialization.md` summary: [LOW] Checked-in generated API reference does not list the new public types. evidence: `docs/reference/api/Hexalith.EventStore.Client/Hexalith.EventStore.Client.Aggregates.md` lists `MissingApplyMethodException` but not the new public `AmbiguousApplyMethodException`, and there is no generated page for the new public namespace `Hexalith.EventStore.Contracts.Serialization`. These files are generated with `ApiReferenceBuild=true`, so the fix is a regeneration pass rather than a hand edit.
status: open

### DW-232: [LOW] `AssemblyScanner` falls back to `GetTypes()` when `GetExportedTypes()` throws, weakening the "internal fixtures cannot leak into discovery tests" assumption.

origin: migrated from legacy ledger ("Deferred from: code review of story-4.3 loop 2 (2026-08-07)"), 2026-08-30
location: src/Hexalith.EventStore.Client/Discovery/AssemblyScanner.cs:187
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-3-deterministic-replay-dispatch-and-serialization.md` summary: [LOW] `AssemblyScanner` falls back to `GetTypes()` when `GetExportedTypes()` throws, weakening the "internal fixtures cannot leak into discovery tests" assumption. evidence: `src/Hexalith.EventStore.Client/Discovery/AssemblyScanner.cs:187` falls back to `GetTypes()` on failure, which returns non-exported types. Test fixtures declared `internal` specifically to stay invisible to assembly-wide discovery tests would become visible on that path. Pre-existing scanner behaviour, not introduced by Story 4.3.
status: open

### DW-233: [LOW] Typed-instance rehydrate path builds `MissingApplyMethodException` with `evt.GetType().Name` instead of the CLR full name.

origin: migrated from legacy ledger ("Deferred from: code review of story-4.3 (2026-08-08)"), 2026-08-30
location: DomainProcessorStateRehydrator.cs:192-194
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-3-deterministic-replay-dispatch-and-serialization.md` summary: [LOW] Typed-instance rehydrate path builds `MissingApplyMethodException` with `evt.GetType().Name` instead of the CLR full name. evidence: `DomainProcessorStateRehydrator.cs:192-194` — on the runtime-instance path a cross-namespace near-miss reports the colliding short name. Pre-existing diagnostic shape on this path; Story 4.3 did not own MissingApplyMethodException message fidelity for typed instances. Envelope path already passes the stored full name.
status: open

### DW-234: [HIGH] Dead-letter `cloudevent.id` is keyed on `CorrelationId`, so two dead-letters sharing a correlation id can be deduplicated away by subscribers.

status: done 2026-11-14
origin: migrated from legacy ledger ("Deferred from: code review of 4-4-committed-event-publication-recovery (2026-08-07)"), 2026-08-30
archived: 2026-11-23

### DW-235: [MEDIUM] `ReplayController` accepts `PublishFailed` unconditionally and never consults the new `Retryable` signal, so replaying a command whose drain reminder is still armed can publish the same committed range twice.

origin: migrated from legacy ledger ("Deferred from: code review of 4-4-committed-event-publication-recovery (2026-08-07)"), 2026-08-30
location: src/Hexalith.EventStore/Controllers/ReplayController.cs:35-40
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-4-committed-event-publication-recovery.md` summary: [MEDIUM] `ReplayController` accepts `PublishFailed` unconditionally and never consults the new `Retryable` signal, so replaying a command whose drain reminder is still armed can publish the same committed range twice. evidence: `src/Hexalith.EventStore/Controllers/ReplayController.cs:35-40` includes `PublishFailed` in `_replayableStatuses` and the gate at `:204` does not read `Retryable`. Story 4.4 adds the field that would make this decidable but does not wire it into the replay gate. Pre-existing double-publication risk; the new field makes a fix cheap.
status: done 2026-12-12
resolution: Reject replay with 409 Conflict and activity error status `Conflict` when `CommandStatusRecord.Status == CommandStatus.PublishFailed` and `Retryable is true`, while preserving replay for terminal (`Retryable == false`) and legacy (`Retryable == null`) `PublishFailed` records plus `Rejected` and `TimedOut`; covered by `ReplayControllerTests`.

### DW-236: [MEDIUM] No Tier-3 or live-sidecar proof exists for what is fundamentally a crash-window story; `OnActivateAsync` is reached only by reflection.

origin: migrated from legacy ledger ("Deferred from: code review of 4-4-committed-event-publication-recovery (2026-08-07)"), 2026-08-30
location: tests/Hexalith.EventStore.Server.LiveSidecar.Tests
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-4-committed-event-publication-recovery.md` summary: [MEDIUM] No Tier-3 or live-sidecar proof exists for what is fundamentally a crash-window story; `OnActivateAsync` is reached only by reflection. evidence: All activation coverage is against `Substitute.For<IActorStateManager>()`, and `PublicationRecoveryActivationTests.InvokeOnActivateAsync` resolves the hook via `GetMethod(..., Instance|NonPublic)`, which never proves DAPR invokes it, never exercises real reminder registration, and turns a rename into a runtime rather than compile failure. `tests/Hexalith.EventStore.Server.LiveSidecar.Tests` and `tests/Hexalith.EventStore.IntegrationTests` both exist and received nothing. A real "kill between commit and reminder registration, restart, observe publication" proof belongs there. Tier-3 needs Docker/Aspire and is outside this spec's Verification list.
status: open

### DW-237: [MEDIUM] `docs/guides/configuration-reference.md` claims exponential backoff between the minimum and maximum drain periods, but drain reminders register a constant period.

origin: migrated from legacy ledger ("Deferred from: code review of 4-4-committed-event-publication-recovery (2026-08-07)"), 2026-08-30
location: docs/guides/configuration-reference.md
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-4-committed-event-publication-recovery.md` summary: [MEDIUM] `docs/guides/configuration-reference.md` claims exponential backoff between the minimum and maximum drain periods, but drain reminders register a constant period. evidence: `configuration-reference.md:92` documents exponential backoff, while `AggregateActor.GetDrainReminderSchedule` registers a fixed `DrainPeriod` and only clamps it against `MaxDrainPeriod`. Pre-existing drift from Story 4.2. It becomes more consequential with a bounded attempt count, since the wall-clock budget before permanent dead-lettering is then `MaxDrainAttempts * DrainPeriod` (~8 minutes on defaults) rather than a growing backoff window.
status: done 2026-12-12
resolution: Updated `docs/guides/configuration-reference.md` (Event Drain / Recovery section and Quick Reference table) and `EventDrainOptions` XML docs to document the constant recurring reminder interval (`DrainPeriod` clamped to `MaxDrainPeriod`, no exponential backoff), runtime normalization fallbacks, and exact bounded-attempt wall-clock math (`InitialDrainDelay + (MaxDrainAttempts - 1) * effectivePeriod` = `00:07:30` for the final publish attempt; `InitialDrainDelay + MaxDrainAttempts * effectivePeriod` = `00:08:30` for the dead-lettering firing on defaults). Added regression coverage for `MaxDrainPeriod <= 0` fallback and a documentation guardrail test.

### DW-238: [LOW] `DrainReasonCodes` is `internal` but its values are now part of the public HTTP and wire contract, forcing consumers and tests to hard-code string literals.

origin: migrated from legacy ledger ("Deferred from: code review of 4-4-committed-event-publication-recovery (2026-08-07)"), 2026-08-30
location: DrainReasonCodes
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-4-committed-event-publication-recovery.md` summary: [LOW] `DrainReasonCodes` is `internal` but its values are now part of the public HTTP and wire contract, forcing consumers and tests to hard-code string literals. evidence: `CommandStatusResponse.RecoveryReasonCode` is returned to external HTTP clients and `DeadLetterMessage.ReasonCode` travels on the dead-letter topic, yet the bounded vocabulary lives only in `internal static class DrainReasonCodes`. The new tests already hard-code `"drain_attempts_exhausted"` and `"drain_publish_failed"` as bare strings. Consider promoting the constants to `Hexalith.EventStore.Contracts` and adding a test pinning the bounded set.
status: open

### DW-239: [LOW] `DeadLetterEntry` carries no extensions field, so the admin surface cannot see the not-replay-eligible marker on an exhaustion dead-letter and its Retry action has no guard.

origin: migrated from legacy ledger ("Deferred from: code review of 4-4-committed-event-publication-recovery (2026-08-07)"), 2026-08-30
location: src/Hexalith.EventStore.Admin.Abstractions/Models/DeadLetters/DeadLetterEntry.cs:17
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-4-committed-event-publication-recovery.md` summary: [LOW] `DeadLetterEntry` carries no extensions field, so the admin surface cannot see the not-replay-eligible marker on an exhaustion dead-letter and its Retry action has no guard. evidence: `src/Hexalith.EventStore.Admin.Abstractions/Models/DeadLetters/DeadLetterEntry.cs:17` has no extensions property, and `DaprDeadLetterCommandService.RetryDeadLettersAsync` plus the Admin UI Retry action do not consult it. An operator can therefore replay the reduced envelope (empty payload, synthetic user id) as though it were the original command.
status: open

### DW-240: [LOW] Actor test fixtures are duplicated across test files, so any `AggregateActor` constructor change now requires four synchronized edits.

origin: migrated from legacy ledger ("Deferred from: code review of 4-4-committed-event-publication-recovery (2026-08-07)"), 2026-08-30
location: tests/Hexalith.EventStore.Server.Tests/TestUtilities
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-4-committed-event-publication-recovery.md` summary: [LOW] Actor test fixtures are duplicated across test files, so any `AggregateActor` constructor change now requires four synchronized edits. evidence: `CreateActorForBoundedDrain` is copy-pasted with a near-identical body and a parallel context record into both `EventDrainRecoveryTests` and `PublicationRecoveryActivationTests`, alongside the pre-existing `CreateActor`/`CreateActorWithTimerManager`. `AggregateActor` now takes ten constructor arguments. One shared builder in `tests/Hexalith.EventStore.Server.Tests/TestUtilities` would remove the drift risk.
status: open

### DW-241: [MEDIUM] The two `DeadLetterMessage` producers now disagree about the dead-letter contract, and the suite that encodes it only exercises one of them.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: code review of 4-4-committed-event-publication-recovery (2026-08-07)"), 2026-08-30
archived: 2026-09-18

### DW-242: [LOW] `Retryable` is left null for every non-drain status, which collides with the documented meaning of null as "written before this field existed".

origin: migrated from legacy ledger ("Deferred from: code review of 4-4-committed-event-publication-recovery (2026-08-07)"), 2026-08-30
location: docs/operations/drain-failure-reason-codes.md
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-4-committed-event-publication-recovery.md` summary: [LOW] `Retryable` is left null for every non-drain status, which collides with the documented meaning of null as "written before this field existed". evidence: `CommandStatusRecord` and `docs/operations/drain-failure-reason-codes.md` define null as a legacy record predating the field, but `WriteAdvisoryStatusAsync` writes null for Received, Processing, happy-path Completed and tenant Rejected. A consumer cannot distinguish "legacy record" from "current record, retryability not applicable". `GetStatus_LegacyRecordWithoutRecoveryFields_KeepsRetryableNullRatherThanFalse` cannot observe the collision because its fixture is byte-identical to what the code writes today for a fresh non-drain status.
status: open

### DW-243: [LOW] Log EventId allocation across the partial `Log` classes is unguarded, so a duplicate EventId can be introduced silently.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of 4-4-committed-event-publication-recovery (2026-08-07)"), 2026-08-30
archived: 2026-09-18

### DW-244: Forensic note for orphan commits `f3e036bf0cae72b50508a3e729f24a052a7c4e95` / `026b039b237372774d998af8f5b77c58db00d348` that a July draft assumed were unpushed on local `main`. They are not tip ancestors; winning sibling `f6db558c768ae413712560019beab488d9974d66` (same subject/parent) is already on `origin/main`. Closed as obsolete without rebase or cherry-pick — replaying the orphans would regress resilience, fixtures, Story 1.20 status, and submodule pins. Preserve the SHAs if reflog GC later drops tip reachability.

origin: migrated from legacy ledger ("Deferred from: obsolete main-rebase conflict draft closure (2026-08-08)"), 2026-08-30
location: origin/main
reason: source_spec: `_bmad-output/implementation-artifacts/spec-resolve-main-rebase-conflicts.md` summary: Forensic note for orphan commits `f3e036bf0cae72b50508a3e729f24a052a7c4e95` / `026b039b237372774d998af8f5b77c58db00d348` that a July draft assumed were unpushed on local `main`. They are not tip ancestors; winning sibling `f6db558c768ae413712560019beab488d9974d66` (same subject/parent) is already on `origin/main`. Closed as obsolete without rebase or cherry-pick — replaying the orphans would regress resilience, fixtures, Story 1.20 status, and submodule pins. Preserve the SHAs if reflog GC later drops tip reachability. evidence: `git merge-base --is-ancestor f6db558c768ae413712560019beab488d9974d66 origin/main` succeeds; `main` and `origin/main` both at `37fdcd1fc8a238b676441b1f5a5ef5fd4370d27e`; orphans still exist as objects (`git cat-file -t f3e036bf0cae72b50508a3e729f24a052a7c4e95` / `026b039b237372774d998af8f5b77c58db00d348` → `commit`); tip gitlinks remain Builds `824d7ef100455423aabbcd399c8364074000b2e0`, Memories `da5df10092461e5473d0e8fc09eacbb4a8e08d3a`, Tenants `323baf8871e70be3fde92072f32b758af950bc8c`. status: forensic-only (closed obsolete; non-actionable)
status: open

### DW-245: `package-availability.json` embeds machine-local absolute search roots under `$HOME/...`, which are non-portable durable evidence.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: Story 3.13 review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-246: Epic 3 context rewrite thins earlier concrete cross-story constraints without an explicit supersession note.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: Story 3.13 review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-247: Expected AC4 acceptance scaffolding (`acceptances/{subject_sha256}` layout / receipt schema example) is narrative-only and not checked into hashed manifests.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: Story 3.13 review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-248: Support-safety hostname privacy only special-cases `.internal`/`.local`, so other private DNS names can bypass the literal-IP private check.

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: Story 3.13 review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-249: Retained `smoke-results.json` can declare top-level `"result": "pass"` while runtime-verification/crosswalk mark execution unverified/fail.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: Story 3.13 review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-250: Crosswalk `approval_contract.required_receipt_fields` omits `schema` while the verifier’s `RequiredReceiptFields` requires it.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: Story 3.13 review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-251: Review-subject blocker text still claims smoke logs lack cleanup facts after cleanup=pass appears in retained logs/runtime-verification.

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: Story 3.13 review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-252: Governed inline CI checkouts (`semantic-release-governance`, `tenants-source-mode`) set `persist-credentials: false`, but Contracts helpers never assert it and valid fixtures omit it.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-253: `Non_manifest_src_projects_cannot_produce_release_packages` only substring-matches `<IsPackable>false</IsPackable>` instead of evaluating MSBuild packability like the manifest-side check.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: <IsPackable>false</IsPackable>
reason: source_spec: `_bmad-output/implementation-artifacts/spec-gh-29567058321-fix-ci-cd.md` summary: `Non_manifest_src_projects_cannot_produce_release_packages` only substring-matches `<IsPackable>false</IsPackable>` instead of evaluating MSBuild packability like the manifest-side check. evidence: Verification-gap review — conditional or later overriding true values can evade the complement gate; unrelated packaging growth since the story baseline.
status: open

### DW-254: Release `verify-source` job body and fail-closed release inputs (`expected-package-count`, `timeout-minutes`) lack Contracts assertions comparable to the CI job-scoped guards.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-255: CommitMessagePolicy markdown helpers can throw on malformed percent-encoding (`Uri.UnescapeDataString`) and can treat tab-indented fences as operative preflight blocks.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: Uri.UnescapeDataString
reason: source_spec: `_bmad-output/implementation-artifacts/spec-gh-29567058321-fix-ci-cd.md` summary: CommitMessagePolicy markdown helpers can throw on malformed percent-encoding (`Uri.UnescapeDataString`) and can treat tab-indented fences as operative preflight blocks. evidence: Edge-case review of CommitMessagePolicyTests helper growth after baseline; adjacent to Copilot delegation but not required by frozen intent.
status: open

### DW-256: Redact absolute local_search_roots from retained package-availability.json (and refresh checksums/bindings) so support-safe evidence does not embed host filesystem paths.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-257: Add missing-key removal mutations for validators whose NullReferenceException catch filters are only exercised by value mutations today.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Add missing-key removal mutations for validators whose NullReferenceException catch filters are only exercised by value mutations today. evidence: Blind-hunter review of Story 3.13; prior hardening added catch filters but theories still mutate values rather than removing keys.
status: open

### DW-258: Fixture imports `undici` as a top-level module without a direct package.json dependency, so hoisting/layout changes could bind a different major than the plugin expects.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: package.json
reason: source_spec: `_bmad-output/implementation-artifacts/spec-gh-29763400936-fix-release-post-publish-status.md` summary: Fixture imports `undici` as a top-level module without a direct package.json dependency, so hoisting/layout changes could bind a different major than the plugin expects. evidence: Blind-hunter review — lockfile already shows multiple undici majors; fixture only asserts resolve-path equality with the plugin.
status: open

### DW-259: Semantic-release governance job structural contracts do not pin omitted write permissions or forbid token env overrides on the Node fixture steps.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-gh-29763400936-fix-release-post-publish-status.md` summary: Semantic-release governance job structural contracts do not pin omitted write permissions or forbid token env overrides on the Node fixture steps. evidence: Edge-case hunter review — job could gain contents/pull-requests write without failing AssertSemanticReleaseGovernanceJobIsBlocking; outside frozen success-notification scope.
status: open

### DW-260: Scrub remaining predecessor SDK patch tokens from Hexalith.FrontComposer tracked BMAD review `.diff` artifacts.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: _bmad-output/implementation-artifacts/.11-17d-group{3,4}-review.diff
reason: source_spec: `_bmad-output/implementation-artifacts/spec-update-dotnet-sdk-to-10-0-302.md` summary: Scrub remaining predecessor SDK patch tokens from Hexalith.FrontComposer tracked BMAD review `.diff` artifacts. evidence: Split from the SDK 10.0.302 cleanup so the root EventStore leftover pass can ship alone; FrontComposer still has four predecessor SDK patch-token hits in `_bmad-output/implementation-artifacts/.11-17d-group{3,4}-review.diff` under the same 1A/2B/3A-strict policy.
status: open

### DW-261: Scrub remaining predecessor SDK patch tokens from Hexalith.Memories BMAD artifacts, including the below-min I/O matrix rewrite to a non-predecessor.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: spec-run-tests-and-fix-failures.md
reason: source_spec: `_bmad-output/implementation-artifacts/spec-update-dotnet-sdk-to-10-0-302.md` summary: Scrub remaining predecessor SDK patch tokens from Hexalith.Memories BMAD artifacts, including the below-min I/O matrix rewrite to a non-predecessor. evidence: Split from the SDK 10.0.302 cleanup so the root EventStore leftover pass can ship alone; Memories still has four hits in `spec-run-tests-and-fix-failures.md` and `27-1-access-telemetry-retention-ownership-decision.md` under the same 1A/2B/3A-strict policy.
status: open

### DW-262: Dev Agent Debug Log still cites stale focused/suite test totals that no longer match the 140-test verifier count.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-263: Several Task parent checkboxes remain unchecked while child boxes and later tasks are marked complete.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-264: Story 4.5 LiveSidecar ownership prose was added in docs/ci.md within the same baseline range as Story 3.13's ownership rewrite.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-265: Add an `acceptances/{subject_sha256}/` scaffold or receipt template beside the roster before AC4 collection.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-266: Re-measure the full Contracts.Tests suite after the ninth hardening pass and refresh Dev Agent / proof-packet totals if they drift.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-267: Reviewer roster maps both eventstore-owner and release-owner to the same github:jpiquot identity.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-268: Same working tree advances Epic 4 tracker rows and Story 4.5 LiveSidecar docs/ci prose beside Story 3.13.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-269: Retained fail-closed runtime-verification.json remains schema v1 without pass-path v2 command/smoke_results shape.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-270: release_authority.verification reports fail under a hash-check method without separating scope failure.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: release_authority.verification reports fail under a hash-check method without separating scope failure. evidence: The crosswalk marks result fail while the method text says hash-checked durable predecessor authority, even though the concrete blocker is deployment_authorized false / quarantine-only scope rather than a failed hash.
status: open

### DW-271: Story 4.4 activation recovery can permanently starve publication-index entries beyond the fixed head scan and work budgets.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-272: Story 4.4 can report `Retryable=true` when only a recovery-index entry exists and reminder registration failed.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Story 4.4 can report `Retryable=true` when only a recovery-index entry exists and reminder registration failed. evidence: The advisory status uses `drainReminderArmed || recoveryEntryTracked`, but an index entry does not itself activate an idle actor or guarantee an automatic retry.
status: open

### DW-273: Newly written normal command statuses leave `Retryable` null even though the public contract reserves null for legacy records.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: drain-failure-reason-codes.md
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Newly written normal command statuses leave `Retryable` null even though the public contract reserves null for legacy records. evidence: Most `WriteAdvisoryStatusAsync` call sites omit the new recovery parameters while `CommandStatusRecord` and `drain-failure-reason-codes.md` define null as a pre-field compatibility state.
status: open

### DW-274: A successful Story 4.4 drain reports one fewer attempt than was actually executed.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: A successful Story 4.4 drain reports one fewer attempt than was actually executed. evidence: The success status writes `DrainAttemptCount: record.RetryCount`; the current successful reminder attempt is not included.
status: done 2026-12-12
resolution: Added `UnpublishedEventsRecord.GetNextAttemptCount()` (shared with `IncrementRetry` for saturated, fail-closed accounting), updated `AggregateActor.DrainUnpublishedEventsAsync` drain-success terminal advisory, structured log, and `eventstore.retry_count` activity tag to include the current succeeding attempt, clarified drain docs, and added regression tests covering first-attempt completion/rejection, multi-attempt success, and `int.MaxValue` saturation.

### DW-275: Story 4.4 defers exhaustion dead-lettering until the reminder after the retry count reaches its configured cap.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Story 4.4 defers exhaustion dead-lettering until the reminder after the retry count reaches its configured cap. evidence: Failure handling persists the capped count and returns; `CompleteDrainExhaustionAsync` runs only at the start of the next reminder, leaving terminal work and capacity retained for another interval.
status: open

### DW-276: Negative or overflowing persisted drain retry counts can evade or break the bounded-attempt guarantee.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Negative or overflowing persisted drain retry counts can evade or break the bounded-attempt guarantee. evidence: `UnpublishedEventsRecord.IncrementRetry` performs unchecked addition and the reminder path validates only `RetryCount >= MaxDrainAttempts`.
status: done 2026-12-12
resolution: Saturated `UnpublishedEventsRecord.IncrementRetry` at `int.MaxValue` on overflow and negative counts, added fail-closed `IsDrainBudgetExhausted` and `NormalizeRetryCount` helpers, enforced them across `AggregateActor` drain/exhaustion/resume paths and `DeadLetterMessage.FromDrainExhaustion`, and added unit and actor regression tests.

### DW-277: A crash after dead-letter broker acceptance but before the `DeadLettered` state save can publish the same exhausted range twice.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: DeadLettered
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: A crash after dead-letter broker acceptance but before the `DeadLettered` state save can publish the same exhausted range twice. evidence: The dead-letter sink and actor-state update are not atomic or idempotently coupled, despite Story 4.4's claim that the ordering prevents duplicate dead letters.
status: open

### DW-278: Persisted duplicate publication-index entries survive normalization and can leave stale capacity behind.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-279: Story 4.4's trailing optional parameters on public positional records are binary-breaking for already compiled consumers.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Story 4.4's trailing optional parameters on public positional records are binary-breaking for already compiled consumers. evidence: The changes replace prior constructor and `Deconstruct` signatures on `CommandStatusRecord`, `CommandStatusResponse`, `DeadLetterMessage`, and `UnpublishedEventsRecord` without forwarding compatibility members.
status: open

### DW-280: The Story 4.5 evidence validator hashes current worktree files instead of the source blobs captured by its baseline commit.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: workspace / relative
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: The Story 4.5 evidence validator hashes current worktree files instead of the source blobs captured by its baseline commit. evidence: `validate_source_binding` reads `workspace / relative`, so ordinary later edits make the committed supposedly re-runnable evidence package fail independently of the captured revision.
status: open

### DW-281: BMAD project-context sync can write `AGENTS.md` outside the selected project through a compass area path.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-282: BMAD project-context sync can duplicate or remove user-authored text when managed markers are missing, reversed, or duplicated.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-283: BMAD project-context sync does not re-anchor relative Markdown links that include fragments or query strings.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-284: The installed BMAD project-context implementation lacks regression coverage for its filesystem-writing and resolution paths.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-285: Story 4.4 tests do not prove the publication-recovery index is staged before the event commit batch.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Story 4.4 tests do not prove the publication-recovery index is staged before the event commit batch. evidence: The current test verifies only that `SetStateAsync("publication-index", ...)` occurred; moving it after the first `SaveStateAsync` would preserve the assertion while reopening the crash window.
status: open

### DW-286: Story 4.4 recovery fields are not verified through the hosted command-status HTTP wire contract.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Story 4.4 recovery fields are not verified through the hosted command-status HTTP wire contract. evidence: Tests inspect `OkObjectResult.Value` or persistence JSON but do not assert camel-case `retryable`, `recoveryReasonCode`, and `drainAttemptCount` properties in an actual endpoint response.
status: open

### DW-287: Story 4.4 drain-exhaustion safety fields are not verified after production dead-letter serialization.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Story 4.4 drain-exhaustion safety fields are not verified after production dead-letter serialization. evidence: Tests inspect typed records and mocked publish calls but do not prove the wire payload carries the non-replayable flag, reason, committed range, and attempt count.
status: open

### DW-288: The BMAD renderer's documented empty `customization.workflow.open_spec` override has no regression test.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: customization.workflow.open_spec
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: The BMAD renderer's documented empty `customization.workflow.open_spec` override has no regression test. evidence: Restoring the prior empty-value rejection would prevent `bmad-build` activation without failing any discovered renderer test.
status: open

### DW-289: BMAD sprint planning permits the same numeric epic-story identity to produce multiple rows when titles differ.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: BMAD sprint planning permits the same numeric epic-story identity to produce multiple rows when titles differ. evidence: Duplicate detection compares the full title-derived key instead of the `(epic_num, story_num)` identity.
status: open

### DW-290: BMAD sprint planning can crash outside its structured error contract on a malformed `development_status` value.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: BMAD sprint planning can crash outside its structured error contract on a malformed `development_status` value. evidence: `build_status` converts any truthy value with `dict(...)` without first requiring a mapping.
status: open

### DW-291: The Story 4.5 durability-race classifier does not reject contradictory actor acceptance and rejection/conflict signals.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: The Story 4.5 durability-race classifier does not reject contradictory actor acceptance and rejection/conflict signals. evidence: Simultaneous `ActorAccepted` and `ActorRejected` or `ActorConflictSignalled` values can flow into a nominal classification as internally consistent.
status: open

### DW-292: The Story 4.5 evidence validator can report success when Python assertions are disabled.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-293: The Story 4.5 evidence validator accepts truthy non-boolean invariant values.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-294: The Story 4.5 source-binding validator does not fail when an evidence-relevant source path is omitted.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-295: Live-lane packaging guardrail still matches only the exact `dotnet test tests/Hexalith.EventStore.Server.Tests/` substring and does not cover `.csproj`, unquoted alternate path, or `--project` equivalents.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: dotnet test tests/Hexalith.EventStore.Server.Tests/
reason: source_spec: `_bmad-output/implementation-artifacts/spec-gh-31400593510-fix-ci-cd.md` summary: Live-lane packaging guardrail still matches only the exact `dotnet test tests/Hexalith.EventStore.Server.Tests/` substring and does not cover `.csproj`, unquoted alternate path, or `--project` equivalents. evidence: Blind-hunter and edge-case review of the CI fix noted realistic alternate invocation forms that would evade the exact-substring forbid while still running Server.Tests as a suite; hardening was deferred to keep this hotfix scoped to the failing CI assertions and Design Notes golden shapes.
status: open

### DW-296: Builds `dapr-init` still uses one shared version for CLI install and runtime init, so EventStore cannot pin CLI 1.18.0 with runtime 1.18.1 without a submodule change.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-297: The concurrent integration workflow's Dapr 1.18.0 runtime pin cannot reproduce the OQ8 packet's validator-pinned Dapr 1.18.1 fresh capture.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
archived: 2026-09-18

### DW-298: The concurrent live-lane guardrail can miss equivalent full Server.Tests invocations.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md` summary: The concurrent live-lane guardrail can miss equivalent full Server.Tests invocations. evidence: Exact substring and selector-presence checks do not reject `.csproj`, `--project`, normalized/quoted paths, or a second unfiltered direct xUnit assembly invocation; robust command-level parsing belongs to the CI guardrail follow-up.
status: open

### DW-299: The concurrent Dapr-version guard can miss job-level or differently quoted YAML overrides.

origin: migrated from legacy ledger ("Deferred from: spec-gh-29567058321-fix-ci-cd review (2026-08-08)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md` summary: The concurrent Dapr-version guard can miss job-level or differently quoted YAML overrides. evidence: Its regex inspects only single-quoted definitions and checks the environment-variable reference separately from the initialization step, so an effective override can evade the assertion; structural YAML validation is required.
status: open

### DW-300: Execute the shared `dapr-init` legacy runtime fallback with a fake Dapr executable at action level.

origin: migrated from legacy ledger ("Deferred from: Story 4.15 Step 4 review (2026-08-11)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-gh-31415412092-fix-ci-cd.md` summary: Execute the shared `dapr-init` legacy runtime fallback with a fake Dapr executable at action level. evidence: Structural guards prove the fallback expression, but an action-level harness would additionally prove the resolved legacy value reaches the quoted `dapr init --runtime-version` invocation.
status: open

### DW-301: Make the selector-based Git subprocess harness portable to Windows.

origin: migrated from legacy ledger ("Deferred from: Story 4.15 Step 4 review (2026-08-11)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md` summary: Make the selector-based Git subprocess harness portable to Windows. evidence: Current bounded nonblocking pipe handling uses POSIX selector behavior and is exercised only on non-Windows hosts.
status: open

### DW-302: Add one overall deadline spanning all Git identity subprocesses.

origin: migrated from legacy ledger ("Deferred from: Story 4.15 Step 4 review (2026-08-11)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md` summary: Add one overall deadline spanning all Git identity subprocesses. evidence: Each Git call is bounded independently, but many sequential calls can exceed an operator's intended total validation deadline.
status: open

### DW-303: Bound every validator input file before parsing or hashing it.

origin: migrated from legacy ledger ("Deferred from: Story 4.15 Step 4 review (2026-08-11)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md` summary: Bound every validator input file before parsing or hashing it. evidence: Git output is bounded, but evidence, document, and JSON input sizes are not governed by one fail-closed limit.
status: open

### DW-304: Write sanitized fresh-capture outputs atomically.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: Story 4.15 Step 4 review (2026-08-11)"), 2026-08-30
archived: 2026-09-18

### DW-305: Reject symlinks throughout fresh capture inputs and output directories.

origin: migrated from legacy ledger ("Deferred from: Story 4.15 Step 4 review (2026-08-11)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md` summary: Reject symlinks throughout fresh capture inputs and output directories. evidence: Final closure artifacts reject symlinks, while the fresh capture path and raw CTRF inputs do not apply the same policy.
status: open

### DW-306: Add cryptographic reviewer identity and attestation to Story 4.15 receipts.

origin: migrated from legacy ledger ("Deferred from: Story 4.15 Step 4 review (2026-08-11)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md` summary: Add cryptographic reviewer identity and attestation to Story 4.15 receipts. evidence: Receipts are content-bound by hash and exact reviewer text but do not authenticate who produced the approval.
status: open

### DW-307: Retain bounded raw execution logs or equivalent replayable command evidence for pre-review commands.

origin: migrated from legacy ledger ("Deferred from: Story 4.15 Step 4 review (2026-08-11)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md` summary: Retain bounded raw execution logs or equivalent replayable command evidence for pre-review commands. evidence: The execution record preserves command identities and counts but not the underlying output needed to independently audit each reported result.
status: open

### DW-308: Bind the closure-assembly commit identity after the Story 4.15 artifacts land.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: Story 4.15 Step 4 review (2026-08-11)"), 2026-08-30
archived: 2026-09-18

### DW-309: [HIGH] Dead-letter republish if mark-save fails after broker accept (reconfirmed, group-1 review).

origin: migrated from legacy ledger ("Deferred from: code review of spec-4-4-committed-event-publication-recovery (2026-08-11)"), 2026-08-30
location: AggregateActor.cs:1674-1709
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-4-committed-event-publication-recovery.md` summary: [HIGH] Dead-letter republish if mark-save fails after broker accept (reconfirmed, group-1 review). evidence: `CompleteDrainExhaustionAsync` publishes then `MarkDeadLettered` + `SaveStateAsync`; if save fails after broker acceptance, the next exhaustion turn publishes again. Already on ledger from prior 4.4 / mislabeled 3.13 entries; reconfirmed against `AggregateActor.cs:1674-1709`.
status: open

### DW-310: [MEDIUM] `Normalize` does not dedupe duplicate MessageIds (reconfirmed, group-1 review).

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: code review of spec-4-4-committed-event-publication-recovery (2026-08-11)"), 2026-08-30
archived: 2026-09-18

### DW-311: [MEDIUM] Commit-batch index staging order is not asserted by tests (reconfirmed, group-1 review).

origin: migrated from legacy ledger ("Deferred from: code review of spec-4-4-committed-event-publication-recovery (2026-08-11)"), 2026-08-30
location: AggregateActor.cs:688-727
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-4-committed-event-publication-recovery.md` summary: [MEDIUM] Commit-batch index staging order is not asserted by tests (reconfirmed, group-1 review). evidence: Existing commit-batch test asserts `SetStateAsync(publication-index)` occurred but not before the first commit `SaveStateAsync`. Already on ledger; reconfirmed against `AggregateActor.cs:688-727`.
status: done 2026-12-12
resolution: Verified `AggregateActor.cs` stages `UnpublishedPublicationIndex.StateKey` strictly before the event-commit `SaveStateAsync()` (lines 1759-1827). Strengthened `ProcessCommand_EventsCommittedAndPublicationSucceeds_StagesIndexEntryInTheCommitBatch` and `ProcessCommand_PublishSucceeds_ReleasesTheIndexEntryInTheTerminalBatch` with ordered call recording, and added regression tests in `PublicationRecoveryActivationTests` proving atomic event-commit staging, publish-failure drain staging order, aborted-batch isolation when the first event-commit `SaveStateAsync()` fails, and multi-command owner preservation and cleanup order.

### DW-312: ResolveWithin uses Ordinal StartsWith on Path.GetFullPath roots — case-insensitive hosts can theoretically mismatch path identity; Linux CI primary path is Ordinal-correct.

origin: migrated from legacy ledger ("Deferred from: code review of 3-13-deployed-runtime-parity-closure.md (2026-08-11)"), 2026-08-30
location: DeployedRuntimeParityClosureTests.cs:5255
reason: ResolveWithin uses Ordinal StartsWith on Path.GetFullPath roots — case-insensitive hosts can theoretically mismatch path identity; Linux CI primary path is Ordinal-correct. [`DeployedRuntimeParityClosureTests.cs:5255`]
status: open

### DW-313: FieldNameIsSupportSafe fragment matching can false-positive legitimate names (e.g. tokenizer) — no colliding fields in the Story 3.13 evidence schema today.

origin: migrated from legacy ledger ("Deferred from: code review of 3-13-deployed-runtime-parity-closure.md (2026-08-11)"), 2026-08-30
location: DeployedRuntimeParityClosureTests.cs:4134
reason: FieldNameIsSupportSafe fragment matching can false-positive legitimate names (e.g. tokenizer) — no colliding fields in the Story 3.13 evidence schema today. [`DeployedRuntimeParityClosureTests.cs:4134`]
status: open

### DW-314: LimitationsContainMutationProhibitions accepts weak keyword substrings — unrelated prose containing package/registry can pass.

origin: migrated from legacy ledger ("Deferred from: code review of 3-13-deployed-runtime-parity-closure.md (2026-08-11)"), 2026-08-30
location: DeployedRuntimeParityClosureTests.cs:4282
reason: LimitationsContainMutationProhibitions accepts weak keyword substrings — unrelated prose containing package/registry can pass. [`DeployedRuntimeParityClosureTests.cs:4282`]
status: open

### DW-315: ResolveWithin TOCTOU between RejectReparsePoint and later file open — theoretical race after reparse checks.

origin: migrated from legacy ledger ("Deferred from: code review of 3-13-deployed-runtime-parity-closure.md (2026-08-11)"), 2026-08-30
location: DeployedRuntimeParityClosureTests.cs:5260
reason: ResolveWithin TOCTOU between RejectReparsePoint and later file open — theoretical race after reparse checks. [`DeployedRuntimeParityClosureTests.cs:5260`]
status: open

### DW-316: RunGit/ComputePinnedBuildsToolSha256 sync-over-async via GetAwaiter().GetResult() — test-helper style; not on product await paths.

origin: migrated from legacy ledger ("Deferred from: code review of 3-13-deployed-runtime-parity-closure.md (2026-08-11)"), 2026-08-30
location: DeployedRuntimeParityClosureTests.cs:5334
reason: RunGit/ComputePinnedBuildsToolSha256 sync-over-async via GetAwaiter().GetResult() — test-helper style; not on product await paths. [`DeployedRuntimeParityClosureTests.cs:5334`]
status: open

### DW-317: ValueIsSupportSafe misses private IPs embedded in non-URI free text — retained evidence is primarily structured JSON/URI values.

origin: migrated from legacy ledger ("Deferred from: code review of 3-13-deployed-runtime-parity-closure.md (2026-08-11)"), 2026-08-30
location: DeployedRuntimeParityClosureTests.cs:4155
reason: ValueIsSupportSafe misses private IPs embedded in non-URI free text — retained evidence is primarily structured JSON/URI values. [`DeployedRuntimeParityClosureTests.cs:4155`]
status: open

### DW-318: Sealed evidence packet no longer validates at HEAD — validate_source_binding hashes worktree files, and docs/ci.md plus docs/concepts/architecture-overview.md drifted via later commits; exits 1 with AssertionError: docs/ci.md, while all 17 rows were OK at 2321205b. Duplicates and confirms the pre-existing entry above.

origin: migrated from legacy ledger ("Deferred from: code review of spec-4-5-append-durability-race-evidence (2026-08-11)"), 2026-08-30
location: evidence/story-4-5/0776785f.../validate-evidence.py:178
reason: Sealed evidence packet no longer validates at HEAD — validate_source_binding hashes worktree files, and docs/ci.md plus docs/concepts/architecture-overview.md drifted via later commits; exits 1 with AssertionError: docs/ci.md, while all 17 rows were OK at 2321205b. Duplicates and confirms the pre-existing entry above. [`evidence/story-4-5/0776785f.../validate-evidence.py:178`]
status: open
decision: 2026-08-31 Implement verified change — Implement the concrete change described by DW-318, add focused regression coverage, and update any directly affected contract or operator documentation.

### DW-319: No test or CI step ever executes validate-evidence.py, unlike every sibling evidence directory which is pinned by a blocking Contracts.Tests/Packaging fact; the hash binding can decouple with all required checks green. Blocked on the item above.

origin: migrated from legacy ledger ("Deferred from: code review of spec-4-5-append-durability-race-evidence (2026-08-11)"), 2026-08-30
location: evidence/story-4-5/0776785f.../validate-evidence.py:203
reason: No test or CI step ever executes validate-evidence.py, unlike every sibling evidence directory which is pinned by a blocking Contracts.Tests/Packaging fact; the hash binding can decouple with all required checks green. Blocked on the item above. [`evidence/story-4-5/0776785f.../validate-evidence.py:203`]
status: open

### DW-320: No binding between a committed capture and the receipt of the run that produced it — append-durability-race.json armedAtUtc falls inside the post-mutation window, not the race-test-results.json window; disclosed in prose but not machine-checked.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: code review of spec-4-5-append-durability-race-evidence (2026-08-11)"), 2026-08-30
archived: 2026-09-18

### DW-321: retryCount derives from unfiltered AllocationAttempts while AppendDurabilityRaceControl is a singleton registered into both the primary and replica hosts; mitigated by serial collection execution and disclosed in allocatorIdentityLimitation.

origin: migrated from legacy ledger ("Deferred from: code review of spec-4-5-append-durability-race-evidence (2026-08-11)"), 2026-08-30
location: AppendDurabilityRaceSession.cs:148
reason: retryCount derives from unfiltered AllocationAttempts while AppendDurabilityRaceControl is a singleton registered into both the primary and replica hosts; mitigated by serial collection execution and disclosed in allocatorIdentityLimitation. [`AppendDurabilityRaceSession.cs:148`]
status: open

### DW-322: MetadataKey_StaleEtagUpdate_IsRejected no longer touches a metadata key; renaming would break commands.md, the validate-evidence.py MUTATIONS map, and the committed receipts.

origin: migrated from legacy ledger ("Deferred from: code review of spec-4-5-append-durability-race-evidence (2026-08-11)"), 2026-08-30
location: ActorConcurrencyConflictTests.cs:130
reason: MetadataKey_StaleEtagUpdate_IsRejected no longer touches a metadata key; renaming would break commands.md, the validate-evidence.py MUTATIONS map, and the committed receipts. [`ActorConcurrencyConflictTests.cs:130`]
status: open

### DW-323: Redaction gate uses `! rg …`, so an rg failure (exit 2) inverts to success and reports clean having scanned nothing.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: code review of spec-4-5-append-durability-race-evidence (2026-08-11)"), 2026-08-30
archived: 2026-09-18

### DW-324: commands.md leaks errexit from the mutation wrapper, uses `exit 2` in the canonical-overwrite guard (closes an interactive shell), and runs the redact/hash block on unguarded variables.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: code review of spec-4-5-append-durability-race-evidence (2026-08-11)"), 2026-08-30
archived: 2026-09-18

### DW-325: concurrency-conflict.md Common Causes bullet 1 describes an optimistic-transaction rejection that cannot arise on the current actor commit path, since nothing supplies an etag there; page is otherwise correctly hedged.

origin: migrated from legacy ledger ("Deferred from: code review of spec-4-5-append-durability-race-evidence (2026-08-11)"), 2026-08-30
location: docs/reference/problems/concurrency-conflict.md:14
reason: concurrency-conflict.md Common Causes bullet 1 describes an optimistic-transaction rejection that cannot arise on the current actor commit path, since nothing supplies an etag there; page is otherwise correctly hedged. [`docs/reference/problems/concurrency-conflict.md:14`]
status: open

### DW-326: The ADD-fencing decision recorded as Deferred has no tracked owner or trigger — no append-fencing story exists in epics.md or sprint-status.yaml.

origin: migrated from legacy ledger ("Deferred from: code review of spec-4-5-append-durability-race-evidence (2026-08-11)"), 2026-08-30
location: _bmad-output/planning-artifacts/architecture.md:558
reason: The ADD-fencing decision recorded as Deferred has no tracked owner or trigger — no append-fencing story exists in epics.md or sprint-status.yaml. [`_bmad-output/planning-artifacts/architecture.md:558`]
status: open
decision: 2026-08-31 Implement verified change — Implement the concrete change described by DW-326, add focused regression coverage, and update any directly affected contract or operator documentation.

### DW-327: Story 4.5 provider profile is a source literal validated against itself (daprRuntime "1.18.1", redisImage "redis:6") and the two deterministic classes lack Collection/Trait attributes — deferred to the approved append-fencing follow-up, which must re-capture across multiple provider profiles anyway, so fixing runtime attribution and test placement is cheapest as part of that multi-profile capture.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: code review of spec-4-5-append-durability-race-evidence (2026-08-11)"), 2026-08-30
archived: 2026-09-18

### DW-328: Story 4.5 evidence packet left partially updated by the 2026-08-11 review: harness and validator patched (D1/D2/D4/D5) but the live re-capture could not run — DaprTestContainerFixture probes localhost:50005/50006 while Dapr CLI 1.18 publishes placement/scheduler on 6050/6060, and the local control plane is 1.18.2 against a packet claiming 1.18.1. validate-evidence.py fails until a fresh capture regenerates the receipts, source-state.md, and evidence-sha256.txt.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: code review of spec-4-5-append-durability-race-evidence (2026-08-11)"), 2026-08-30
archived: 2026-09-18

### DW-329: Classifier completeness lives only in a docstring — "covers all twenty reachable classification names" is true today (verified: 20 distinct names, 22-row table covers all 20), but adding a 21st branch would fail no test.

origin: migrated from legacy ledger ("Deferred from: code review of spec-4-5-append-durability-race-evidence loop 2 (2026-08-11)"), 2026-08-30
location: AppendDurabilityRaceClassifierTests.cs:44
reason: Classifier completeness lives only in a docstring — "covers all twenty reachable classification names" is true today (verified: 20 distinct names, 22-row table covers all 20), but adding a 21st branch would fail no test. [`AppendDurabilityRaceClassifierTests.cs:44`]
status: open

### DW-330: The dead-arm removal substitutes the literal `true` for the `rawConflictRejected` variable in the `RecognizedRejectionOrConflict` position; correct under the current infrastructure gate, but widening that gate would silently report a new status as a recognized conflict rejection, and no table row can cover the unreachable input.

origin: migrated from legacy ledger ("Deferred from: code review of spec-4-5-append-durability-race-evidence loop 2 (2026-08-11)"), 2026-08-30
location: AppendDurabilityRaceClassifier.cs:151
reason: The dead-arm removal substitutes the literal `true` for the `rawConflictRejected` variable in the `RecognizedRejectionOrConflict` position; correct under the current infrastructure gate, but widening that gate would silently report a new status as a recognized conflict rejection, and no table row can cover the unreachable input. [`AppendDurabilityRaceClassifier.cs:151`]
status: open

### DW-331: No schema history documents the `append-durability-race.json` 2 to 3 or `generic-etag-control.json` 1 to 2 version bumps that `validate-evidence.py` now hard-asserts; a future reader cannot distinguish a schema-3 capture from a schema-2 one without diffing the test source.

origin: migrated from legacy ledger ("Deferred from: code review of spec-4-5-append-durability-race-evidence loop 2 (2026-08-11)"), 2026-08-30
location: append-durability-race.json
reason: No schema history documents the `append-durability-race.json` 2 to 3 or `generic-etag-control.json` 1 to 2 version bumps that `validate-evidence.py` now hard-asserts; a future reader cannot distinguish a schema-3 capture from a schema-2 one without diffing the test source. [`validate-evidence.py:92`]
status: open

### DW-332: `generic-probe-not-attempted` encodes harness state as a provider observation and can appear in a genuine non-mutation capture when `gateWaitException` short-circuits the probe block, not only when the key-addressability perturbation is armed.

origin: migrated from legacy ledger ("Deferred from: code review of spec-4-5-append-durability-race-evidence loop 2 (2026-08-11)"), 2026-08-30
location: AppendDurabilityRaceLiveSidecarTests.cs:320
reason: `generic-probe-not-attempted` encodes harness state as a provider observation and can appear in a genuine non-mutation capture when `gateWaitException` short-circuits the probe block, not only when the key-addressability perturbation is armed. [`AppendDurabilityRaceLiveSidecarTests.cs:320`]
status: open

### DW-333: Add an AppHost model test for the two new drain-bound environment forwards.

origin: migrated from legacy ledger ("Deferred from: code review of spec-4-5-append-durability-race-evidence loop 2 (2026-08-11)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Add an AppHost model test for the two new drain-bound environment forwards. evidence: Direct options-binding tests cover `MaxDrainAttempts` and `MaxOutstandingPublicationEntries`, but no normally run test proves the AppHost forwards either parent value to the `eventstore` resource.
status: open

### DW-334: Restrict append-durability race conflict recognition to known concurrency exception identities.

origin: migrated from legacy ledger ("Deferred from: code review of spec-4-5-append-durability-race-evidence loop 2 (2026-08-11)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Restrict append-durability race conflict recognition to known concurrency exception identities. evidence: `AppendDurabilityRaceLiveSidecarTests` currently treats every `InvalidOperationException` as a recognized concurrency conflict, so unrelated infrastructure failures can satisfy the evidence gate.
status: open

### DW-335: Reject contradictory sequence-two durability classifications when either writer reported rejection.

origin: migrated from legacy ledger ("Deferred from: code review of spec-4-5-append-durability-race-evidence loop 2 (2026-08-11)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Reject contradictory sequence-two durability classifications when either writer reported rejection. evidence: `AppendDurabilityRaceClassifier` classifies both surviving writes plus one retry as consistent without checking the raw response or actor rejection flags.
status: open

### DW-336: Validate provider package signature evidence and canonical NuGet.org URLs.

origin: migrated from legacy ledger ("Deferred from: code review of spec-4-5-append-durability-race-evidence loop 2 (2026-08-11)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Validate provider package signature evidence and canonical NuGet.org URLs. evidence: `RuntimeIdentityValidator.ValidatePackageManifest` requires the signature field and `nuget_url` property names but does not validate their values, allowing arbitrary signature objects or off-domain package URLs.
status: open

### DW-337: Fetch enough Git history for OQ8 integration evidence validation.

origin: migrated from legacy ledger ("Deferred from: code review of spec-4-5-append-durability-race-evidence loop 2 (2026-08-11)"), 2026-08-30
location: github/workflows/integration.yml
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Fetch enough Git history for OQ8 integration evidence validation. evidence: `.github/workflows/integration.yml` checks out with `fetch-depth: 1`, while `validate-oq8-platform-evidence.py` requires the older landed source object `4b0a7b1d3628a857f131cfbff99030714aefc747` for tree, ancestry, and file checks.
status: open

### DW-338: Validate OCI layer descriptors in the retained image graph.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-11)"), 2026-08-30
location: DeployedRuntimeParityClosureTests.cs
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Validate OCI layer descriptors in the retained image graph. evidence: The retained `child-linux-*.manifest.raw` files carry seven layer descriptors each whose digests and sizes are never checked; `"layers"` appears in `DeployedRuntimeParityClosureTests.cs` only as `new JsonArray()` in synthetic fixtures, so the pass path validates layer-less manifests no registry would accept.
status: open

### DW-339: Exercise the release-provenance and deployment-authority validators against a real artifact.

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-11)"), 2026-08-30
archived: 2026-09-18

### DW-340: Publish the structured runtime-log schema outside the Story 3.13 test file.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-11)"), 2026-08-30
location: DeployedRuntimeParityClosureTests.cs
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Publish the structured runtime-log schema outside the Story 3.13 test file. evidence: Retained smoke logs are line-oriented text (`platform=`, `container_state=running|0`, `attempts=18`) while the pass-path validators parse JSON objects with `child_digest`, `readiness_result`, and `failure_class`. Reopen trigger 5 asks the Hexalith.Builds smoke-contract owner to emit records against a schema specified nowhere outside `DeployedRuntimeParityClosureTests.cs`.
status: open

### DW-341: Anchor and scaffold the AC4 acceptance-receipt location.

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-11)"), 2026-08-30
archived: 2026-09-18

### DW-342: Bind the outer evidence manifest's own bytes to a hash.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-11)"), 2026-08-30
archived: 2026-09-18

### DW-343: Disclose concurrent Epic 4 and docs changes carried inside the Story 3.13 review range.

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-11)"), 2026-08-30
archived: 2026-09-18

### DW-344: Handle child-process termination failure and cover the git wait timeout.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-11)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Handle child-process termination failure and cover the git wait timeout. evidence: `WaitForProcessExit` orphans a child when both the kill and the 5-second post-kill wait fail, and no test drives a git invocation past the 30-second window, so neither the previous nor the hardened timeout behavior is observed by the suite.
status: open

### DW-345: Refresh retained evidence `checked_at` timestamps after byte rewrites.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-11)"), 2026-08-30
archived: 2026-09-18

### DW-346: HIGH - Story 1.21 must repair Epic 1 frozen evidence corrupted by the SDK-token sweep in `089369bb`, under its own authority record.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-11)"), 2026-08-30
archived: 2026-09-18

### DW-347: Reseal or revert Story 4.5's self-invalidating evidence packet.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-11)"), 2026-08-30
archived: 2026-09-18

### DW-348: Exercise every provider-state response through the normal provider-verification lane.

origin: migrated from legacy ledger ("Deferred from: code review of spec-frontcomposer-11-24-runtime-identity-successor (2026-08-12)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-frontcomposer-11-24-runtime-identity-successor.md` summary: Exercise every provider-state response through the normal provider-verification lane. evidence: The registry test invokes most of the 19 state seams but discards their results, while the sole real-Kestrel Pact test covers only `command-unauthorized`; incorrect HTTP-visible results for the remaining states can therefore remain green.
status: open

### DW-349: Add an intentionally mismatching Pact test for contract-failure classification and process exit.

origin: migrated from legacy ledger ("Deferred from: code review of spec-frontcomposer-11-24-runtime-identity-successor (2026-08-12)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-frontcomposer-11-24-runtime-identity-successor.md` summary: Add an intentionally mismatching Pact test for contract-failure classification and process exit. evidence: The only executable `PactInteractionVerifier.VerifyAsync` test covers a matching Pact; no test proves native exit code `1` becomes `interaction.contract-failed`, a failed final verdict, and process exit code `4`.
status: open

### DW-350: Verify Pact playback continues after runtime-identity drift when host startup succeeds.

origin: migrated from legacy ledger ("Deferred from: code review of spec-frontcomposer-11-24-runtime-identity-successor (2026-08-12)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-frontcomposer-11-24-runtime-identity-successor.md` summary: Verify Pact playback continues after runtime-identity drift when host startup succeeds. evidence: Identity tests cover validator flags and the 19-input application test injects startup failure, so no executable test proves a mismatched identity still runs all 19 interactions and retains the identity failure verdict.
status: open

### DW-351: Add an AppHost model test for the drain-bound environment forwarding contract.

origin: migrated from legacy ledger ("Deferred from: code review of spec-frontcomposer-11-24-runtime-identity-successor (2026-08-12)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-frontcomposer-11-24-runtime-identity-successor.md` summary: Add an AppHost model test for the drain-bound environment forwarding contract. evidence: Direct option-binding tests cover `MaxDrainAttempts` and `MaxOutstandingPublicationEntries`, but no normal test proves AppHost forwards either value to the EventStore resource environment.
status: open

### DW-352: Pin the restored sprint-status decision comments with a guard.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-13)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Pin the restored sprint-status decision comments with a guard. evidence: 116 comment lines across 24 keys were restored from baseline `1d6e9321`, but only the three Story 1.20 lines are protected by a test. The restoring finding's own text warns "the next YAML round-trip will delete the rest again". The restoration is correct; the guard gap predates this chunk.
status: open

### DW-353: Record a disposition for every checked chunk-2 patch bullet.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-13)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Record a disposition for every checked chunk-2 patch bullet. evidence: Eighteen of the twenty-five `[Review][Patch]` bullets in the chunk-2 block are checked `[x]` while still reading as the raw finding; only seven carry an "APPLIED 2026-08-12" note, so the record does not say what changed for the rest.
status: open

### DW-354: Make `RebindIndex` fail loudly instead of throwing from `Directory.Move`.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-13)"), 2026-08-30
location: DeployedRuntimeParityClosureTests.cs:6441
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Make `RebindIndex` fail loudly instead of throwing from `Directory.Move`. evidence: `DeployedRuntimeParityClosureTests.cs:6441` moves the evidence directory to a digest-named path; when a mutation leaves the index bytes unchanged, or the `manifests` array is empty, the move raises `IOException` rather than exercising the rejection path the case was written for.
status: open

### DW-355: Share one `archive_root` separator normalizer between the package validators.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-13)"), 2026-08-30
location: DeployedRuntimeParityClosureTests.cs:2771
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Share one `archive_root` separator normalizer between the package validators. evidence: `ValidatePackageBytes` (`DeployedRuntimeParityClosureTests.cs:2771`) and `ExpectedCoreFilesFor` normalize `archive_root` independently, so repeated or platform-alternate trailing separators can make the two validators disagree on the same recovered 14-archive set.
status: open

### DW-356: Replace the five Windows early-return vacuous passes in the container-publishing governance suite with real skips.

status: done 2026-09-05
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-14-corrective-oci-provenance-release (2026-08-21)"), 2026-08-30
archived: 2026-09-18

### DW-357: Clean up the release-evidence codec hygiene cluster.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-14-corrective-oci-provenance-release (2026-08-21)"), 2026-08-30
location: n/a
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-14-corrective-oci-provenance-release.md` summary: Clean up the release-evidence codec hygiene cluster. evidence: `_nuspec_identity(package_bytes)` is called with a `Path` and immediately does `zipfile.ZipFile(Path(package_bytes))`; `_parse_timestamp` uses `value.replace("Z", "+00:00")`, replacing every `Z` rather than a trailing designator; `validate_identity:441` compares the index digest to `children[0]` only, never to `children[1]` nor the two children to each other; `EXPECTED_PACKAGE_COUNT = 14` is a fourth uncross-checked copy of the package count; and `validate_packet_files` re-hashes each Builds helper immediately after `_verify_bound_file` performed the identical check. All are gated by the codec re-freeze decision.
status: open

### DW-358: Give `observations.json` semantic validation instead of checksum-only coverage.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-14-corrective-oci-provenance-release (2026-08-21)"), 2026-08-30
location: observations.json
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-14-corrective-oci-provenance-release.md` summary: Give `observations.json` semantic validation instead of checksum-only coverage. evidence: The codec never opens `observations.json`; it is bound only through `packet-sha256.txt`, which is regenerated whenever the packet is rebuilt. The GitHub Release asset list and the "all 14 visible on NuGet.org" claim therefore rest on an unvalidated file. Cross-checked by hand during this review: all 14 `github_release.assets` digests and sizes do match `packages[].sha256`/`size`, so the claim is factually true today.
status: open
decision: 2026-09-06 Keep deferred
decision: 2026-09-06 Keep deferred

### DW-359: Decide whether the OCI image index should carry provenance annotations.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-14-corrective-oci-provenance-release (2026-08-21)"), 2026-08-30
archived: 2026-09-18

### DW-360: Cross-check the three JSON canonicalisers against one shared fixture.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-14-corrective-oci-provenance-release (2026-08-21)"), 2026-08-30
location: release_evidence_codec.py:69
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-14-corrective-oci-provenance-release.md` summary: Cross-check the three JSON canonicalisers against one shared fixture. evidence: `canonical_bytes` (`release_evidence_codec.py:69`, compact, `ensure_ascii=False`), `_publisher_canonical_bytes` (`:489`, `indent=2`, default `ensure_ascii=True`) and the C# `CanonicalJsonBytes` (`CorrectiveOciProvenanceReleaseTests.cs:1011`, `Utf8JsonWriter` default `JavaScriptEncoder`) can diverge on non-ASCII and HTML-sensitive characters. The tests work around this by re-canonicalising `release-identity.json` through Python only; no test asserts the three encoders agree byte-for-byte.
status: open
decision: 2026-09-06 Keep packet stable
decision: 2026-09-06 Keep packet stable

### DW-361: Bound nuspec parsing against oversized archives and entity expansion.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-14-corrective-oci-provenance-release (2026-08-21)"), 2026-08-30
location: release_evidence_codec.py:466
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-14-corrective-oci-provenance-release.md` summary: Bound nuspec parsing against oversized archives and entity expansion. evidence: `_nuspec_identity` (`release_evidence_codec.py:466`) calls `element_tree.fromstring` on a nuspec read straight out of a retained `.nupkg` with no size cap and no entity-expansion defence. The packet bytes are repository-controlled today, so this is hardening rather than a live exposure.
status: open
decision: 2026-09-06 Keep deferred
decision: 2026-09-06 Keep deferred

### DW-362: Prove the issue-comment snapshot is complete before asserting "exactly one authority and one receipt".

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-14-corrective-oci-provenance-release (2026-08-21)"), 2026-08-30
location: release_evidence_codec.py:770-790
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-14-corrective-oci-provenance-release.md` summary: Prove the issue-comment snapshot is complete before asserting "exactly one authority and one receipt". evidence: `release_evidence_codec.py:770-790` validates ordering, uniqueness and issue affinity of the retained snapshot but has no total-count or last-page marker, so a truncated or paginated snapshot can satisfy the exactly-one authority and exactly-one receipt claims on incomplete data.
status: open
decision: 2026-09-06 Keep current schema
decision: 2026-09-06 Keep current schema

### DW-363: Decouple the authority-window theory from the frozen timestamps and split the seven-scenario mutation Fact.

status: done 2026-09-05
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-14-corrective-oci-provenance-release (2026-08-21)"), 2026-08-30
archived: 2026-09-18

### DW-364: Split the governed release path into its own reusable workflow file so legacy callers stop having to grant `attestations: write` and `id-token: write`.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-14-corrective-oci-provenance-release (2026-08-21, D5 disposition)"), 2026-08-30
archived: 2026-09-18

### DW-365: Unify Roslynator package families under a single `roslynator` family in Hexalith.Builds central package audit.

origin: migrated from legacy ledger ("Deferred from: CI/CD xUnit v3 restore failure fix (2026-08-21)"), 2026-08-30
location: audit-central-package-versions.ps1
reason: source_spec: `_bmad-output/implementation-artifacts/spec-gh-32485211318-fix-ci-cd.md` summary: Unify Roslynator package families under a single `roslynator` family in Hexalith.Builds central package audit. evidence: `Roslynator.Analyzers` and `Roslynator.Formatting.Analyzers` are declared under separate single-package families (`package:roslynator.analyzers` and `package:roslynator.formatting.analyzers`) rather than a coordinated suite in `Get-PackageFamily` (`audit-central-package-versions.ps1`).
status: open

### DW-366: Link `FsCheck.Xunit.v3` to the `xunit` rollback group in Hexalith.Builds package audit.

origin: migrated from legacy ledger ("Deferred from: CI/CD xUnit v3 restore failure fix (2026-08-21)"), 2026-08-30
location: FsCheck.Xunit.v3
reason: source_spec: `_bmad-output/implementation-artifacts/spec-gh-32485211318-fix-ci-cd.md` summary: Link `FsCheck.Xunit.v3` to the `xunit` rollback group in Hexalith.Builds package audit. evidence: `FsCheck.Xunit.v3` is tracked in a separate family (`package:fscheck.xunit.v3`) rather than being linked to the `xunit` family or rollback group, which risks partial upgrades across dependent testing packages.
status: open

### DW-367: Commit `56aa0fec` does not describe the change it carries; the Story 3.13 disposition verifier landed under an unrelated `release_evidence_handlers` subject.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-21, chunk 1)"), 2026-08-30
location: tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs
severity: medium
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Commit `56aa0fec` does not describe the change it carries; the Story 3.13 disposition verifier landed under an unrelated `release_evidence_handlers` subject. evidence: `56aa0fec` is titled `feat(release_evidence_handlers): add v3 codec for corrective release packet and initial handler setup`, yet it carries the 2,514-line Story 3.13 disposition verifier in `tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs`, the disposition envelope and its sidecar, the story record, both spec files, `docs/ci.md`, and `sprint-status.yaml` — 8 of its 23 files are Story 3.13 scope. Conventional Commits is a tracked project rule and semantic-release consumes these subjects. Already merged to `main`, so not fixable without history rewrite. severity: medium
status: open

### DW-368: `ForeignLineageTokens` is hand-maintained with no completeness guard.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-21, chunk 1)"), 2026-08-30
location: DeployedRuntimeParityClosureTests.cs:113-127
severity: medium
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: `ForeignLineageTokens` is hand-maintained with no completeness guard. evidence: `DeployedRuntimeParityClosureTests.cs:113-127` omits the two explicitly voided subject digests `394292a2…` and `93d70d51…` and the historical proof-packet digest `349e0998…`. Compounding this, the retained subject's own `limitations[4]` names `394292a2` and `fa2d1c99` as void facts, and `limitations` is not among the six sections `RejectForeignLineage` scans (`DispositionIdentitySections:198-206`), so those tokens would not be caught there either. Already recorded on the spec Defer list. severity: medium
status: open

### DW-369: Malformed provenance labels beyond the declared three can neither pass nor be declared.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-21, chunk 1)"), 2026-08-30
location: DeployedRuntimeParityClosureTests.cs:4313-4360
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Malformed provenance labels beyond the declared three can neither pass nor be declared. evidence: `DeployedRuntimeParityClosureTests.cs:4313-4360` rejects any retained config label whose value equals `MalformedLabelValue` but is absent from `MalformedProvenanceLabels`, while the cardinality check `malformed.Length != platforms.Length * MalformedProvenanceLabels.Length` simultaneously forbids declaring the extra rows. Not live for the frozen `v3.94.1` configs (exactly 3 labels × 2 platforms, verified on disk); a robustness gap only for a successor candidate whose configs differ. severity: low
status: open

### DW-370: Two canonicalizers define one authority with no equivalence test.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-21, chunk 1)"), 2026-08-30
location: tools/release_evidence_handlers/v3.py:76
severity: medium
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Two canonicalizers define one authority with no equivalence test. evidence: Python `canonical_bytes` (`tools/release_evidence_handlers/v3.py:76`, reached via the 11-line `tools/release_evidence_codec.py` facade) authors the envelope bytes, while C# `CanonicalDispositionBytes` verifies them; nothing tests that the two agree for non-ASCII input or line separators. Already recorded on the spec Defer list, but the Code Map still points at the pre-facade `release_evidence_codec.py:74`. severity: medium
status: open
decision: 2026-09-06 Keep deferred
decision: 2026-09-06 Keep deferred

### DW-371: Receipt `source_url` requires a GitHub commit anchor that cannot exist; the existing deferral's "pre-existing pattern inherited" rationale is false and is corrected here.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-21, chunk 1)"), 2026-08-30
archived: 2026-09-18

### DW-372: Mark or re-tier the heavyweight container-publish theories so the CI-gating Contracts lane is not paying for real `dotnet publish` cycles.

status: done 2026-09-05
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-14-corrective-oci-provenance-release (2026-08-21, chunk 2)"), 2026-08-30
archived: 2026-09-18

### DW-373: Document how a second corrective release adds a `v4` evidence handler; the v3 handler is a deliberate single-packet allowlist with no successor and no procedure.

status: done 2026-09-05
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-14-corrective-oci-provenance-release (2026-08-21, chunk 2)"), 2026-08-30
archived: 2026-09-18

### DW-374: The deferred-work ledger itself records a stale publication pin.

status: done 2026-09-05
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-14-corrective-oci-provenance-release (2026-08-21, chunk 2)"), 2026-08-30
archived: 2026-09-18

### DW-375: Replace the fixture-only Story 3.13 durable-source URL anchor with a GitHub-minted immutable acceptance reference before collecting the three production receipts.

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: bmad-build review closure of Story 3.13 (2026-08-22)"), 2026-08-30
archived: 2026-09-18

### DW-376: `PathIsWithin` (backing the new `disposition.location`/`disposition.directory` guards) has no reparse-point resolution.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-22, loop 2)"), 2026-08-30
location: tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:8187-8194
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: `PathIsWithin` (backing the new `disposition.location`/`disposition.directory` guards) has no reparse-point resolution. evidence: `tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:8187-8194` compares `Path.GetFullPath(...)` results with an ordinal `StartsWith`, unlike `ResolveWithin` elsewhere in the file, which is reparse-point safe. This reproduces this story's own already-deferred `ResolveWithin` ordinal-`StartsWith`/TOCTOU weakness class in a brand-new guard rather than reusing the hardened helper. Not live risk for the current developer-authored evidence tree; a robustness gap if the disposition directory is ever attacker-influenced. severity: low
status: open

### DW-377: `review_loop_iteration` frontmatter metadata does not track the number of review passes the spec itself narrates.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-22, loop 2)"), 2026-08-30
location: spec-3-13-deployed-runtime-parity-closure.md:7
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: `review_loop_iteration` frontmatter metadata does not track the number of review passes the spec itself narrates. evidence: `spec-3-13-deployed-runtime-parity-closure.md:7` stays `1` although the 2026-08-22 diff alone narrates three distinct passes (the 2026-08-21 loop, its loop-1 historical ledger, and the 2026-08-22 closure). Cosmetic; the same field was previously corrected from `7` to `13` in an earlier chunk of this story. severity: low
status: open

### DW-378: "Review Closure" sections collapse many granular historical findings into a few broad bullets, discarding per-finding traceability.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-22, loop 2)"), 2026-08-30
location: spec-3-13-deployed-runtime-parity-closure.md:210-218
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: "Review Closure" sections collapse many granular historical findings into a few broad bullets, discarding per-finding traceability. evidence: The "Review Closure (2026-08-22)" section (`spec-3-13-deployed-runtime-parity-closure.md:210-218`) resolves roughly twenty individually-numbered findings from the preceding historical ledger via 5 broad bullets, one of which alone bundles eight unrelated changes, while explicitly leaving every underlying checkbox unchecked ("authoritative over the unchecked historical rows above"). A future auditor cannot trace a specific historical finding to its specific resolution. Same documentation-completeness gap already noted once before in this story's chunk-2 review ("eighteen of the twenty-five chunk-2 patch bullets are checked with no disposition text"). severity: low
status: open

### DW-379: The `depends_on_corrective_release` / `corrective_release_owner: "3.14"` intentional-pairing claim in `docs/ci.md` is untested.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-22, loop 2)"), 2026-08-30
location: docs/ci.md
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: The `depends_on_corrective_release` / `corrective_release_owner: "3.14"` intentional-pairing claim in `docs/ci.md` is untested. evidence: `tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4549-4558` correctly gives `depends_on_corrective_release` its own diagnostic separate from the authorization-flag group, but `docs/ci.md:375`'s claim that a `true` value paired with `corrective_release_owner: "3.14"` is an intentional, non-authorizing scheduling reference (not a dependency) is asserted by no test. severity: low
status: open

### DW-380: `MalformedProvenanceLabels` (a cached static field) and its new platform/config-file counterpart (a recomputed local) are inconsistent, and the local re-reads/re-parses `index.raw` from disk on every call.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-22, loop 2)"), 2026-08-30
location: tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4317-4318
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: `MalformedProvenanceLabels` (a cached static field) and its new platform/config-file counterpart (a recomputed local) are inconsistent, and the local re-reads/re-parses `index.raw` from disk on every call. evidence: `tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4317-4318` derives `platforms`/`configFiles` locally from the retained index children on each invocation of `RejectDispositionDefects`, instead of caching once like the sibling `MalformedProvenanceLabels` field. Minor repeated I/O, not a correctness defect for the current two-platform fixture. severity: low
status: open

### DW-381: The Story 3.15 Test Architect receipt (`bmad:murat`) has no externally-checkable anchor comparable to the two GitHub-issue-comment-backed owner receipts.

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-22, loop 3)"), 2026-08-30
archived: 2026-09-18

### DW-382: `closure.json` declares `deployed_runtime_parity: "available"` and a non-null `selected_deployed_identity` even when `acceptances.receipts` is empty.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-22, loop 3)"), 2026-08-30
archived: 2026-09-18

### DW-383: `RejectDispositionManifest`'s new directory allow-list branch (`actualDirectories.All(allowedDirectories.Contains)`) has no negative test planting an unlisted stray directory.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-23, loop 4)"), 2026-08-30
location: acceptances/<envelope-hash>/junk/
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: `RejectDispositionManifest`'s new directory allow-list branch (`actualDirectories.All(allowedDirectories.Contains)`) has no negative test planting an unlisted stray directory. evidence: Every existing negative case for the disposition-manifest closed inventory (`resealed-stray-file`, `resealed-stray-acceptance-file`, `role-filename-mismatch`, `undeclared-sidecar`, `stale-envelope-directory`) plants a file, never an unlisted directory (e.g. `acceptances/<envelope-hash>/junk/`), so the directory-allow-list branch added in this diff is unproven. `tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:5381-5394`. severity: low
status: open

### DW-384: `RejectDispositionManifest`'s directory/file enumeration is not reparse-point-safe, the same weakness class already deferred above for `PathIsWithin` (loop 2), now present at a second call site.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-23, loop 4)"), 2026-08-30
location: tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:5386-5392, 5401-5405
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: `RejectDispositionManifest`'s directory/file enumeration is not reparse-point-safe, the same weakness class already deferred above for `PathIsWithin` (loop 2), now present at a second call site. evidence: `Directory.GetDirectories(dispositionRoot, "*", SearchOption.AllDirectories)` and `DispositionFilesUnder`'s `Directory.GetFiles(...)` call, unlike `ResolveWithin` elsewhere in the file, follow reparse points without exclusion. A symlink planted inside the disposition directory could evade the closed-inventory check the same way it could evade `PathIsWithin`. Requires repo write access to exploit. `tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:5386-5392, 5401-5405`. severity: low
status: open

### DW-385: `DispositionSpecificLimitations` hardcodes three full sentences of frozen evidence prose as C# string literals with no automated cross-check against the frozen JSON file.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-23, loop 4)"), 2026-08-30
location: review-subject.json
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: `DispositionSpecificLimitations` hardcodes three full sentences of frozen evidence prose as C# string literals with no automated cross-check against the frozen JSON file. evidence: A third, positionally-coupled source of truth for text that also lives in the frozen `review-subject.json`/envelope evidence — the same duplicate-source-of-truth pattern this diff fixed for the retained manifest arrays (`RetainedManifestFiles`/`-EntryCounts`/`-Bases`, tupled together) but left unfixed here. Evidence is frozen, so live drift risk is theoretical unless a future revalidation trigger amends it. `tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:188-206`. severity: low
status: open

### DW-386: `role-filename-mismatch`, `undeclared-sidecar`, and `stale-envelope-directory` silently moved from a soft acceptance-layer diagnostic to a hard whole-envelope failure, undocumented in Design Notes.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-23, loop 4)"), 2026-08-30
location: tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:857-927
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: `role-filename-mismatch`, `undeclared-sidecar`, and `stale-envelope-directory` silently moved from a soft acceptance-layer diagnostic to a hard whole-envelope failure, undocumented in Design Notes. evidence: Previously these three mutations left `Verified: true` and only blocked `story_may_be_done`, under reason codes `acceptance.receipt_set`/`acceptance.receipt_directory`. This diff moves them to the disposition-manifest layer, where they now set `Verified: false` under `disposition.manifest`. A real contract change to what `Verified` means for any caller, and it appears to be a strengthening rather than a regression, but the spec's Design Notes do not call out the shift. `tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:857-927`. severity: low
status: open

### DW-387: The "Suggested Review Order" section's absolute line-number anchors into four sibling files have no re-derivation task tied to them.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-23, loop 4)"), 2026-08-30
archived: 2026-09-18

### DW-388: Story 3.15's lifecycle surfaces disagree as committed and no test cross-checks them.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-24, loop 5)"), 2026-08-30
archived: 2026-09-18

### DW-389: One of the three Story 3.15 digests published in `docs/ci.md` is bound by no test.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-24, loop 5)"), 2026-08-30
archived: 2026-09-18

### DW-390: The date-rollover fix uses an optional `validationTime` parameter, preserving the silence that caused the original defect.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-24, loop 5)"), 2026-08-30
location: DeployedRuntimeParityClosureTests.cs:4204-4212
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: The date-rollover fix uses an optional `validationTime` parameter, preserving the silence that caused the original defect. evidence: `DispositionStoryMayBeDone(..., DateTimeOffset? validationTime = null)` at `DeployedRuntimeParityClosureTests.cs:4204-4212` defaults to real `DateTimeOffset.UtcNow`. Four of five call sites (`:2970`, `:3241`, `:3248`, `:3655`) still take that default; only `:3781` threads the fixture time. Correct for those fixtures today; the recurrence trap is that a future fixture-time test can forget to thread it and silently stop firing. severity: low
status: open

### DW-391: Ledger hygiene across the six appended blocks, with nothing validating any of it.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-24, loop 5)"), 2026-08-30
location: deferred-work.md:1409
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: Ledger hygiene across the six appended blocks, with nothing validating any of it. evidence: `source_spec` switches from absolute to repo-relative paths mid-file; the "bmad-build review closure of Story 3.13 (2026-08-22)" entry near `deferred-work.md:1409` is the only new entry with no `severity:` key; two entries filed under a Story 3.13 heading declare a Story 3.15 `source_spec`, so heading-grouped and `source_spec`-grouped sweeps disagree; and the reparse-point weakness is deferred twice with no shared id. The DW6 governance suite is 19/19 skipped (`[Fact(Skip = "ATDD red phase -- DW6 deferred-work governance checker and story artifacts are not implemented.")]`), and the executable AWK gate in `ProofPacketValidatorIntegrityTests.cs:864-870` is scoped to three Story 1.20 headings only. severity: low
status: open

### DW-392: The historical-tree location guard is proven against a fabricated repository layout.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-24, loop 5)"), 2026-08-30
location: nested/<sha>
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: The historical-tree location guard is proven against a fabricated repository layout. evidence: `DispositionInsideHistoricalEvidenceTreeFailsClosed` (`DeployedRuntimeParityClosureTests.cs:3088,3101`) passes `cleanupRoot`, a temp directory, as `repositoryRoot`, unlike its sibling `MisnamedDispositionDirectoryFailsClosed` which passes the real root. The disjunct is exercised against a synthesized `nested/<sha>` path rather than the real frozen `fa2d1c99...` tree, and passes only because `disposition.location` is diagnosed before any missing-repository-file check. severity: low
status: open

### DW-393: The new checksum-manifest mutation theory omits non-string and whitespace-only `file` values.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-24, loop 5)"), 2026-08-30
location: DeployedRuntimeParityClosureTests.cs:3456-3474
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-13-deployed-runtime-parity-closure.md` summary: The new checksum-manifest mutation theory omits non-string and whitespace-only `file` values. evidence: `DuplicateOrEmptyChecksumManifestDeclarationFailsClosed` (`DeployedRuntimeParityClosureTests.cs:3456-3474`) covers duplicate and empty `file` values only. A non-string JSON value (e.g. `42`) or a whitespace-only value would route to `internal.exception` or to a different diagnostic rather than the `envelope.retained_checksum_manifests` code the theory asserts. severity: low
status: open

### DW-394: `docs/ci.md` flattens the known receipt-authenticity asymmetry for Story 3.15.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-13-deployed-runtime-parity-closure (2026-08-24, loop 5)"), 2026-08-30
archived: 2026-09-18

### DW-395: Story 3.13's three role-bound acceptances are a self-attestation, not independent three-party review.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: Story 3.13 acceptance collection (2026-08-24)"), 2026-08-30
archived: 2026-09-18

### DW-396: The development-gitlink guard encodes "deliberately independent of the release pin" as a permanent inequality, so a legitimate submodule bump onto the release pin fails a test with no failure meaning.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-14-corrective-oci-provenance-release.md (2026-08-24)"), 2026-08-30
archived: 2026-09-18

### DW-397: No executable guard asserts that the release caller's pinned reusable-workflow SHA is reachable on the Hexalith.Builds remote rather than only in a local object store.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-14-corrective-oci-provenance-release.md (2026-08-24)"), 2026-08-30
location: github/workflows/release.yml:103,110
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-14-corrective-oci-provenance-release.md` summary: No executable guard asserts that the release caller's pinned reusable-workflow SHA is reachable on the Hexalith.Builds remote rather than only in a local object store. evidence: `.github/workflows/release.yml:103,110` pin `builds-execution-sha`, and the story record's warning that a rotation target must exist on the remote was deleted in `f2d2575c` with nothing replacing it. This is the defect that produced the chunk-A+B blocking Decision, when `63409393…` was pinned while it existed only on an unpushed branch (it has since been merged to Builds `main` and superseded by `a07078ad…`). Deferred 2026-08-24 by owner decision: an unresolvable `uses:` SHA already fails the Release dispatch at startup — the quarantined run `32347773728` failure mode — so nothing publishes silently, and every candidate guard costs either network plus auth inside the Tier-1 CI-gating Contracts lane or a `origin/main` remote-tracking ref that a CI submodule checkout may not populate (and which reds on force-pushes it should not judge). The recurring drift class is closed separately by binding the `docs/ci.md` pin prose to `ApprovedBuildsReleaseSha`. severity: low
status: open
decision: 2026-09-06 Honor keep-open decision
decision: 2026-09-06 Honor keep-open decision
decision: 2026-09-01 Keep open

### DW-398: The Story 3.13 closure-packet gate `ValidateAcceptances` still enforces the unmintable `#story-3-13-<hash>-<role>` commit anchor that only a fixture can satisfy.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 2)"), 2026-08-30
archived: 2026-09-18

### DW-399: `author_association` requirements diverge between the registry authority source and acceptance receipts, and the divergence was resolved downward to keep real evidence passing.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 2)"), 2026-08-30
archived: 2026-09-18

### DW-400: The OCI `created` provenance labels are self-comparing in tests and unchecked by the codec, and the retained child configs carry a malformed truncated value.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 2)"), 2026-08-30
location: CorrectiveOciProvenanceReleaseTests.cs:118
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` summary: The OCI `created` provenance labels are self-comparing in tests and unchecked by the codec, and the retained child configs carry a malformed truncated value. evidence: `CorrectiveOciProvenanceReleaseTests.cs:118` sets `expected ??= ExpectedLabels(observedCreated)` where `observedCreated` is read from the first child config, so child 1 compares to itself; `v3.py:134 _expected_labels` omits `created` from the five enforced keys. Both retained configs carry `org.opencontainers.image.created = "2026-08-20T11"`, truncated at the first colon, inside the selected identity.
status: open
decision: 2026-09-06 Build corrective successor — Create the versioned corrective packet, validate timestamps independently, and collect new governed evidence.
decision: 2026-09-06 Build corrective successor — Create the versioned corrective packet, validate timestamps independently, and collect new governed evidence.
decision: 2026-09-01 Build successor packet — Enforce a canonical OCI creation timestamp, produce corrected child configs, reseal the successor packet, and collect required authorization.

### DW-401: Two Production-smoke guards are green by construction -- `redirect_count` and `observed_runtime_platform` can never disagree with what they are checked against.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 2)"), 2026-08-30
location: capture-corrected-deployed-runtime-parity-smokes.py
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` summary: Two Production-smoke guards are green by construction -- `redirect_count` and `observed_runtime_platform` can never disagree with what they are checked against. evidence: `capture-corrected-deployed-runtime-parity-smokes.py` invokes `curl` without `--location`, so `num_redirects` is structurally 0 and the verifier's `redirect_count != 0` check cannot fire; `observed_runtime_platform` comes from `docker image inspect {{.Os}}/{{.Architecture}}`, i.e. the metadata `--platform` already selected. Separately, `smokes/*.log` are canonical JSON restatements of `smoke-results.json`, so the log-versus-summary comparison is between two hand-written documents rather than a retained transcript.
status: open

### DW-402: `FrozenStory314PacketRemainsByteForByteUnchanged` hashes a single file despite asserting whole-packet immutability.

status: done 2026-09-01
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 2)"), 2026-08-30
archived: 2026-09-18

### DW-403: The `_bmad-output/test-artifacts/` gate artifacts backing the Test Architect receipt disagree with the matrix they summarize and cite a nonexistent test method.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 2)"), 2026-08-30
archived: 2026-09-18

### DW-404: The Hexalith.Builds gitlink was rotated to the tip of origin/main while the release workflow pin was left behind.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 2)"), 2026-08-30
archived: 2026-09-18

### DW-405: BLOCKING, OWNER DECISION -- the next Release run fails at container publish, after NuGet packages are already pushed, because the mandatory `ContainerProvenanceCreated` input is not supplied by the pinned Builds publisher.

status: done 2026-08-31
origin: migrated from legacy ledger ("bmad-build code review of spec-3-15-corrected-deployed-runtime-parity-closure.md (2026-08-25, loop 3)"), 2026-08-30
archived: 2026-09-18

### DW-406: OWNER ACTION -- Story 3.15 has no dedicated acceptance issue, and the three superseded receipts were spliced onto Story 3.14's thread.

status: done 2026-08-31
origin: migrated from legacy ledger ("bmad-build code review of spec-3-15-corrected-deployed-runtime-parity-closure.md (2026-08-25, loop 3)"), 2026-08-30
archived: 2026-09-18

### DW-407: No guard asserts the pinned Builds release SHA is reachable on the Builds remote; the only availability check reads the local clone.

origin: migrated from legacy ledger ("bmad-build code review of spec-3-15-corrected-deployed-runtime-parity-closure.md (2026-08-25, loop 3)"), 2026-08-30
location: references/Hexalith.Builds
severity: medium
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: medium summary: No guard asserts the pinned Builds release SHA is reachable on the Builds remote; the only availability check reads the local clone. evidence: `ContainerPublishingGovernanceTests` asserts the pin only as a string, and `CorrectiveOciProvenanceReleaseTests` runs `git cat-file -e <sha>^{commit}` inside `references/Hexalith.Builds`, which a commit on an unpushed local branch also satisfies. A pin that exists only locally makes the reusable-workflow `uses:` ref unresolvable at dispatch -- the defect that already shipped once with `63409393`. Verified today that `a07078ad` and `22a578b5` are both contained in `origin/main`, so this is a missing guard rather than a live break.
status: open
decision: 2026-09-06 Honor prior decision
decision: 2026-09-06 Honor prior decision

### DW-408: The `.gitattributes` normalization guard enumerates only `*.raw`, leaving 56 `.nupkg` and every digest-bound `.json`/`.txt`/`.log` file unguarded.

origin: migrated from legacy ledger ("bmad-build code review of spec-3-15-corrected-deployed-runtime-parity-closure.md (2026-08-25, loop 3)"), 2026-08-30
location: story-3-15/**/*.nupkg binary
severity: medium
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: medium summary: The `.gitattributes` normalization guard enumerates only `*.raw`, leaving 56 `.nupkg` and every digest-bound `.json`/`.txt`/`.log` file unguarded. evidence: `DigestBearingRawOciEvidenceIsBinary` enumerates `git ls-files "*.raw"` only. Deleting the `story-3-15/**/*.nupkg binary` line while keeping `story-3-15/** text eol=lf` turns all 14 story-3-15 packages into text, breaking every `packages.items[*].sha256` binding on a `core.autocrlf=true` checkout, with the suite still green on Linux CI. This loop added `*.py text eol=lf` for the SHA-pinned verifiers, but the enumerating guard was not generalized.
status: open

### DW-409: The multi-RID `org.opencontainers.image.created` assertion compares the artifact to itself.

origin: migrated from legacy ledger ("bmad-build code review of spec-3-15-corrected-deployed-runtime-parity-closure.md (2026-08-25, loop 3)"), 2026-08-30
location: org.opencontainers.image.created
severity: medium
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: medium summary: The multi-RID `org.opencontainers.image.created` assertion compares the artifact to itself. evidence: `CorrectiveOciProvenanceReleaseTests` sets `expected ??= ExpectedLabels(observedCreated)` where `observedCreated` is read out of the first child config, so the emitted label is compared against itself rather than against the `-p:ContainerProvenanceCreated` input. Replacing the label value with a build-time `UtcNow` keeps the suite green. The indirection was necessary while the MSBuild fallback made the value unpredictable; now that the input is mandatory it is a stale weakening.
status: done 2026-11-24
resolution: Assert both creation labels against the publisher-supplied UTC instant in each SDK archive child and reject valid but different timestamps. All 21 corrective OCI tests passed.

### DW-410: The Story 3.13 closure acceptance contract still requires the commit anchor that GitHub cannot mint, while the disposition lane was migrated to `#issuecomment-<id>`.

origin: migrated from legacy ledger ("bmad-build code review of spec-3-15-corrected-deployed-runtime-parity-closure.md (2026-08-25, loop 3)"), 2026-08-30
location: /v1
severity: medium
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: medium summary: The Story 3.13 closure acceptance contract still requires the commit anchor that GitHub cannot mint, while the disposition lane was migrated to `#issuecomment-<id>`. evidence: `DeployedRuntimeParityClosureTests.ValidateAcceptances` still builds `<commit-url>#story-3-13-<subject>-<role>` and requires source schema `.../v1`, so only the fixture can satisfy it; the disposition path was moved to the GitHub-minted anchor and `/v2`. The two acceptance surfaces now use different, mutually unsatisfiable anchor contracts. Out of lane for Story 3.15 and left to the 3.13 lane.
status: open

### DW-411: The `_bmad-output/test-artifacts/` gate PASS was withdrawn this loop but not regenerated.

origin: migrated from legacy ledger ("bmad-build code review of spec-3-15-corrected-deployed-runtime-parity-closure.md (2026-08-25, loop 3)"), 2026-08-30
location: _bmad-output/test-artifacts/
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: low summary: The `_bmad-output/test-artifacts/` gate PASS was withdrawn this loop but not regenerated. evidence: `gate-decision.json`, `e2e-trace-summary.json`, and `traceability-matrix.md` were scored at `source_sha` 516f2489 against subject `bb58d691` and reported `PASS` with a vacuous `p1_status: MET` over an empty P1 set. They are now explicitly marked SUPERSEDED with a banner rather than regenerated, because the trace workflow owns their production.
status: open

### DW-412: v3's timestamp parser is looser than v1's, so the frozen predecessor's timestamps are validated by the weaker rule.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 4 chunk 1)"), 2026-08-30
location: tools/release_evidence_handlers/v3.py:456-465
severity: medium
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: medium summary: v3's timestamp parser is looser than v1's, so the frozen predecessor's timestamps are validated by the weaker rule. evidence: `v1._parse_time` requires a strict `YYYY-MM-DDThh:mm:ss[.ffffff]Z` shape and rejects naive datetimes. The v3 code that `v1` delegates predecessor validation to still uses `value.replace("Z", "+00:00")` (`tools/release_evidence_handlers/v3.py:456-465`), which replaces every `Z` in the string, accepts a space separator, and accepts arbitrary non-UTC offsets. The hardening stops at the module boundary. Deferred because `v3.py` is the frozen Story 3.14 verifier and any edit re-mints the Story 3.15 subject.
status: open

### DW-413: Retained-file `size` has no upper bound and every retained and discovered file is read whole into memory.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 4 chunk 1)"), 2026-08-30
location: n/a
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: low summary: Retained-file `size` has no upper bound and every retained and discovered file is read whole into memory. evidence: `_binding` requires `size` to be a positive integer with no cap, and `_verify_file` / `_validate_inventory` `read_bytes()` each retained file plus every file the inventory `rglob` walk discovers. A packet declaring or containing multi-gigabyte files exhausts memory before any verdict is reached. Bounded in practice by the packet being local and produced by the assembler.
status: open
decision: 2026-09-06 Build bounded handler — Create a successor handler with per-file and aggregate limits, then remint and verify it.
decision: 2026-09-06 Build bounded handler — Create a successor handler with per-file and aggregate limits, then remint and verify it.

### DW-414: The dispatch-table consistency guards cannot fire with the current single-entry constant tables.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 4 chunk 1)"), 2026-08-30
location: tools/validate-corrected-deployed-runtime-parity.py:44-52
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: low summary: The dispatch-table consistency guards cannot fire with the current single-entry constant tables. evidence: `_verify_dispatch_table` (`tools/validate-corrected-deployed-runtime-parity.py:44-52`) and the two set-comparison checks in `_load_handler` (`tools/validate-corrective-release-evidence.py:66,72`) guard against a future misconfiguration -- registering a handler without pinning it -- that no current table can express, and no test constructs the inconsistent state. Accepted as future-proofing rather than removed.
status: open

### DW-415: The Production smoke results file is never checked for canonical byte form.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 4 chunk 1)"), 2026-08-30
location: n/a
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: low summary: The Production smoke results file is never checked for canonical byte form. evidence: `_validate_smokes` binds the results file by digest and validates its fields, but unlike the receipt, subject, and registry paths it never asserts `results_bytes == canonical_bytes(results)`. Non-canonical whitespace simply yields a different subject digest rather than a forgery vector, so this is a consistency gap rather than a hole.
status: open
decision: 2026-09-06 Version smoke contract — Add canonical-byte proof to a successor smoke schema and recollect governed evidence.
decision: 2026-09-06 Version smoke contract — Add canonical-byte proof to a successor smoke schema and recollect governed evidence.

### DW-416: All verifier failures collapse to exit code 1, so "the verifier itself was modified" is indistinguishable from "the evidence did not validate".

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 4 chunk 1)"), 2026-08-30
location: docs/ci.md
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: low summary: All verifier failures collapse to exit code 1, so "the verifier itself was modified" is indistinguishable from "the evidence did not validate". evidence: `main()` catches `(OSError, DispatchError, ValueError, json.JSONDecodeError)` and returns 1 for all of them. For a supply-chain gate, `DispatchError` (tampered or unpinned handler) deserves a distinct exit status from `EvidenceError`. Deferred because `docs/ci.md` and the test suite assert the current exit contract.
status: open

### DW-417: `"closure.json"` is hardcoded into the closed technical inventory while the CLI accepts an arbitrary evidence path and an independent `--packet-root`.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 4 chunk 1)"), 2026-08-30
location: tools/deployed_runtime_parity_handlers/v1.py:746
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: low summary: `"closure.json"` is hardcoded into the closed technical inventory while the CLI accepts an arbitrary evidence path and an independent `--packet-root`. evidence: `tools/deployed_runtime_parity_handlers/v1.py:746` excludes the literal `closure.json` from the stray-file sweep. A closure file under a different name at the packet root fails with a misleading "files outside the closed technical inventory"; a `--packet-root` pointing elsewhere leaves the closure file uncovered by the inventory entirely. Neither the argparse help nor the docstring records the constraint.
status: open
decision: 2026-09-06 Build aligned successor — Version both contracts, define one authoritative meaning, and remint the packet.
decision: 2026-09-06 Build aligned successor — Version both contracts, define one authoritative meaning, and remint the packet.

### DW-418: The `summary_bindings` deletion reduces `validate_packet_files`' standalone behavior inside a line range the Code Map freezes, leaving a vestigial `summaries` dict.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 4 chunk 1)"), 2026-08-30
location: v3.py:863-974
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: low summary: The `summary_bindings` deletion reduces `validate_packet_files`' standalone behavior inside a line range the Code Map freezes, leaving a vestigial `summaries` dict. evidence: The diff removes the one-shared-two-platform-summary check from `v3.validate_packet_files`, a public entry point, inside the Code Map's frozen `v3.py:863-974` "preserve v3 behavior" range. It is redundant today only because every present caller invokes `validate_identity` first (`v1.py:445-452`, `validate-corrective-release-evidence.py:108/115`), where the identical constraint is enforced at `v3.py:397`. Confirmed independently by three review layers as not-lost-verification; carried here as a frozen-range and dead-code note. The now-purposeless `summaries` cache at `v3.py:944-952` invites the reader to assume a guard is still present.
status: open

### DW-419: The pinned release publisher cannot supply the newly mandatory container creation timestamp, while a governance test encodes release-pin/gitlink inequality as policy.

status: done 2026-08-31
origin: migrated from legacy ledger ("Trusted-verifier hardening pass (2026-08-25) -- appended under the loop-4 heading"), 2026-08-30
archived: 2026-09-18

### DW-420: The legacy release job retains unused `attestations: write` and `id-token: write` permissions.

status: done 2026-09-06
origin: migrated from legacy ledger ("Trusted-verifier hardening pass (2026-08-25) -- appended under the loop-4 heading"), 2026-08-30
archived: 2026-09-18

### DW-421: Container provenance URL validation accepts unrelated hosts and malformed percent escapes instead of enforcing the repository-derived canonical URLs.

origin: migrated from legacy ledger ("Trusted-verifier hardening pass (2026-08-25) -- appended under the loop-4 heading"), 2026-08-30
location: Directory.Build.targets
severity: medium
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: medium summary: Container provenance URL validation accepts unrelated hosts and malformed percent escapes instead of enforcing the repository-derived canonical URLs. evidence: `Directory.Build.targets` checks only an HTTPS-shaped regex; values such as an unrelated repository URL or a path containing `%ZZ` pass and can enter OCI labels. Canonical URI derivation and validation belong to the corrective-publisher lane rather than this parity packet.
status: done 2026-11-24
resolution: Require the EventStore repository, declared version tag or source commit, and README at that commit. MSBuild controls accept the documented local commit URL and reject unrelated or malformed URLs.

### DW-422: The container provenance creation-time regex accepts calendar-impossible dates.

origin: migrated from legacy ledger ("Trusted-verifier hardening pass (2026-08-25) -- appended under the loop-4 heading"), 2026-08-30
location: Directory.Build.targets
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: low summary: The container provenance creation-time regex accepts calendar-impossible dates. evidence: `Directory.Build.targets` bounds month and day fields independently, so a value such as `2026-02-31T09:15:00Z` satisfies the claimed RFC 3339 validation. Correct calendar validation is a publisher/input-contract follow-up.
status: done 2026-11-24
resolution: Validate the exact UTC timestamp shape and Gregorian month length. MSBuild accepted four valid values including leap day and rejected four impossible dates.

### DW-423: The multi-RID provenance test compares the produced creation label to its first observed value rather than the supplied creation instant.

origin: migrated from legacy ledger ("Trusted-verifier hardening pass (2026-08-25) -- appended under the loop-4 heading"), 2026-08-30
location: n/a
severity: medium
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: medium summary: The multi-RID provenance test compares the produced creation label to its first observed value rather than the supplied creation instant. evidence: `CorrectiveOciProvenanceReleaseTests.RealMultiRidArchiveContainsExactProvenanceInBothChildConfigs` feeds `observedCreated` into `ExpectedLabels`, so two children can share the same wrong valid timestamp and still pass. The test should compare both labels directly with its `Created` input.
status: open

### DW-424: The container default-tag test never observes the tag value it claims was defaulted.

origin: migrated from legacy ledger ("Trusted-verifier hardening pass (2026-08-25) -- appended under the loop-4 heading"), 2026-08-30
location: n/a
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: low summary: The container default-tag test never observes the tag value it claims was defaulted. evidence: `ContainerPublicationDefaultsTagToProvenanceVersion` runs only `ValidateContainerProvenanceInputs` and checks exit zero; deleting or breaking the default assignment can leave that test green. A future publisher test should inspect the evaluated tag or produced archive.
status: done 2026-11-24
resolution: Read the evaluated ContainerImageTag from MSBuild and compare it with the provenance version. Removing the default in a disposable fixture leaves the value empty and fails the assertion.

### DW-425: The frozen Story 3.14 timestamp parser remains weaker than the strict Story 3.15 parser.

origin: migrated from legacy ledger ("Trusted-verifier hardening pass (2026-08-25) -- appended under the loop-4 heading"), 2026-08-30
location: tools/release_evidence_handlers/v3.py
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: low summary: The frozen Story 3.14 timestamp parser remains weaker than the strict Story 3.15 parser. evidence: `tools/release_evidence_handlers/v3.py` uses `value.replace("Z", "+00:00")` with `datetime.fromisoformat`, admitting spaces, arbitrary offsets, and other shapes that v1 rejects. Tightening the frozen predecessor contract is separate Story 3.14 evidence maintenance.
status: open

### DW-426: The packet inventory does not require the validated closure path to be the packet root's `closure.json`.

origin: migrated from legacy ledger ("Trusted-verifier hardening pass (2026-08-25) -- appended under the loop-4 heading"), 2026-08-30
location: closure.json
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: low summary: The packet inventory does not require the validated closure path to be the packet root's `closure.json`. evidence: `_validate_inventory` permits literal `closure.json` but checks only unexpected actual files, while the CLI accepts independent evidence and packet-root paths. A copied packet root without its own closure can validate against an external closure, which is a CLI/inventory contract follow-up.
status: open
decision: 2026-09-06 Build aligned successor — Create an aligned versioned closure/CLI contract and remint its evidence.
decision: 2026-09-06 Build aligned successor — Create an aligned versioned closure/CLI contract and remint its evidence.

### DW-427: The checked-in traceability gate artifacts remain superseded and do not cover the final Story 3.15 subject or current focused suite.

origin: migrated from legacy ledger ("Trusted-verifier hardening pass (2026-08-25) -- appended under the loop-4 heading"), 2026-08-30
location: _bmad-output/test-artifacts/gate-decision.json
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: low summary: The checked-in traceability gate artifacts remain superseded and do not cover the final Story 3.15 subject or current focused suite. evidence: `_bmad-output/test-artifacts/gate-decision.json`, `e2e-trace-summary.json`, and `traceability-matrix.md` explicitly describe a superseded collection while retaining PASS-shaped fields. Regeneration belongs to the trace workflow and is not evidence created by the parity verifier.
status: open

### DW-428: A remaining Story 3.13 acceptance path still requires an unmintable synthetic commit-fragment source contract.

origin: migrated from legacy ledger ("Trusted-verifier hardening pass (2026-08-25) -- appended under the loop-4 heading"), 2026-08-30
location: n/a
severity: medium
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: medium summary: A remaining Story 3.13 acceptance path still requires an unmintable synthetic commit-fragment source contract. evidence: `DeployedRuntimeParityClosureTests.ValidateAcceptances` retains the `#story-3-13-<hash>-<role>` commit anchor and v1 schema at live call sites, while genuine GitHub acceptances use issue-comment sources. This is Story 3.13 compatibility debt, not part of positive Story 3.15 closure.
status: open

### DW-429: The changed v3 issue-number normalization has no direct regression test.

origin: migrated from legacy ledger ("Trusted-verifier hardening pass (2026-08-25) -- appended under the loop-4 heading"), 2026-08-30
location: n/a
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: low summary: The changed v3 issue-number normalization has no direct regression test. evidence: `release_evidence_handlers.v3.repository_issue_html_url` rejects padded and non-ASCII digits, but the existing `AuthorityHtmlUrlFollowsTheAcceptedIssueUrl` test exercises the sibling codec implementation. A v3-focused mutation test is needed in the predecessor-maintenance lane.
status: open

### DW-430: `redirect_count == 0` is structurally unfireable and the new test now pins that property.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 6)"), 2026-08-30
location: tools/deployed_runtime_parity_handlers/v1.py:639
severity: medium
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: medium summary: `redirect_count == 0` is structurally unfireable and the new test now pins that property. evidence: The capture never passes `--location`, so curl's `num_redirects` is always 0; both the producer's `redirect_count == 0` and the verifier's `item["redirect_count"] != 0` (`tools/deployed_runtime_parity_handlers/v1.py:639`) can never fire. `CorrectedDeployedRuntimeParitySmokeCaptureTests.cs` now asserts `line.ShouldNotContain("--location")`, converting an already-acknowledged deferral into an asserted invariant.
status: open

### DW-431: The post-execution import-shadow backstop runs only on the success path and no test reaches it with a repository module loaded.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 6)"), 2026-08-30
location: tools/validate-corrected-deployed-runtime-parity.py:164
severity: medium
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: medium summary: The post-execution import-shadow backstop runs only on the success path and no test reaches it with a repository module loaded. evidence: `_verify_no_repository_import_shadows` (`tools/validate-corrected-deployed-runtime-parity.py:164`, called at `:280`) sits inside the `try` after `validate_packet_files` succeeds, so it can invalidate a verdict but cannot prevent a shadow module's side effects. `RepositoryLocalStandardLibraryShadowCannotExecute` fails earlier at the receipt-count check, so making the backstop a no-op changes no test outcome. The `sys.path` half of the protection is genuinely covered.
status: open
decision: 2026-09-06 Build identity backstop — Add post-import identity verification to a versioned dispatcher and remint its governed evidence.
decision: 2026-09-06 Build identity backstop — Add post-import identity verification to a versioned dispatcher and remint its governed evidence.

### DW-432: v3's timestamp parser is looser than v1's, so frozen-predecessor timestamps are checked by the weaker rule.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 6)"), 2026-08-30
location: tools/release_evidence_handlers/v3.py:456-465
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: low summary: v3's timestamp parser is looser than v1's, so frozen-predecessor timestamps are checked by the weaker rule. evidence: `tools/release_evidence_handlers/v3.py:456-465`. Carried forward from loop 4; re-confirmed unchanged at HEAD.
status: open

### DW-433: No size bound on retained files, and the nuspec decompression-bomb half of the earlier entry is still open.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 6)"), 2026-08-30
location: tools/deployed_runtime_parity_handlers/v1.py:161-185
severity: medium
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: medium summary: No size bound on retained files, and the nuspec decompression-bomb half of the earlier entry is still open. evidence: `tools/deployed_runtime_parity_handlers/v1.py:161-185` reads every retained and discovered file whole into memory with no upper bound on `size`. `tools/release_evidence_handlers/v3.py:436` still performs an uncapped `archive.read(nuspecs[0])`; loop 4's hardening closed only the entity-expansion half, so a small `.nupkg` declaring a huge `.nuspec` entry still expands unbounded before any check.
status: open
decision: 2026-09-06 Build bounded successor — Introduce per-entry and aggregate byte budgets in a successor handler and remint evidence.
decision: 2026-09-06 Build bounded successor — Introduce per-entry and aggregate byte budgets in a successor handler and remint evidence.

### DW-434: All failure modes collapse to exit 1 and, for loader failures, to a single message that hides the chained cause.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 6)"), 2026-08-30
location: tools/validate-corrected-deployed-runtime-parity.py:195-197
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: low summary: All failure modes collapse to exit 1 and, for loader failures, to a single message that hides the chained cause. evidence: `tools/validate-corrected-deployed-runtime-parity.py:195-197` re-raises every `_load_verified_module` exception as `DispatchError("trusted live handler could not be loaded")`, and `main()` prints only `str(error)`, so a syntax error, a missing dependency and a tampered handler are indistinguishable. A tampered verifier is likewise indistinguishable from invalid evidence.
status: open

### DW-435: Roughly 90 lines of security-critical loader code are duplicated across the two dispatchers with no sync test.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 6)"), 2026-08-30
location: _begin/_end_trusted_import_environment
severity: medium
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: medium summary: Roughly 90 lines of security-critical loader code are duplicated across the two dispatchers with no sync test. evidence: `_is_repository_path`, `_module_is_repository_local`, `_begin/_end_trusted_import_environment`, `_load_verified_module` and `_verify_imported_file` exist in both `tools/validate-corrected-deployed-runtime-parity.py:113-243` and `tools/validate-corrective-release-evidence.py:85-162`, with divergent signatures (`relative` vs `path`) and the release copy missing the docstrings the parity copy carries. Nothing asserts the twins stay in sync, and the bytes-`TypeError` defect is present in both.
status: open

### DW-436: Several distinct fail-closed branches share one message, so no test can show which clause fired.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 6)"), 2026-08-30
location: tools/deployed_runtime_parity_handlers/v1.py:855
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: low summary: Several distinct fail-closed branches share one message, so no test can show which clause fired. evidence: `tools/deployed_runtime_parity_handlers/v1.py:855` raises `GitHub acceptance source is not authenticated to the rostered owner` for eight or-ed conditions, and is the single expected message for both `ReceiptSourceAnchoredOnForeignLineageIssueFailsClosed` and all three cases of `ReceiptSourceIdentityMustResolveToOneComment`. The registry path has the same shape.
status: open
decision: 2026-09-06 Build diagnostic successor — Define stable distinct diagnostics in a successor handler and recollect evidence.
decision: 2026-09-06 Build diagnostic successor — Define stable distinct diagnostics in a successor handler and recollect evidence.

### DW-437: The two timestamp-rejected owner comments are named in three documents but retained nowhere, and the `dab64f5f` pair was never annotated.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 6)"), 2026-08-30
location: 3-15-corrected-deployed-runtime-parity-closure.md:70-76
severity: medium
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: medium summary: The two timestamp-rejected owner comments are named in three documents but retained nowhere, and the `dab64f5f` pair was never annotated. evidence: `3-15-corrected-deployed-runtime-parity-closure.md:70-76`, the proof packet and `docs/ci.md` all state that comments `5409140199` and `5409147909` were marked `SUPERSEDED -- INVALID TIMESTAMP-MISMATCH ATTEMPT`, but no bytes for either are retained under `evidence/story-3-15/`, so the claim is unverifiable from the repository. The `dab64f5f` owner comments `5408186984`/`5408189299` received no equivalent annotation and remain acceptance-shaped JSON on the now-allowlisted `#352` thread; their rejection rests solely on `subject_sha256` inequality.
status: open
decision: 2026-08-31 Implement verified change — Implement the concrete change described by DW-437, add focused regression coverage, and update any directly affected contract or operator documentation.

### DW-438: The Code Map's frozen fence was extended and its line anchors were not refreshed.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 6)"), 2026-08-30
location: tests/Hexalith.EventStore.Contracts.Tests/Packaging/CorrectiveOciProvenanceReleaseTests.cs:317-603,1124-1235
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: low summary: The Code Map's frozen fence was extended and its line anchors were not refreshed. evidence: The Code Map marks `tests/Hexalith.EventStore.Contracts.Tests/Packaging/CorrectiveOciProvenanceReleaseTests.cs:317-603,1124-1235` as frozen ("do not extend its frozen candidate contract"). This change inserted 156 lines at `:895`, growing the file 1291 -> 1447, so the `1124-1235` anchor now lands on `CopyDirectory`/`LoadIdentity`/`MutateNuspecRepositoryUrl` instead of the helpers it named. The three added tests are dispatcher-trust tests rather than candidate-contract extensions, so the letter of the note holds, but the anchors are stale.
status: done 2026-11-24
resolution: Anchor the complete mutation test and canonical JSON helpers to 67c645ab02b21ffcb7bef9530e524e4510e36d27. Verified their named symbols and line ranges in that Git blob.

### DW-439: Two submodule gitlink bumps rode into a Story 3.15 evidence commit undeclared.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 6)"), 2026-08-30
location: references/Hexalith.FrontComposer
severity: medium
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: medium summary: Two submodule gitlink bumps rode into a Story 3.15 evidence commit undeclared. evidence: Commit `67c645ab` bumps `references/Hexalith.FrontComposer` `a229be7e` -> `596e286f` and `references/Hexalith.Tenants` `09c746b3` -> `daf6c76c` alongside the spec entry that asserts "No replacement acceptance, deployment, publication, registry, consumer, predecessor, commit, or push action was performed." Neither the spec change log, the story record, `deferred-work.md` nor `docs/ci.md` mentions them. Both targets were verified contained in their submodules' `origin/main`, so no dangling gitlink is published -- this is unrecorded scope, the known concurrent-loop absorption pattern.
status: done 2026-11-24
resolution: Record the exact FrontComposer and Tenants gitlink changes in 67c645ab and distinguish them from the Story 3.15 hardening. Both Git deltas and target ancestry were verified.

### DW-440: `RealMultiRidArchiveContainsExactProvenanceInBothChildConfigs` is build-state dependent, not code dependent.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 6)"), 2026-08-30
location: tests/Hexalith.EventStore.Contracts.Tests/Packaging/CorrectiveOciProvenanceReleaseTests.cs:55-88
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: low summary: `RealMultiRidArchiveContainsExactProvenanceInBothChildConfigs` is build-state dependent, not code dependent. evidence: `tests/Hexalith.EventStore.Contracts.Tests/Packaging/CorrectiveOciProvenanceReleaseTests.cs:55-88` shells out to `dotnet publish -p:RuntimeIdentifiers="linux-musl-x64;linux-musl-arm64"` with no preceding RID-aware restore. It failed once with `NETSDK1047: Assets file ... doesn't have a target for 'net10.0/linux-musl-x64'` and passed on an immediate identical re-run, so its result depends on whether `obj/project.assets.json` already carries those RIDs.
status: open

### DW-441: Nothing enforces deferred-work ledger format -- every governance test is skipped.

origin: migrated from legacy ledger ("Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-08-25, loop 6)"), 2026-08-30
location: tests/Hexalith.EventStore.DeferredWorkGovernance.Tests/
severity: medium
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: medium summary: Nothing enforces deferred-work ledger format -- every governance test is skipped. evidence: All `Dw6*` cases in `tests/Hexalith.EventStore.DeferredWorkGovernance.Tests/` carry `[Fact(Skip = ...)]` (Dw6Bookkeeping 4, Dw6LedgerSweep 4, Dw6CheckerReport 5, Dw6GovernanceVocabulary 6) and both `Dw4DeferredWorkDispositionAtddTests` cases are skipped as well. This is why the loop-6 block could be appended with missing `severity:` fields, absolute machine-local `source_spec` paths, and duplicate entries without any gate objecting.
status: done 2026-11-24
resolution: Check numbered headings, unique active IDs and explicit statuses in the maintained Python validator. Both local documentation wrappers enforce the result. Three CLI regression tests pass. Historical migration reconciliation remains tracked by DW-456.

### DW-442: SUPERSEDES the loop-3 entry stating that opening a dedicated Story 3.15 acceptance issue and requesting acceptances "is an Ask First action and was not performed" -- it was subsequently performed.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: Story 3.15 loop-6 authorized batch landing (2026-08-25)"), 2026-08-30
archived: 2026-09-18

### DW-443: Ledger-format repair notice for the trusted-verifier hardening block filed under the loop-4 heading.

status: done 2026-09-06
origin: migrated from legacy ledger ("Deferred from: Story 3.15 loop-6 authorized batch landing (2026-08-25)"), 2026-08-30
archived: 2026-09-18

### DW-444: The `raw OCI index shape is invalid` branch is unreachable through packet mutation while the index digest is pinned, and is retained as a structural precondition rather than removed.

origin: migrated from legacy ledger ("Deferred from: Story 3.15 loop-6 authorized batch landing (2026-08-25)"), 2026-08-30
location: oci/index.raw
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: low summary: The `raw OCI index shape is invalid` branch is unreachable through packet mutation while the index digest is pinned, and is retained as a structural precondition rather than removed. evidence: `_binding(oci["index"], media_type=INDEX_MEDIA_TYPE)` forces `digest == "sha256:" + sha256`, `index_binding["digest"]` must equal the module constant `INDEX_DIGEST`, and `_verify_file` requires the retained bytes to hash to it, so `oci/index.raw` has exactly one admissible content. The shape check still guards the strict three-way `zip(..., strict=True)` that follows it. `RawOciIndexBytesArePinnedByTheSelectedIndexDigest` pins that reasoning instead of faking reachability. status: open — accepted as documented dead-but-defensive; revisit only if the index stops being digest-pinned.
status: open

### DW-445: The retained roster comment names the ratified artifact `reviewer-roster.json` while the packet retains `registry/owner-role-registry.json`.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: Story 3.15 loop-6 authorized batch landing (2026-08-25)"), 2026-08-30
archived: 2026-09-18

### DW-446: The `linux/arm64` Production smoke depends on a QEMU emulation registration that the packet cannot hash.

origin: migrated from legacy ledger ("Deferred from: Story 3.15 loop-6 authorized batch landing (2026-08-25)"), 2026-08-30
location: linux/arm64
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: low summary: The `linux/arm64` Production smoke depends on a QEMU emulation registration that the packet cannot hash. evidence: The retained arm64 smoke is only valid given `tonistiigi/binfmt@sha256:400a4873b838d1b89194d982c45e5fb3cda4593fbfd7e08a02e76b03b21166f0` having been registered on the host. That is host state, not an input byte, so it is documented as an environmental prerequisite in the capture script docstring and in `docs/ci.md`, and `CiDocDescribesTheCurrentSubjectAndSelectedIdentityDigests` keeps the two copies from drifting. Binding the digest into the subject would record intent rather than proof. status: open — recorded as a documented prerequisite by owner decision (loop 6).
status: open

### DW-447: The retained Production smoke bytes were produced by the pre-loop-6 capture tool, so the bound tool of record can no longer reproduce the bytes it certifies.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: Story 3.15 loop-6 authorized batch landing (2026-08-25)"), 2026-08-30
archived: 2026-09-18

### DW-448: No drift guard fails loudly when a bUnit upgrade adds or re-signs a render entry point that `AdminUITestContext` no longer intercepts.

origin: migrated from legacy ledger ("Deferred from: Story 3.15 loop-6 authorized batch landing (2026-08-25)"), 2026-08-30
location: AdminUITestContext
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-gh-32876914109-fix-ci-cd.md` severity: low summary: No drift guard fails loudly when a bUnit upgrade adds or re-signs a render entry point that `AdminUITestContext` no longer intercepts. evidence: The renderer-info contract holds only while every public render entry point declared on `Bunit.BunitContext` has a matching override on `AdminUITestContext`. bUnit 2.9.0 declares three virtual `Render` overloads (all now overridden) and two `[Obsolete]` `RenderComponent` overloads that unconditionally `throw new NotSupportedException`, so they are harmless today. A future bUnit release that adds a fourth entry point would silently stop being covered and resurface `MissingRendererInfoException` in unrelated tests, exactly as the FluentUI `5.0.0-rc.5` bump did. A reflection test comparing declared render members on both types would catch it — and per this repo's history must itself fail when the reflected set comes back empty. status: open — the immediate CI break is fixed; the upgrade-time guard is a separate hardening pass.
status: done 2026-11-24
resolution: Reflect over supported public bUnit render methods and require a matching Admin UI context override for each. All six renderer-context tests passed.

### DW-449: No Admin.UI test can exercise the static prerender pass, because every render declares an interactive renderer.

origin: migrated from legacy ledger ("Deferred from: Story 3.15 loop-6 authorized batch landing (2026-08-25)"), 2026-08-30
location: src/Hexalith.EventStore.Admin.UI/Components/Routes.razor
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-gh-32876914109-fix-ci-cd.md` severity: low summary: No Admin.UI test can exercise the static prerender pass, because every render declares an interactive renderer. evidence: Production Admin.UI renders `InteractiveServer` (`src/Hexalith.EventStore.Admin.UI/Components/Routes.razor`, `Components/App.razor`), which prerenders with `IsInteractive == false` before the interactive pass. `AdminUITestContext.TestRendererInfo` is `protected virtual` so a derived context can opt into `("Static", false)`, and `SetRendererInfo` now latches so a test can choose per-test — but no test does, and no shared helper exists, so the prerender branch of every component is untested. status: open — the seam exists; adding prerender coverage is a separate test-design pass.
status: done 2026-11-24
resolution: Use ASP.NET HtmlRenderer to exercise actual static prerendering of the Admin navigation and verify the Commands link. All six NavMenuTests passed.

### DW-450: SUPERSEDES the loop-6 landing note in the sense that two loop-6 fixes were themselves regressions, both reproduced with live controls and closed in loop 7.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: Story 3.15 loop-7 landing (2026-08-25)"), 2026-08-30
archived: 2026-09-18

### DW-451: The per-platform Production-smoke cleanup allowance is a verifier-side constant rather than a field in `smoke-results.json`, kept in step only by a focused test.

origin: migrated from legacy ledger ("Deferred from: Story 3.15 loop-7 landing (2026-08-25)"), 2026-08-30
location: smoke-results.json
severity: medium
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: medium summary: The per-platform Production-smoke cleanup allowance is a verifier-side constant rather than a field in `smoke-results.json`, kept in step only by a focused test. evidence: The capture stamps `started_at` before the platform deadline and `ended_at` after an independent 30s cleanup budget, so a legitimate window is the platform budget plus that budget. Recording `cleanup_timeout_seconds` in the smoke summary would be the self-describing fix, but the retained smoke bytes are frozen evidence from 2026-08-21 and must not be rewritten to satisfy a later schema. `CLEANUP_ALLOWANCE_SECONDS` in `v1.py` therefore duplicates `CLEANUP_TIMEOUT_SECONDS` in the capture tool; `CleanupAllowanceAgreesBetweenVerifierAndCaptureTool` pins them equal. Fold the field into the schema at the next legitimate re-capture. status: open — accepted for this packet.
status: open

### DW-452: The assembler still imports the trusted handler through ordinary importlib rather than the source-only loader the dispatchers use.

origin: migrated from legacy ledger ("Deferred from: Story 3.15 loop-7 landing (2026-08-25)"), 2026-08-30
location: n/a
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: low summary: The assembler still imports the trusted handler through ordinary importlib rather than the source-only loader the dispatchers use. evidence: Loop 7 set `sys.dont_write_bytecode` before the import, made the assembler verify that the imported `v1` and `v3` modules resolve to their repository paths, bound `Path(__file__).resolve()` instead of the pristine repository file, and removed the stale `__pycache__` trees. A stale `.pyc` can still be *read* by that import. The end-to-end trust property holds regardless, because the assembler runs the pinned verifier -- which loads the whole trust path from verified source bytes -- over its own output and propagates its exit code. Duplicating the ~90-line source-only loader into a third file is the remaining option and is deliberately not taken; it is the same twin-maintenance hazard already filed for the two dispatchers. status: open — accepted; revisit together with the dispatcher-loader deduplication entry.
status: open
decision: 2026-09-06 Build loader migration — Version the assembler, use the source-only loader, and remint/re-sign the resulting subject.
decision: 2026-09-06 Build loader migration — Version the assembler, use the source-only loader, and remint/re-sign the resulting subject.

### DW-453: The closed GitHub envelope schema has no recorded capture provenance and no tolerance path, so a future GitHub API field addition would block owner receipt re-collection with no documented remedy.

origin: migrated from legacy ledger ("Deferred from: Story 3.15 loop-7 landing (2026-08-25)"), 2026-08-30
location: tools/deployed_runtime_parity_handlers/v1.py:143
severity: medium
reason: source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` severity: medium summary: The closed GitHub envelope schema has no recorded capture provenance and no tolerance path, so a future GitHub API field addition would block owner receipt re-collection with no documented remedy. evidence: `GITHUB_COMMENT_FIELDS`, `GITHUB_USER_FIELDS` and `GITHUB_REACTION_FIELDS` (`tools/deployed_runtime_parity_handlers/v1.py:143`) are exact key sets transcribed from the retained 2026-08 captures; `_exact_object` rejects any envelope carrying an unlisted key. The tuples already include fields GitHub added relatively recently (`user_view_type`, `minimized`, `pin`), which shows the payload shape does drift. Nothing records the capture command, the capture date, or the `X-GitHub-Api-Version` the tuples correspond to, and there is no remedy documented anywhere. Consequence for the one action gating this story: if GitHub adds a field before the three `#352` receipts are collected, every freshly captured source fails with `GitHub acceptance source schema is invalid`, and the operator's only path is to edit a subject-bound handler -- which re-mints and burns any receipt already collected in the same pass. Record the capture command and pin `X-GitHub-Api-Version` in the capture procedure, or split the tuples into required-plus-ignored sets. status: open — accepted for this packet; close before or during the next receipt collection.
status: open

### DW-454: TOCTOU gap between `require_no_symlink_components` and the later `stat()`/`open()` in `read_bounded_regular_snapshot`.

origin: migrated from legacy ledger ("Deferred from: code review of story-4-15-oq8-platform-closure-and-handoff (2026-08-30)"), 2026-08-30
location: tools/validate-oq8-platform-evidence.py:876-905
severity: low
reason: source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md` severity: low summary: TOCTOU gap between `require_no_symlink_components` and the later `stat()`/`open()` in `read_bounded_regular_snapshot`. evidence: `require_no_symlink_components` checks each path component for `is_symlink()`, then `read_bounded_regular_snapshot` independently calls `path.stat()`/`path.open()` afterward — a component could be swapped to a symlink in between. `tools/validate-oq8-platform-evidence.py:876-905`. status: open — deferred, low exploitability given this tool's single-writer CI trust boundary (it validates the project's own checked-out repo content, not attacker-controlled concurrent writers). Revisit by opening with `O_NOFOLLOW` or re-checking `st_mode` via `os.fstat` after opening.
status: open
decision: 2026-09-06 Remint hardened validator — Use descriptor-relative/no-follow reads, add race tests, and recollect Story 4.15 approvals.
decision: 2026-09-06 Remint hardened validator — Use descriptor-relative/no-follow reads, add race tests, and recollect Story 4.15 approvals.

### DW-455: `REVIEW_ROSTER` names two reviewers as specific accountable personas but the security role is only a generic role label.

status: done 2026-08-31
origin: migrated from legacy ledger ("Deferred from: code review of story-4-15-oq8-platform-closure-and-handoff (2026-08-30)"), 2026-08-30
archived: 2026-09-18

### DW-456: Repair the concurrent deferred-work ledger migration and its governance parser as one separately owned ledger-governance change.
origin: spec-deferred 5777fb182a87
location: _bmad-output/implementation-artifacts/deferred-work.md
source_spec: `spec-4-6-global-position-sharding-spec-renegotiation.md`
severity: high
reason: Review pass 5 reproduced 455 structured records that the bullet-only checker reports as an all-zero success, conflicting ledger and decision-journal identifiers, reopened accepted/resolved/closed work, lost structured provenance and severity, missing owner/review/grouping fields, malformed locations, and machine-local paths. These defects belong to the concurrent deferred-work migration and must not be edited or hidden by Story 4.6.
status: open

### DW-457: Story 4.15 v2 evidence packet's `docs/ci.md` gate-input pin drifted from an unrelated Story 3.15 doc update, blocking the closure validator.

origin: implement-step verification of story-4-15-oq8-platform-closure-and-handoff (2026-08-31)
location: tools/validate-oq8-platform-evidence.py (v2 gate-input check); docs/ci.md
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: high
reason: `python3 tools/validate-oq8-platform-evidence.py` fails with `Story 4.15 v2 gate-input identity drift: docs/ci.md`. The v2 successor packet sealed a byte-hash pin on `docs/ci.md` at commit `83b32fcf` (2026-08-30 09:47+02:00), content-bound to the three recorded `reviews/{architecture,security,test}.json` receipts. Commit `75dc59aa` ("fix: update BMAD 6.11.1-next.33", 2026-08-30 12:36+02:00) then legitimately updated `docs/ci.md` — it is Story 3.15's own narration of its deployed-runtime-parity re-mint state (subject hash, receipt counts), unrelated to OQ8/Story 4.15. This is the same "sealed gate-input drift" class already tracked for `tools/validate-oq8-platform-evidence.py` itself (see the story's Review Findings blocker note, 2026-08-30), now hitting a second pinned path that another story continuously re-narrates. Fixing it means recomputing `docs/ci.md`'s hash and repropagating it through `source-artifact-identity.json` → `review-subject.json`, which invalidates the three existing reviewer receipts and needs fresh architecture/security/test sign-off — not a mechanical patch, and out of scope for an implementation pass per the frozen spec's "never fabricate reviewer approval." No code or evidence file was changed while investigating this.
status: open
decision: 2026-09-06 Remint and re-sign — Recompute the packet for the intended subject and collect all required non-fabricated reviewer approvals.
decision: 2026-09-06 Remint and re-sign — Recompute the packet for the intended subject and collect all required non-fabricated reviewer approvals.
decision: 2026-09-01 Re-mint and re-sign — Recompute the docs/ci.md identity, propagate the new subject, and collect fresh architecture, security, and test reviewer sign-off.

### DW-458: Prove Windows POSIX governance cases report real xUnit skips.

origin: migrated from legacy ledger ("unsectioned flat appends from spec-3-14-corrective-oci-provenance-release-2.md and spec-5-1-infrastructure-failure-cache-clear.md"), 2026-09-06
location: tests/Hexalith.EventStore.Contracts.Tests/Packaging/ContainerPublishingGovernanceTests.cs
reason: Contracts CI is Linux-only and all automatic lanes run on Ubuntu; `PosixGovernanceCasesSkipOnWindowsInsteadOfVacuousEarlyReturn` is only a tightened source-text binder that scans 280 characters after each Windows condition. A Windows host or OS-detection seam must run all seven cases and observe xUnit skip rather than a vacuous pass to settle runtime AC1.
status: open

### DW-459: Run heavyweight container-publishing provenance tests automatically.

origin: migrated from legacy ledger ("unsectioned flat append from spec-5-1-infrastructure-failure-cache-clear.md"), 2026-09-06
location: .github/workflows/ci.yml; tests/Hexalith.EventStore.Contracts.Tests/Packaging/CorrectiveOciProvenanceReleaseTests.cs
reason: Concurrent Story 3.14 work excludes `HeavyweightContainerPublish` from the default Contracts gate, and no automatic workflow selects it, so multi-RID label and real-publish fail-closed regressions can merge unobserved.
status: open

### DW-460: Correct DW-372's overstated completion resolution.

origin: migrated from legacy ledger ("unsectioned flat append from spec-5-1-infrastructure-failure-cache-clear.md"), 2026-09-06
location: _bmad-output/implementation-artifacts/deferred-work.md (DW-372)
reason: DW-372 says `ContainerPublicationRejectsMalformedProvenanceInputs` is heavyweight and excluded, while its code, CI documentation, and manifest binder intentionally keep that direct-MSBuild theory unmarked and in the default gate.
status: open

### DW-461: Restore Story 4.7's historical creation date.

origin: migrated from legacy ledger ("unsectioned flat append from spec-5-1-infrastructure-failure-cache-clear.md"), 2026-09-06
location: _bmad-output/implementation-artifacts/spec-4-7-tenants-query-provenance-follow-up.md
reason: The replanned specification says `created: 2026-09-05`, while its retained change log records the specification and inventory on 2026-08-27; replanning needs a separate timestamp rather than replacing the historical creation date.
status: open
decision: 2026-09-06 Restore and annotate — Set created to 2026-08-27 and record 2026-09-05 separately as the replanning date.
decision: 2026-09-06 Restore and annotate — Set created to 2026-08-27 and record 2026-09-05 separately as the replanning date.

### DW-462: Pin the first invalid retained-authority validity-window boundary.

origin: migrated from legacy ledger ("unsectioned flat appends from spec-5-1-infrastructure-failure-cache-clear.md and spec-4-7-tenants-query-provenance-follow-up.md"), 2026-09-06
location: tests/Hexalith.EventStore.Contracts.Tests/Packaging/CorrectiveOciProvenanceReleaseTests.cs
reason: The retained-authority release-evidence theory uses 90,001 seconds rather than the exact one-second-over-24-hours boundary of 86,401 seconds, so a validator regression that widens the approved 24-hour maximum can pass until the later threshold.
status: open

### DW-463: Reconcile Story 3.15 subject-history arithmetic.

origin: migrated from legacy ledger ("unsectioned flat append from spec-3-15-corrected-deployed-runtime-parity-closure.md, blind-hunter review 2026-09-05"), 2026-09-06
location: _bmad-output/implementation-artifacts/evidence/story-3-15 README; docs/ci.md; Story 3.15 operator records
reason: The superseded README, `docs/ci.md`, and Story 3.15 operator records disagree on whether subject history contains seven or eight subjects or re-mints. This is a narrative inconsistency found by the 2026-09-05 blind-hunter review and was not caused by the 3/3 receipt-collection landing.
status: open

### DW-464: Inspect NuGet signature entries before assembler attestation.

origin: migrated from legacy ledger ("unsectioned flat append from spec-3-15-corrected-deployed-runtime-parity-closure.md, edge/blind review 2026-09-05"), 2026-09-06
location: tools/assemble-corrected-deployed-runtime-parity.py
reason: The assembler always emits `repository_signature_entry_present: true` without inspecting each `.nupkg` for a `.signature.p7s` entry. The verifier still enforces the zip entry, but the producer's pre-existing representation is inaccurate.
status: open
decision: 2026-09-06 Build derived successor — Derive the field from validated entries in a versioned assembler and remint evidence.
decision: 2026-09-06 Build derived successor — Derive the field from validated entries in a versioned assembler and remint evidence.

### DW-465: Reject moderated or pinned retained GitHub comments.

origin: migrated from legacy ledger ("unsectioned flat append from spec-3-15-corrected-deployed-runtime-parity-closure.md, edge-case review 2026-09-05"), 2026-09-06
location: tools/deployed_runtime_parity_handlers/v1.py
reason: The retained GitHub comment closed schema requires `minimized` and `pin` fields but does not forbid non-null moderated or pinned states, so moderated or pinned comments can be accepted.
status: open
decision: 2026-09-06 Build stricter schema — Version the GitHub envelope schema, validate nullability/semantics, and recollect receipts.
decision: 2026-09-06 Build stricter schema — Version the GitHub envelope schema, validate nullability/semantics, and recollect receipts.

### DW-466: Harden assembler smoke refusal guards.

origin: migrated from legacy ledger ("unsectioned flat append from spec-3-15-corrected-deployed-runtime-parity-closure.md, edge-case review 2026-09-05"), 2026-09-06
location: tools/assemble-corrected-deployed-runtime-parity.py
reason: The pre-existing assembler preflight may accept JSON `false` for `exit_code` or set-equal swapped platform and child digests, weakening its smoke refusal checks; this was not introduced by receipt collection.
status: open
decision: 2026-09-06 Build strict successor — Require integer zero, preserve child roles/order, add adversarial tests, and remint the packet.
decision: 2026-09-06 Build strict successor — Require integer zero, preserve child roles/order, add adversarial tests, and remint the packet.

### DW-467: Align automatic container-publish coverage and DW-372's record.

origin: migrated from legacy ledger ("unsectioned flat append from spec-4-7-tenants-query-provenance-follow-up.md"), 2026-09-06
location: .github/workflows/ci.yml; _bmad-output/implementation-artifacts/deferred-work.md (DW-372)
reason: The default Contracts workflow filters out both `HeavyweightContainerPublish` real-publish theories, no automatic workflow selects the trait, and DW-372 incorrectly says the unmarked malformed-input direct-MSBuild theory is also excluded; actual OCI publication can regress behind synthetic coverage.
status: open

### DW-468: Enforce separator-free loop hook identifiers.

origin: migrated from legacy ledger ("unsectioned flat append from spec-4-7-tenants-query-provenance-follow-up.md"), 2026-09-06
location: .bmad-loop/bmad_loop_hook.py
reason: `bmad_loop_hook.py` interpolates `BMAD_LOOP_TASK_ID` and the event name directly into a filename and swallows the resulting `OSError`; because the external orchestrator producer is absent from the reviewed repository, its valid-character contract is needed to refute the risk or separators can silently drop completion events.
status: open

### DW-469: Review concurrent AggregateActor recovery and capacity behavior.

origin: migrated from legacy ledger ("unsectioned flat append from spec-4-7-tenants-query-provenance-follow-up.md, review pass 3"), 2026-09-06
location: src/Hexalith.EventStore.Server/Actors/AggregateActor.cs; tests/Hexalith.EventStore.Server.Tests
reason: Review pass 3 identified missing nonempty-index activation coverage, missing direct non-command cache-barrier coverage, and possible recovery or publication-index accounting defects in concurrently modified EventStore actor files. These concerns are outside Story 4.7's Tenants producer scope and need dedicated implementation and tests.
status: open

### DW-470: Review concurrent CI, release, documentation, and tooling findings.

origin: migrated from legacy ledger ("unsectioned flat append from spec-4-7-tenants-query-provenance-follow-up.md, review pass 3"), 2026-09-06
location: CI, release-boundary, documentation, and agent tooling components
reason: Review pass 3 identified unrelated gaps in container-test lane selection, release validity-boundary coverage, CI documentation, Windows structural tests, and agent or tooling behavior in the dirty tree. None is caused by the approved Tenants query-provenance change.
status: open

### DW-471: Make drain-exhaustion dead-letter publication idempotent.

origin: migrated from legacy ledger ("unsectioned flat append from spec-4-7-tenants-query-provenance-follow-up.md and code reviews of spec-5-1-infrastructure-failure-cache-clear on 2026-09-05 and 2026-09-06"), 2026-09-06
location: src/Hexalith.EventStore.Server/Actors/AggregateActor.cs (`CompleteDrainExhaustionAsync`; legacy locations 2152 and 2233)
reason: `CompleteDrainExhaustionAsync` publishes externally before saving the `DeadLettered` marker, so successful broker publication followed by a pre-commit marker-save failure is retried by the next reminder and republishes the exhausted range. No repository-owned consumer or sink contract proves that the stable CloudEvent id suppresses the duplicate; this is the pre-existing Story 4.4 non-transactional boundary preserved outside Story 5.1's frozen scope.
status: open
decision: 2026-09-06 Durable outbox — Persist an outbox/dead-letter intent transactionally, publish by stable identity, and mark completion after acknowledged delivery.
decision: 2026-09-06 Durable outbox — Persist an outbox/dead-letter intent transactionally, publish by stable identity, and mark completion after acknowledged delivery.

### DW-472: Restrict manual-snapshot success inference.

status: done 2026-09-06
origin: migrated from legacy ledger ("unsectioned flat append from spec-4-7-tenants-query-provenance-follow-up.md"), 2026-09-06
archived: 2026-09-18

### DW-473: Add stale-checkpoint handoff save-fault tests.

origin: migrated from legacy ledger ("unsectioned flat append from spec-4-7-tenants-query-provenance-follow-up.md"), 2026-09-06
location: tests/Hexalith.EventStore.Server.Tests (`InspectStaleHandoffSaveFailureAsync` coverage)
reason: Successful stale-handoff tests do not exercise `InspectStaleHandoffSaveFailureAsync`; add before-commit and commit-then-throw faults so a regression cannot surface an already committed handoff as a failed command or accept an incomplete durable handoff.
status: open

### DW-474: Add a pre-commit drain-retry persistence repair test.

status: done 2026-09-06
origin: migrated from legacy ledger ("unsectioned flat append from spec-4-7-tenants-query-provenance-follow-up.md"), 2026-09-06
archived: 2026-09-18

### DW-475: Establish actor-state batch safety after admission staging failures.

status: done 2026-09-06
origin: migrated from legacy ledger ("unsectioned flat append from spec-4-7-tenants-query-provenance-follow-up.md"), 2026-09-06
archived: 2026-09-18

### DW-476: Apply actor discard-or-poison handling to legacy idempotency paths.

status: done 2026-09-06
origin: migrated from legacy ledger ("unsectioned flat append from spec-4-7-tenants-query-provenance-follow-up.md"), 2026-09-06
archived: 2026-09-18

### DW-477: Preserve cancellation for aggregate event metadata reads.

status: done 2026-09-06
origin: migrated from legacy ledger ("unsectioned flat append from spec-4-7-tenants-query-provenance-follow-up.md"), 2026-09-06
archived: 2026-09-18

### DW-478: Fail closed on malformed publication-index activation.

origin: migrated from legacy ledger ("unsectioned flat append from spec-4-7-tenants-query-provenance-follow-up.md"), 2026-09-06
location: src/Hexalith.EventStore.Server/Actors/AggregateActor.cs (publication-index activation)
reason: A malformed entry before a valid duplicate is terminalized and adds the shared message id to the final prune set, removing the valid owner too. Malformed nonblank entries can also perform idempotency reads and saves without consuming either activation budget, so recovery must preserve valid duplicate owners and enforce work bounds.
status: open

### DW-479: Support handler-specific codec digests in corrective-release v4.

origin: migrated from legacy ledger ("unsectioned flat append from spec-4-7-tenants-query-provenance-follow-up.md"), 2026-09-06
location: docs/ci.md; tools/validate-corrective-release-evidence.py (`_load_handler`)
reason: `docs/ci.md` requires a v4 handler to define its own `EXPECTED_PACKET_CODEC_SHA256`, but `_load_handler` rejects any value different from `V3_PACKET_CODEC_SHA256`, so a correctly authored successor cannot load.
status: open
decision: 2026-09-06 Keep v4 deferred
decision: 2026-09-06 Keep v4 deferred

### DW-480: Finalize a reused stale-Processing slot after failed replacement admission.

status: done 2026-09-06
origin: migrated from legacy ledger ("unsectioned flat append from spec-4-7-tenants-query-provenance-follow-up.md"), 2026-09-06
archived: 2026-09-18

### DW-481: Refresh Story 4.7's deferred actor-review evidence.

origin: migrated from legacy ledger ("unsectioned flat append from spec-4-7-tenants-query-provenance-follow-up.md"), 2026-09-06
location: _bmad-output/implementation-artifacts/deferred-work.md (Story 4.7 pass-3 actor-review entry)
reason: The pass-3 ledger entry still cites missing nonempty-index activation and direct state-cache-barrier coverage, but `OnActivate_NonemptyIndex_ReconcilesPendingCountToDistinctOwners` and `PoisonedActor_StateBearingTurnsStopAtTheCacheBarrier` now exist. The remaining actor concerns need refreshed, accurate evidence.
status: open

### DW-482: Bound total activation-recovery scanning and continuation.

origin: migrated from legacy ledger ("Deferred from: code review of spec-5-1-infrastructure-failure-cache-clear (2026-09-05 and 2026-09-06)"), 2026-09-06
location: src/Hexalith.EventStore.Server/Actors/AggregateActor.cs (`RearmOutstandingPublicationsAsync`; legacy locations 2908 and 2984)
reason: Activation recovery has no total scan, read, or continuation bound: it reads drain records before charging the probe budget, skips armed entries without a total budget, and scans blank-message malformed entries without charging either budget. Large armed or blank-malformed indexes can monopolize activation and starve later entries on a continuously active actor; Story 5.1 bounds only malformed state-backed cleanup, so a cursor or total-scan budget needs separate design.
status: open

### DW-483: Treat touched `CurrentSequence == 0` streams as empty in `GetEventsAsync`.

status: done 2026-11-14
origin: migrated from legacy ledger ("unsectioned flat append and 2026-09-06 code review of spec-5-1-infrastructure-failure-cache-clear"), 2026-09-06
archived: 2026-11-23

### DW-484: Bound Client domain-event marker transition persistence.

origin: migrated from legacy ledger ("unsectioned flat append from spec-5-1-infrastructure-failure-cache-clear.md"), 2026-09-06
location: src/Hexalith.EventStore.Client/Subscriptions/DaprEventStoreDomainEventMarkerStore.cs
reason: Concurrent Client marker work can throw during `TrySaveStateAsync` without a bounded retry, and the in-memory transition loop has no `MaxTransitionAttempts` cap; `TryAcquireAsync` remains a documented read-only acquire. Bound transition retries and save failures independently of Story 5.1.
status: open

### DW-485: Preserve rejection-event type fidelity during recovery.

origin: migrated from legacy ledger ("Deferred from: code review of spec-5-1-infrastructure-failure-cache-clear (2026-09-06)"), 2026-09-06
location: src/Hexalith.EventStore.Server/Actors/AggregateActor.cs (legacy location 2097)
reason: Successful recovery of rejection events writes advisory status with `RejectionEventType: null`, losing rejection-type fidelity. `UnpublishedEventsRecord` does not retain that value and this behavior predates Story 5.1, so correcting all recovery paths requires separate status-contract work.
status: done 2026-12-12
resolution: Added nullable `init` property `RejectionEventType` (with `[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]`) to `UnpublishedEventsRecord` without breaking existing positional constructor or `Deconstruct` signatures, populated it at all drain creation sites in `AggregateActor` (initial publish failure, stale-checkpoint handoff, and resume publish failure), forwarded it across drain success (`TerminalAdvisoryIntent`), drain retry failure, and drain exhaustion (`WriteDrainAdvisoryStatusAsync`) with a safe persisted-event `EventTypeName` fallback for legacy rejection drain records, and added compatibility and recovery regression tests in `UnpublishedEventsRecordCompatibilityTests` and `EventDrainRecoveryTests`.

### DW-486: Make ownerless persisted drains rediscoverable after reminder failure.

origin: migrated from legacy ledger ("Deferred from: code review of spec-5-1-infrastructure-failure-cache-clear (2026-09-06)"), 2026-09-06
location: src/Hexalith.EventStore.Server/Actors/AggregateActor.cs (legacy location 2748)
reason: At-capacity resume or stale-checkpoint handoff can persist a drain without a publication-index owner; if reminder registration then fails, activation cannot rediscover the unpublished range. This known Story 4.4 crash window predates Story 5.1 and requires separate publication-recovery policy design.
status: open
decision: 2026-09-06 Durable overflow cursor — Persist overflow ownership and process it through a bounded resumable cursor.
decision: 2026-09-06 Durable overflow cursor — Persist overflow ownership and process it through a bounded resumable cursor.

### DW-487: Make the Tenants handler-computed wire contract fail the owning repository's build.

origin: code review of spec-4-7-tenants-query-provenance-follow-up (2026-09-06)
location: references/Hexalith.Tenants/tests/Hexalith.Tenants.IntegrationTests/
reason: Story 4.7's flagship route and persisted-state proofs (`Generated_query_route_suppresses_projection_headers_for_handler_computed_result`, `Generated_tenants_api_get_tenant_reads_verified_redis_state_without_projection_authority`) live in `Hexalith.Tenants.IntegrationTests`, which Tenants CI runs only as `aspire-test-project` (`ci.yml:34`). That job inherits `continue-on-error: ${{ inputs.aspire-continue-on-error }}`, which defaults to `true` in `references/Hexalith.Builds/.github/workflows/domain-ci.yml:109-113` and is never overridden by Tenants. The Tier-3 test additionally carries `[DaprFact]` and calls `_fixture.SkipIfUnavailable()`, so it self-skips wherever local Dapr/Aspire is absent. A regression in the handler-computed header contract can therefore ship from Tenants with a green CI. Closing it means splitting the non-Dapr generated-controller class into a blocking project or setting `aspire-continue-on-error: false` for the non-performance tier — both CI-policy changes beyond Story 4.7's approved scope. Exposure is limited to cross-repository package drift because the emitter behavior itself has blocking coverage in `tests/Hexalith.EventStore.RestApi.Generators.Tests/RestApiGeneratedControllerErrorSemanticsTests.cs:227-269`.
status: open

### DW-488: Provenance-gate X-Hexalith-Served-At and X-Hexalith-Is-Degraded in the generated controller.

origin: code review of spec-4-7-tenants-query-provenance-follow-up (2026-09-06)
location: src/Hexalith.EventStore.RestApi.Generators/RestApiControllerEmitter.cs (472-485)
reason: The emitter gates `X-Hexalith-Projection-Version` and `X-Hexalith-Is-Stale` on `provenance == QueryResponseProvenance.ProjectionBacked`, but emits `X-Hexalith-Served-At` on `metadata.ServedAt is not null` and `X-Hexalith-Is-Degraded` on `isDegraded is not null` with no provenance check. `ProjectionLifecyclePolicy.ProjectIsDegraded(Unknown, producerValue)` returns the producer's value verbatim, so a HandlerComputed producer that authors `IsDegraded` or `ServedAt` leaks freshness-adjacent headers the AD-15 contract says it may not claim. Story 4.7 closes this at the Tenants producer only; the platform guard remains fail-open for every other domain. Story 4.7's frozen boundary forbids editing the emitter. The new generated-controller test also leaves both fields unset, so the leak path is uncovered — a fix should set `ServedAt` and `IsDegraded` on the hostile fixture metadata and assert both headers are absent.
status: done 2026-12-12
resolution: Provenance-gated both `X-Hexalith-Served-At` and `X-Hexalith-Is-Degraded` on `provenance == QueryResponseProvenance.ProjectionBacked` in `RestApiControllerEmitter.AppendQueryMetadataHeaders`, updated `QueryAction_NonProjectionProvenance_OmitsProjectionEvidenceAndPreservesSafeMetadata`, added generated-source assertions in `RestApiControllerGenerationTests`, and added positive (`ProjectionBacked`) and hostile (`HandlerComputed`/`Unknown` with `ServedAt` and `IsDegraded` `true`/`false`) regression tests in `RestApiGeneratedControllerErrorSemanticsTests`.

### DW-489: Correct the release-history record for the Story 4.7 producer change.

origin: code review of spec-4-7-tenants-query-provenance-follow-up (2026-09-06)
location: references/Hexalith.Tenants commit 2a204a03
reason: Commit `2a204a03` is typed `refactor(tests): streamline TenantQueryResult and enhance query handler tests`, but it edits production source `src/Hexalith.Tenants/Queries/TenantQueryResult.cs` and removes `ProjectionVersion`, `IsStale`, `IsDegraded`, and `ServedAt` from produced query metadata for all six Tenants query routes. Under the pinned `conventional-changelog-angular` parser `refactor` produces no release and no changelog entry, so a behavioral change to shipped query responses is invisible in Tenants release notes. History is already published, so correction means a follow-up note rather than a rewrite.
status: open

### DW-490: Restore a reachable projection-confirmation path for Tenants command flows.

origin: code review of spec-4-7-tenants-query-provenance-follow-up (2026-09-06)
location: src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs (2517)
reason: `HasSupportedProjectionVersion` requires a non-blank `QueryResponseMetadata.ProjectionVersion`, and `TenantSetConfigurationPreview`/`TenantRemoveConfigurationPreview` return `Unavailable` when it is false (lines 345, 412); the 304 paths degrade to `GatewayFailure` (lines 701, 864). No Tenants route can ever supply that value: `QueriesController.NormalizeProducerMetadata` nulls `ProjectionVersion` for every non-`ProjectionBacked` provenance, and the generated controller emits the header only for `ProjectionBacked`. All six Tenants handlers are `HandlerComputed`, so the gate is unsatisfiable on the wire. This predates Story 4.7 — the change only makes it unambiguous by removing the producer-side alias as well. `TenantQueryGatewayTests` masks it by feeding metadata with `ProjectionVersion = "tenant-sequence:41"`, a value the real wire cannot deliver, so those gate paths are green only in an unreachable state. Story 4.7's frozen boundary forbids touching UI behavior.
status: open

### DW-491: Retire or re-scope ReadModelFreshnessExtensions.ToQueryResponseMetadata.

origin: code review of spec-4-7-tenants-query-provenance-follow-up (2026-09-06)
location: src/Hexalith.EventStore.Client/Projections/ReadModelFreshnessExtensions.cs (62-84)
reason: After Story 4.7 removed the last Tenants caller, the helper has no production caller anywhere in the workspace — only `tests/Hexalith.EventStore.Client.Tests/Projections/ReadModelFreshnessTests.cs` and `tests/Hexalith.EventStore.Server.Tests/Integration/QueryResponseProvenancePersistenceTests.cs:79` invoke it. Its XML documentation still presents it as the supported way for a domain handler to author `ProjectionVersion`/`IsStale`/`ServedAt`, i.e. it advertises exactly the producer-authored authority AD-15 forbids for non-projection-backed routes. Only EventStore's normalization stands between a future domain author following that doc and reintroducing the Story 4.7 defect.
status: open

### DW-492: Align the Tenants UI truth-state spec with the unreachable 304 freshness primitive.

origin: code review of spec-4-7-tenants-query-provenance-follow-up (2026-09-06)
location: references/Hexalith.Tenants/docs/tenants-ui-truth-state-and-action-availability-spec.md (102)
reason: The document still states that "the freshness primitive is `If-None-Match` -> `304 Not Modified`, served by the REST-backed Tenants read endpoints". After Story 4.7 the Tenants routes never emit an ETag and EventStore suppresses `IsNotModified` for non-projection-backed provenance, so 304 is unreachable on those endpoints. Neither the spec, the CHANGELOG, nor a prior ledger entry records the change. The fix edits a separate specification document and so is routed out of this review.
status: open

### DW-493: Remove or re-activate the inert Tenants read-model freshness configuration.

origin: code review of spec-4-7-tenants-query-provenance-follow-up (2026-09-06)
location: references/Hexalith.Tenants/src/Hexalith.Tenants/Program.cs (71-75)
reason: After Story 4.7, `TenantQueryResult.FromPayload`'s six-argument overload discards `readModel`, `thresholds`, and `now`, so nothing downstream can observe freshness inputs. `ReadModelFreshnessOptions` is nevertheless still bound from configuration, validated by `IsValidReadModelFreshnessOptions`, and `.ValidateOnStart()`-ed, and `_freshnessThresholds`/`_timeProvider` are still constructed and threaded through all six query handlers (`Queries/Handlers/TenantQueryHandlerBase.cs:45,76,156-166`). An operator can therefore set `ReadModelFreshness:Aging` and `:Stale`, have them accepted and validated at startup, and get no observable effect anywhere. Two comments also still describe `ToQueryResponseMetadata` as the live path (`src/Hexalith.Tenants.UI/Services/Gateways/TenantsRestQueryClient.cs:391`, `tests/Hexalith.Tenants.UI.Tests/Services/Gateways/TenantQueryGatewayTests.cs:2934`). Story 4.7's frozen Design Notes deliberately preserve the overload signature for caller stability, so removing the dead surface contradicts the approved spec and needs its own story.
status: open
decision: 2026-09-06 Keep as-is — Administrator accepted the frozen signature and host binding unchanged for Story 4.7; cleanup routed here.

### DW-494: Restore a runnable full-solution dual-graph validation lane for Hexalith.Tenants.

origin: code review of spec-4-7-tenants-query-provenance-follow-up (2026-09-06)
location: references/Hexalith.Tenants/Hexalith.Tenants.slnx
reason: Story 4.7's AC4 requires fresh Debug/source and Release/package restores plus per-project tests in both graphs. Both full-solution restores are blocked because `Hexalith.Tenants.slnx` explicitly lists projects from uninitialized nested Commons, EventStore, FrontComposer, and Memories submodules, and the approved boundary forbids initializing them. The Debug/source Integration build additionally stops at `references/Hexalith.Memories/Directory.Build.props:89` (absent nested EventStore) and the Release/package build at `src/Hexalith.Tenants.AppHost/Program.cs:132` (pre-existing `CS1503` Dapr-component API skew). The dual-graph guarantee AC4 describes is therefore never demonstrated end to end; only focused per-project lanes run.
status: open
decision: 2026-09-06 Accept focused-lane evidence — Administrator accepted the recorded focused results in place of the blocked broad gate for Story 4.7 closure.

### DW-495: Persist recovered handler query-type indexes when sibling domain metadata fails.

status: done 2026-09-06
origin: administrator authorization 2026-09-06 after Story 4.7 AC3 halt (P7-BH-07)
archived: 2026-09-18

### DW-496: Claimed current-source proofs hash frozen Git, not HEAD or the worktree.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-06 Group A)
location: tools/validate-oq8-platform-evidence.py:893,1839-2006,1491-1568,2278-2364
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: high
reason: v1 JSON, SDK successor bindingRule, and v2 bindingRule/currentRule claim current HEAD/worktree/candidate bytes, but the checker hashes frozen commits. v3 reads live disk for only six gate-input paths, not the 24 capability paths. Implementing live HEAD proof against the original 24 paths would fail on current main. Remint with DW-457; keep v1/v2 historical and put live proof on a reduced v3 path set — do not freeze the original 24 capability paths.
status: open
decision: 2026-09-06 Defer to DW-457 remint — Remint with DW-457; keep v1/v2 historical and put live proof on a reduced v3 path set — do not freeze the original 24 capability paths.

### DW-497: Full validator requires Story 4.15 tracking already review/done before the packet can pass.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-06 Group A)
location: tools/validate-oq8-platform-evidence.py:3697-3700,3522-3548
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: medium
reason: Default validation calls validate_status_and_documents(final=True), requiring sprint 4-15 status review and spec frontmatter done. Frozen Always says advance tracking only when the fail-closed validator passes. Isolated --lifecycle-mode final is not the bypass. Keep spec-done / sprint-review split; do not invert the lifecycle gate or renegotiate frozen Always in this Group A pass.
status: done
decision: 2026-09-20 Resolve through Story 4.15 v4 lifecycle separation — Default validation now proves the complete active v4 packet before consulting a bounded mutable lifecycle record; ready-to-close and closed select exact review/done and done/done pairs.
resolution: Story 4.15 v4 replaced the Boolean final gate with candidate/final/closed phases, preserved v3 as immutable historical evidence, and verified the ready-to-close transition before atomically selecting closed tracking.

- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: Story 3.15's required `docs/ci.md` update leaves the Story 4.15 v3 successor packet unbound, so the complete Contracts suite fails on current-source identity drift until that separately reviewed packet is reminted.
  evidence: Focused Story 3.15/3.14 classes are green; the 12 full-suite failures are `Story 4.15 v3 current source identity drift: docs/ci.md`. Reminting v3 would invalidate its approvals and is outside this story.

- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: `.gitattributes` LF-pins `evidence/story-4-15-successors/v2/**` while `docs/ci.md` names v3 as the active hash-bound lineage.
  evidence: Story 4.15 successor ownership; not part of the Story 3.15 parity-closure intent.

- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: The withdrawn `gate-decision.json` remint chain still ends at `86c59c79` after the Group A subject `84dee6e5`.
  evidence: The artifact is already marked SUPERSEDED in every status field; regeneration belongs to the trace workflow, not the parity verifier.

- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: The canonical subject now binds the current capture-tool digest, but retained Production smokes were captured on 2026-08-21 before later capture hardening.
  evidence: Recapture is Ask First. Smoke logs remain canonical JSON restatements of `smoke-results.json` (already deferred). The bound producer cannot reproduce those retained bytes.

- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: Assembler restore runs only for incomplete verifier children (`TimeoutExpired` / spawn failure), not for a completed wait with a negative `returncode`.
  evidence: Unverified whether a signal-killed verifier is reachable for operators. If true, a success-shaped `closure.json` could remain after an incomplete run; severity would be medium. Settle by reproducing a negative `returncode` from the pinned verifier child.

- source_spec: `_bmad-output/implementation-artifacts/spec-update-all-hexalith-packages-to-latest.md`
  summary: Story 3.15 timeout cleanup treats every nonzero container-inspect result as if no container exists and lacks exception-path coverage.
  evidence: The current helper returns cleanup success for daemon, permission, spawn, and timeout failures as well as not-found; BH-04, EH-01, VG-03, and VG-O2 verified the shared cause.

- source_spec: `_bmad-output/implementation-artifacts/spec-update-all-hexalith-packages-to-latest.md`
  summary: Story 3.15 performs only one immediate inspect after timeout, so a late-created container can escape cleanup.
  evidence: BH-05 and EH-02 found no polling or cleanup-budget window between verifier timeout and the sole inspect.

- source_spec: `_bmad-output/implementation-artifacts/spec-update-all-hexalith-packages-to-latest.md`
  summary: Story 3.15 discards the force-remove return code and stderr when timed-out container cleanup fails.
  evidence: BH-06 verified that the removal result is reduced to a Boolean, leaving operators without the failing command's diagnostics.

- source_spec: `_bmad-output/implementation-artifacts/spec-update-all-hexalith-packages-to-latest.md`
  summary: Story 3.15 inspects a container by name, discards the inspected ID, and then removes by name, permitting a replacement race.
  evidence: EH-03 identified a window in which the name can be rebound and the replacement container can be force-removed.

- source_spec: `_bmad-output/implementation-artifacts/spec-update-all-hexalith-packages-to-latest.md`
  summary: Story 3.15 can leave a new success-shaped closure after rollback restoration fails, and its test does not assert the resulting file state.
  evidence: BH-07, BH-09, EH-04, VG-01, and VG-O1 verified that the restore `OSError` path returns without removing or quarantining the new closure and the test checks only exit/text.

- source_spec: `_bmad-output/implementation-artifacts/spec-update-all-hexalith-packages-to-latest.md`
  summary: Story 3.15 rollback restores only `closure.json`, not the registry, inventory, or subject artifacts rewritten before verification.
  evidence: BH-08 verified that an incomplete verifier can leave a packet whose closure and supporting provenance artifacts come from different assembly attempts.

- source_spec: `_bmad-output/implementation-artifacts/spec-update-all-hexalith-packages-to-latest.md`
  summary: Story 3.15's off-bound-path test validates the repository closure instead of the temporary packet supplied to the assembler.
  evidence: BH-10 traced the postcondition hash to the untouched repository artifact while the exercised assembler writes the fixture packet.

- source_spec: `_bmad-output/implementation-artifacts/spec-update-all-hexalith-packages-to-latest.md`
  summary: Story 3.15 lets a signal-terminated verifier bypass incomplete-child rollback.
  evidence: BH-11 and EH-05 verified that a negative child return code follows the completed-run branch and keeps the newly written unverified closure.

- source_spec: `_bmad-output/implementation-artifacts/spec-update-all-hexalith-packages-to-latest.md`
  summary: Story 3.15 does not provenance-bind the executed deployed-runtime parity handler package initializer.
  evidence: BH-13 verified that Python executes `tools/deployed_runtime_parity_handlers/__init__.py` before `v1.py`, while the closure and dispatch bind only `v1.py`.

- source_spec: `_bmad-output/implementation-artifacts/spec-update-all-hexalith-packages-to-latest.md`
  summary: Story 3.15 lifecycle records disagree: its spec says done, sprint status says review, and the packet remains 0/3.
  evidence: BH-14 verified the contradictory status sources and incomplete approval count.

- source_spec: `_bmad-output/implementation-artifacts/spec-update-all-hexalith-packages-to-latest.md`
  summary: Story 3.15 remint, subject, and receipt-less-subject counts were not advanced after subject `a5c07d17`.
  evidence: BH-15 and EH-07 verified that the records still report eight remints, nine subjects, and five receipt-less subjects.

- source_spec: `_bmad-output/implementation-artifacts/spec-update-all-hexalith-packages-to-latest.md`
  summary: Story 3.15's recorded assembler output names prior subject `84dee6e5` while the canonical validator record names `a5c07d17`.
  evidence: BH-16 and EH-08 verified the adjacent provenance records disagree on the assembled subject.

- source_spec: `_bmad-output/implementation-artifacts/spec-update-all-hexalith-packages-to-latest.md`
  summary: Story 3.15 binds the current capture producer digest to retained August smoke bytes that producer cannot reproduce.
  evidence: BH-17 verified that the canonical smokes predate later capture hardening and therefore cannot be regenerated byte-for-byte by the bound producer.

- source_spec: `_bmad-output/implementation-artifacts/spec-update-all-hexalith-packages-to-latest.md`
  summary: Story 3.15 assemblers have no packet lock, allowing overlapping rewrites and cross-invocation timeout rollback.
  evidence: EH-06 verified that concurrent invocations can mutate the same packet and one invocation can overwrite another's verified output during rollback.

- source_spec: `_bmad-output/implementation-artifacts/spec-update-all-hexalith-packages-to-latest.md`
  summary: Story 3.15 lacks timeout-removal coverage for first-time assembly when no previous closure exists.
  evidence: VG-02 verified that every timeout fixture begins with prior closure bytes, leaving the `previous_bytes is None` deletion branch untested.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-7-tenants-query-provenance-follow-up.md`
  summary: EventStore fail-opens Tenants queries to the projection-actor path when AdminOperationalIndexHostedService skips `admin:query-types:tenants` after a sample metadata failure.
  evidence: P7-BH-07 verified Event 6101 skip plus Event 6100 sample InvalidOperationException, after which `eventstore||admin:query-types:tenants` stayed missing and `DaprDomainQueryHandlerRegistry` treated the domain as having no handlers. Administrator authorized a separate EventStore repair on 2026-09-06 (DW-495): persist recovered `admin:query-types:{domain}` writes without waiting for every sibling metadata source.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-7-tenants-query-provenance-follow-up.md`
  summary: Concurrent EventStore marker, actor, Admin UI, and Story 3.15 tooling defects remain in the baseline-wide review subject.
  evidence: P7-ECH-01 through P7-ECH-10 and P7-ECH-14/P7-ECH-15 verified those outcomes in EventStore/Admin/3.15 files that Story 4.7 did not change.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-7-tenants-query-provenance-follow-up.md`
  summary: An empty recovered handler query-type list leaves any prior `admin:query-types:{domain}` catalog in place, so EventStore can keep routing dropped handler types.
  evidence: P8-BH-05, P8-ECH-10, and P8-VG-02 verified `WriteDomainQueryTypeIndexAsync` returns false with no `DeleteStateAsync` when normalized types are empty, and hosted-service tests never seed a leftover catalog before recovering `[]`.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-7-tenants-query-provenance-follow-up.md`
  summary: The in-memory domain-event marker store disagrees with the Dapr store on illegal states and transition retry bounds.
  evidence: P8-BH-07 and P8-ECH-07 verified unknown states return cast `-1` in memory while Dapr throws; P8-ECH-08 verified in-memory `Transition` retries until cancel versus Dapr's five-attempt cap.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-7-tenants-query-provenance-follow-up.md`
  summary: Binding `get-tenant-audit` cursors to requester identity can invalidate previously issued audit cursors without a purpose-version bump.
  evidence: P8-BH-10 verified `GetTenantAuditQueryHandler` now scopes cursors with `envelope.UserId` via `TenantQueryCursorScopes.GetTenantAudit`; that handler is outside the Story 4.7 Code Map.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-7-tenants-query-provenance-follow-up.md`
  summary: A single unknown or category-mismatched tenant audit event fails the entire audit page as `InvalidPayload`.
  evidence: P8-BH-11 verified `IsValidTenantAuditPayload` returns false on the first unsupported `EventType`/`Category` pair, with no mixed-page coverage.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-7-tenants-query-provenance-follow-up.md`
  summary: Tenant audit identifier safety matches unsafe fragments against an alphanumeric-only collapsed string and rejects legitimate ids that contain those fragments.
  evidence: P8-BH-12 verified `TenantAuditSupportSafety.IsSafe` inspects a letter-or-digit-only form, so values such as `token-service` or ids containing `eyj` are treated as unsafe.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-7-tenants-query-provenance-follow-up.md`
  summary: An Access audit row with a missing or unsafe narrative user id uses the tenant id as the correction target.
  evidence: P8-ECH-02 verified `TenantAuditRow.FromEntry` sets `target` to `narrative.UserId ?? narrative.ConfigurationKey ?? tenantId` with no Access-category invalidation.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-7-tenants-query-provenance-follow-up.md`
  summary: Completing a terminal aggregate-command reconciliation after the owner has left clears the retained result so a later owner cannot adopt it.
  evidence: P8-ECH-03 verified `TryCompleteReconciliationDispatch` nulls `Reconciliation` and sets `IsReleased` when the lifecycle is terminal and `CurrentOwner` is null.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-7-tenants-query-provenance-follow-up.md`
  summary: A later exception in global-administrator remove dispatch can overwrite an accepted lease with `Ambiguous`.
  evidence: P8-ECH-04 verified the `catch` still runs `ApplySubmissionFailure` / `TryCompleteReconciliationDispatch` even after an earlier accepted dispatch.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-7-tenants-query-provenance-follow-up.md`
  summary: Tenant detail audit retention can treat another caller's snapshot as in-scope because it uses the caller-free `MatchesScope` overload.
  evidence: P8-ECH-06 verified `TenantDetailPage` calls `audit.MatchesScope(request)` while `TenantQueryGateway` binds retained evidence with `MatchesScope(request, callerScope)`.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-7-tenants-query-provenance-follow-up.md`
  summary: Admin Consistency has no Operator+Running test that Cancel is hidden, even though the control is Admin-gated in markup.
  evidence: P8-VG-03 verified `Consistency_CancelButtonOnlyForRunningChecks` uses the default Admin identity and the Operator opaque-check test uses a Completed row.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-7-tenants-query-provenance-follow-up.md`
  summary: `Consistency_ShowsTriggerButton_ForOperatorUser` never configures an Operator identity.
  evidence: P8-VG-O1 verified the method uses `AdminUITestContext`'s default Admin user and never calls `ConfigureRole(AdminRole.Operator)`.

## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-07)

- `git_diff_is_clean` in `tools/validate-oq8-platform-evidence.py:893` has no callers. Group B tests that dirty a worktree therefore cannot be backed by a production current-bound-source proof. Pre-existing validator gap; already tracked as DW-496. Not caused by `Oq8PlatformClosureTests.cs`.
- Owner accepted renaming `ChangedOrDeletedLaterWorktreePathDoesNotRewriteHistoricalV1`, `CurrentIndexVisibilityFlagsDoNotAlterHistoricalV1`, and `NonDescendantCurrentHeadDoesNotReplaceHistoricalV1Snapshot` to the sealed `FailsClosed` command names, keeping pass assertions. Applied 2026-09-08 during the authorized v3 remint. Live fail-closed Git identity remains DW-496.
- Owner accepted deleting unused `candidate-test-source-body` from `ApplyCandidateMutation` / `ExpectedCandidateFailure`. Applied 2026-09-08 during the authorized v3 remint. `candidate-subject-test-binding` and `candidate-execution-test-source` still cover the hash fields.
- `PreReviewModeRejectsCaptureAndSupportArguments` does not send `--lifecycle-mode`. Deferred: capture/support already hit the exclusivity branch; a third sealed case is not worth a remint.

## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-06)

- Restated TOCTOU between `require_no_symlink_components` and `stat()`/`open()` in `read_bounded_regular_snapshot` (`tools/validate-oq8-platform-evidence.py:1049-1063`). Already tracked as DW-454; no new DW. Same single-writer CI trust boundary as the 2026-08-30 Group A defer.
- DW-496: Claimed current-source proofs hash frozen Git, not HEAD or the worktree. Remint with DW-457; keep v1/v2 historical and put live proof on a reduced v3 path set — do not freeze the original 24 capability paths.
- DW-497: Full validator requires Story 4.15 tracking already review/done before the packet can pass. Keep spec-done / sprint-review split; do not invert the lifecycle gate or renegotiate frozen Always in this Group A pass.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Browser-level proof of exact destructive-dialog focus restoration needs an authenticated Admin UI E2E fixture with controllable denial responses.
  evidence: The current Playwright fixture lacks `EventStore:Authentication:Issuer`, renders anonymously after token creation fails, and has no backend capable of a write-time 403; an attempted test failed before the dialog initiators rendered.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Baseline-window sprint-status.yaml edits belong to Epic 3 tracking, not Admin surface hygiene.
  evidence: Commits after the Story 5.4 baseline rewrite guarded comments, 3-15/3-16, and retro keys; Story 5.4 code does not own that tracker.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: OQ8 validator remints and Builds/FrontComposer/Memories gitlink moves are later-story work present in the same baseline diff.
  evidence: Story 5.4 forbids entering later DAPR/topology stories; those hunks sit beside the Admin hygiene change-set.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: sprint-status marks epic-3-retrospective done while the 2026-09-07 retro file is still verdict rejected.
  evidence: The mismatch is Epic 3 bookkeeping, not an Admin discovery, MCP, CLI, or confirmation-facts defect.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: InitiatorFocusService may race Fluent dialog unmount; browser activeElement proof remains unverified.
  evidence: RestoreAsync invokes hexalithAdmin.focusElementById immediately after HideAsync/StateHasChanged. A Playwright run with an authenticated Admin UI and a write-time 403 would settle whether the trap still owns focus.

## Deferred from: code review of Story 6.1 Folded Snapshot Frozen Spec (2026-09-08)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-folded-snapshot-frozen-spec.md`
  summary: Story 5.4 Create Backup and Snapshots 401/403 confirm paths close dialogs and restore focus, but page tests only cover cancel and delete-policy denial.
  evidence: Blind-hunter BH-11, edge-case EC-3–EC-8, and verification-gap VG-1/VG-2 cite `Backups.razor` and `Snapshots.razor` confirm catches with no `TriggerBackupAsync`/`SetSnapshotPolicyAsync`/`CreateSnapshotAsync` Forbidden theory. Those files are not Story 6.1's deliverable.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-folded-snapshot-frozen-spec.md`
  summary: OQ8 remint, symlink-skip, and process-kill harness gaps remain Story 4.15 work.
  evidence: BH-12, BH-14, EC-1, and EC-2 cite `Oq8PlatformClosureTests.cs` and the v3 packet. Story 6.1 forbids runtime and test edits.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-folded-snapshot-frozen-spec.md`
  summary: Neighboring 5.4 and 4.7 story-status ledgers disagree with sprint-status in the same baseline-wide diff.
  evidence: BH-13 notes `spec-5-4` done vs tracker review, and `spec-4-7` moving to in-progress. Not caused by the folded-snapshot artifact.

## Deferred from: code review of story-4.15 Group D (2026-09-09)

- `.github/workflows/ci.yml` is a named review-subject binding (`ciWorkflow`) but resolves only through `PRIOR_ROOT_BINDING_HASHES[".github/workflows/ci.yml"] = "6a28bd96…"` via `sha256_git_file(COMPLETED_V1_CLOSURE_COMMIT, …)` (`tools/validate-oq8-platform-evidence.py:3181-3186`), never against live bytes. Current `ci.yml` is `80f90b86…`, and unlike `integration.yml` it is not a v2 or v3 `gateInput`, so the 2026-09 restructuring of that workflow is invisible to the closure validator. Deferred: DW-496's frozen-Git-vs-live-bytes asymmetry extended to a bound workflow; rides the same agreed remint.
- `--filter-not-trait "Category=HeavyweightContainerPublish"` (`.github/workflows/ci.yml:93`) leaves `CorrectiveOciProvenanceReleaseTests.RealMultiRidArchiveContainsExactProvenanceInBothChildConfigs` and `…ContainerPublicationRejectsMissingProvenanceInputs` selected by no workflow; only an attribute-position source check remains, which would pass unchanged if publication provenance broke. Deferred: duplicate of the accepted gap at `deferred-work.md:3534,3598`; needs a scheduled heavyweight lane.
- The `ci / contracts` job does a cold `dotnet restore` with no `~/.nuget/packages` cache under a 25-minute timeout, unlike `integration.yml` which caches keyed on `global.json`/`Directory.Packages.props`/`**/*.csproj`. Deferred: performance and consistency only, no correctness impact, outside the story's evidence scope.

## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff Group E (2026-09-09)

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: The new `CorrectedLifecycleRowsRetainTheirCorrectedStatus` guard runs only in `ci / contracts`, which the live main ruleset does not require, so re-flipping any of the four pinned lifecycle rows fails no blocking check.
  evidence: Required contexts are `advisory`, `ci / build-and-test`, `ci / tenants-source-mode`, `codeql / analyze`, `commitlint / commitlint`, `dependency-review / dependency-review`, `live-sidecar`. The OQ8 validator's `expected_statuses` (`tools/validate-oq8-platform-evidence.py:3525-3533`) excludes `4-6`, `4-7`, `3-15` and `5-3`. Promoting the check is a repository-settings change; already carried as the Group D decision item on the required-check lane.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Rationale comments added inside `development_status` do not survive a tracker regeneration.
  evidence: `build_status` rebuilds `development_status` as a fresh `CommentedMap` and re-adds only a blank line before each epic key (`.claude/skills/bmad-sprint-planning/scripts/sprint_plan.py:290-296`), so the ~20 new comment lines and the `>>> GUARDED <<<` fences are dropped by `sprint_plan.py generate`. Pre-existing fragility that the accepted fence mitigation already acknowledges.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: `epic-3-retro-2026-09-07.md:680` still states the wrong "two sprint-status comment lines" count that this change corrected in the action item.
  evidence: The `epic-3-retro-item-23` action text in `sprint-status.yaml` now records the five-line contiguous block requirement, but the retrospective it cites as `ref:` was not updated. That file is outside this diff and amending an approved retrospective is a separate authority.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Three OQ8 identity gaps restated by the acceptance audit are already open Group D items and each needs the v3 remint.
  evidence: `4-15-oq8-platform-closure-successor.json` pins `selectedOn: 2026-08-29` and asserts `eventStorePlatformComplete: true` against a validator and test file replaced twice since; `integration.yml` proves OQ8 on Dapr runtime `1.18.2` while `COMMITTED_DAPR_RUNTIME_VERSION = "1.18.1"` (`validate-oq8-platform-evidence.py:79`) is what `observations.json` is checked against; the 4.8 ledger's mutable `review` cell sits inside a live-hashed sealed body.

## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff Group F (2026-09-09)

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: The architecture spine now asserts DAPR runtime `1.18.2` while sealed OQ8 evidence is validated against `1.18.1`, with no crosswalk of the transition.
  evidence: `_bmad-output/planning-artifacts/architecture.md:330` records "CI `1.18.2`; deployment examples `1.18.0`" and `.memlog.md` repeats it; `COMMITTED_DAPR_RUNTIME_VERSION = "1.18.1"` (`tools/validate-oq8-platform-evidence.py:79`) is what `observations.json` is checked against. This is the open Group D patch widened to a new surface; it rides the same agreed v3 remint rather than opening the sealed zone.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: `epics.md` pins a stale SHA-256 for `prd.md` under `inputDocumentDigests`.
  evidence: `epics.md:14` pins `8f9c88e8b8665c2d…` while the file hashes `b99effdb414209…`. Pre-existing, introduced by `12d2dfc1` rather than by the Group F commit; fold into the same re-pin pass as the architecture digest, which is filed as an open patch.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: The Group D deferred-work block uses bare prose bullets outside both sanctioned ledger formats, permanently, in an append-only file.
  evidence: The `## Deferred from: code review of story-4.15 Group D (2026-09-09)` block carries three bullets with no `source_spec:`/`summary:`/`evidence:` keys and no `DW-###` id. Pre-existing from `12d2dfc1` and already filed as an open Group E patch; the Group E and Group F blocks appended after it do use the sanctioned flat form.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: The fourth Group E deferred-work entry bundles three distinct issues under one un-idded block, so sweep cannot triage or close them individually.
  evidence: That entry folds the `4-15-oq8-platform-closure-successor.json` generation freeze, the Dapr `1.18.2`/`1.18.1` gap, and the 4.8 live-hashed `review` cell into a single block. The flat block form itself is sanctioned; splitting is housekeeping with no correctness impact.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Docs-only commits are typed `feat:`, inflating the semantic version; the habit is systemic rather than a single bad commit.
  evidence: Between `v3.103.0` and `e302432c` there are five `feat:` commits, three of them documentation-only (`feat: add sprint change proposals…`, `feat: add epic 6 context…`, `feat: add reviews for brownfield traceability…`). The minor bump is therefore already locked in by earlier commits and retyping `e302432c` changes the next version by nothing, while rewriting it means force-pushing `main` past its ruleset. Deferred by owner decision 2026-09-09: accept this window's bump and address the pattern as a commit-convention rule (commitlint scope or path check) rather than per-commit history edits.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Four of the five `epics.md` `inputDocumentDigests` pins are stale after concurrent commit `0825f0dc`; only `architecture.md` was re-pinned.
  evidence: Measured 2026-09-09 after `0825f0dc`: `prd.md` pinned `8f9c88e8…` vs actual `b99effdb414209…`; `DESIGN.md` pinned `3be78b6b…` vs actual `d2185a22cdd9c3…`; `EXPERIENCE.md` pinned `6a058112…` vs actual `b392b7c430e42a…`; `ux.md` pinned `3c827e92…` vs actual `c839bd6a3b24ad…`. `architecture.md` was re-pinned to `7e3dbc7bd335034bd9b98cadfed8b14650b7d811321b326b8f32e1b280960d51` by code review Story 4.15 Group F. The other four were rewritten by commits outside this review's scope and the UX working files were still dirty at measurement time, so pinning them would bind a moving target. Re-pin them in the commit that settles that work. No test or tool recomputes these digests, so the drift is invisible to every check.

## Deferred from: BMad Build review of Story 4.15 Group G (2026-09-09)

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: The break-glass release path can publish after commitlint alone without a successful CI conclusion.
  evidence: `.github/workflows/release.yml` deliberately substitutes commitlint when `bypass-validation=true`; protected-environment approval mitigates but does not prove the dispatched source builds or passes tests.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: The legacy release job retains unused write-scoped identity-token and attestation permissions.
  evidence: The job grants `id-token` and attestation writes while no current step consumes them, unnecessarily increasing the impact of a compromised release dependency.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Required live-sidecar CI captures OQ8 evidence but no required context validates the committed closure packet.
  evidence: The live-sidecar lane is capture-only, while the full closure validator runs in `ci / contracts`, which is absent from the repository's required status contexts.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Operations dead-letter authorization does not provide one end-to-end authenticated caller boundary for both HTTP and actor routes.
  evidence: The HTTP helper accepts any nonempty bearer alongside the configured Dapr caller ID, and Dapr actor methods do not independently apply that caller policy even though the target sidecar supplies the app-channel token.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Dead-letter retention and its single global index grow without compaction and impose cumulative quadratic work.
  evidence: Records retain raw bodies indefinitely; capture rewrites the full index, and activation/backlog observation scans all indexed entries, so storage and processing cost grow with historical traffic.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: An operator retry request waits for the sequential replay drain after durable intent has already been accepted.
  evidence: `RetryAsync` saves state and arms its reminder, then awaits `DrainReplayRequestsAsync`, allowing large backlogs to hold the HTTP invocation open and invite duplicate operator retries after timeout.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Permanent replay HTTP failures are retried as if transient until the replay-attempt budget is exhausted.
  evidence: HTTP 400, 401, 403, and 404 receive reason codes but follow the same requeue path as transient failures unless the numeric attempt limit has been reached.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Terminally rejected dead-letter captures can be acknowledged without any durable recovery record.
  evidence: Oversize, empty, hash-conflicting, and unretainable messages emit telemetry but are not durably retained, so acknowledged data can be irrecoverably lost.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Exhausted startup reconciliation can leave dead-letter health and backlog telemetry falsely clear.
  evidence: The reconciler exits after bounded retries without a durable failure state, health signal, metric, or diagnostic that distinguishes reconciliation failure from an empty backlog.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: The OQ8 Python bootstrap is version-pinned but neither artifact-hash-pinned nor structurally bound to the workflow step that executes it.
  evidence: `requirements-oq8.txt` has no hashes and pip omits `--require-hashes`; validator workflow checks are unscoped substrings that could survive in comments or unrelated steps after the actual bootstrap drifts.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Generated Playwright artifacts with browser session material are tracked in source control.
  evidence: Tracked `.playwright-cli` network traces include antiforgery cookies and ephemeral SignalR connection tokens, exposing session material and adding generated trace bulk to repository history.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Validation performed with a dirty `Hexalith.Tenants` submodule worktree is not reproducible from the superproject diff.
  evidence: Git reports the pinned `54fc4040dc6348e5560fffc246a27e72dc6558fe` gitlink with a dirty suffix; uncommitted nested bytes are not represented by the owning repository's patch.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Active v3 closure intentionally leaves older OQ8 capability paths outside its reduced current-source binding set.
  evidence: Historical v1 identities remain frozen while v3 checks its explicit gate inputs; a later change to an older, unbound capability path can coexist with a passing v3 validator under the accepted DW-496 authority boundary.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Story frontmatter status parsing can miss YAML-equivalent duplicate keys.
  evidence: `parse_unique_frontmatter_status` recognizes only the exact unquoted `status:` spelling, so a quoted key or a space before the colon can evade its ambiguity count and be interpreted differently by another YAML consumer.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Workflow guardrails can miss equivalent Server.Tests invocations and alternate Dapr-version override forms.
  evidence: Contract tests forbid one literal `dotnet test` path and recognize narrow Dapr quoting/location patterns; path variants, solution invocations, double quoting, or job-level values can change effective execution while the expected literal remains elsewhere.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Dead-letter HTTP inputs are not consistently rejected before actor dispatch.
  evidence: A malformed continuation token silently restarts at offset zero, while a malformed tenant identifier can reach actor construction and surface as a server error instead of a bounded client error.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Malformed blank publication-index entries can force unbounded activation scanning and repeated diagnostics.
  evidence: Blank invalid entries do not consume the probe budget, so a corrupted index can traverse an arbitrarily large malformed prefix before reaching valid work.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Provider verification lacks a real-Kestrel authorized Pact interaction that proves generated credential propagation.
  evidence: The verifier injects a credential and the handler validates it, but the only real-Kestrel interaction is unauthorized and succeeds independently of whether the generated credential reaches the provider.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Aspire authentication tests do not prove bounded validation for partial or unsupported audience parameters.
  evidence: Tests cover a valid audience pair and an invalid token endpoint but not either missing half of the pair or an unsupported parameter name before AppHost mutation.

## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-09, Group H)

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: The v3 test receipt's 384 / 1952 test counts are not reproducible from any recorded execution.
  evidence: `evidence/story-4-15-successors/v3/reviews/test.json` attests `contracts-full` 1952/1952 and the validator pins `V3_FULL_CONTRACTS_TEST_COUNT = 1952`, but the spec's Completion Verification records only an isolated `Oq8PlatformClosureTests` run (384), a solution build, and a Contracts build; the live tree reports 259/384 focused failures. Unverified, would be high if false. Settle by running `V3_CONTRACTS_TEST_COMMAND` on a story-isolated worktree of the exact remint and recording the result location in `pre-review-execution.json` or the receipt findings. Settled during the Group H reseal (2026-09-09): `V3_CONTRACTS_TEST_COMMAND` ran on the story-isolated worktree of the resealed remint and reported 1966/1966 (TRX `TestResults/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.trx`), matching the resealed `V3_FULL_CONTRACTS_TEST_COUNT = 1966` and the v3 test receipt; the spec's Group H Completion Verification records the run.

## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff.md (2026-09-09, Group I)

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: The Group H deferred-work row still summarizes the 384/1952 reproducibility gap as open while its evidence paragraph says it was settled.
  evidence: The Group H `summary` still reads “The v3 test receipt's 384 / 1952 test counts are not reproducible from any recorded execution,” while the same entry's `evidence` field records the isolated 1966/1966 `V3_CONTRACTS_TEST_COMMAND` run that settled it. The append-only ledger cannot rewrite that summary; `bmad-loop-sweep` will keep seeing an open unreproducible-count claim. Settlement is already in the evidence paragraph and the spec's Group H Completion Verification.

## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff.md (2026-09-09, Group J)

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: v1 public-document proofs hash live working-tree files rather than the v1 Git snapshot.
  evidence: `validate_review_subject` compares `sha256_file(ROOT / relative)` to `EXPECTED_DOCUMENT_HASHES` (`tools/validate-oq8-platform-evidence.py:3282-3284`) while other historical bindings use `sha256_git_file(COMPLETED_V1_CLOSURE_COMMIT, …)`. Later JWT-doc work therefore breaks Story 4.15 without a v3 gate-input change. Pre-existing; belongs to the later public-document group.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: `--pre-review` still does not pin the full selector historical object after the Group I partial pin.
  evidence: `validate_successor_selector_sdk_link` now checks authority, v1 `packetSha256`, v2 `manifestSha256`, SDK directory, and one SDK file hash (`tools/validate-oq8-platform-evidence.py:3658-3682`). `validate_successor_selector_historical` also pins v1 `packetPath` / directory / `manifestSha256` / `files`, v2 directory, and the SDK manifest. Pre-review can still freeze a selector that final closure would reject. Leftover of the accepted Group I partial pin, not introduced by this remint.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-3-production-authentication-guards-and-secret-stripping.md`
  summary: EnableKeycloak=false still starts source-enabled Tenants hosts without the shared per-run signing key.
  evidence: `ConfigureLocalSymmetricValidation` is applied only to EventStore, Admin.Server, and Sample API; `tenants` and `tenants-api` remain in the run graph without equivalent local JWT wiring. Owner rerouted this remaining review `bad_spec` after loop 8.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-3-production-authentication-guards-and-secret-stripping.md`
  summary: The one-argument Aspire client-credential overload uses generated Keycloak env identities that the imported realm does not contain.
  evidence: `AddHexalithEventStoreSecurity` mints `HEXALITH_EVENTSTORE_CLIENT_USERNAME`/`PASSWORD` while `hexalith-realm.json` is rendered only from `LocalAuthenticationCredentials` placeholders. Owner rerouted this remaining review `bad_spec` after loop 8.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-3-production-authentication-guards-and-secret-stripping.md`
  summary: The tracked-content scanner still misses YAML credential sequences, fully qualified credential constructors, XML CDATA secrets, space-separated CLI secret flags, and `kty=oct` JWKs.
  evidence: `SecretsProtectionTests` skips a YAML value of `-` without scanning child scalars, matches `new NetworkCredential` but not `System.Net.NetworkCredential` or `ClientSecretCredential`, stops XML element values at `<`, has no `--client-secret <literal>` recognizer, and has no JWK `k` detector. Owner rerouted this remaining review `bad_spec` after loop 8.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-3-production-authentication-guards-and-secret-stripping.md`
  summary: Realm render-failure cleanup still swallows a refused owned-directory delete.
  evidence: The `KeycloakRealmTemplate.Render` catch calls `DeleteOwnedDirectory` and ignores a false return, rethrowing only the original setup exception so a leftover secret directory has no retry handle. Owner rerouted this remaining review `bad_spec` after loop 8.

## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff.md (2026-09-10, Group K)

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: `--pre-review` still does not pin the full selector historical object after the Group I partial pin.
  evidence: Restates the Group J leftover. `validate_successor_selector_sdk_link` (`tools/validate-oq8-platform-evidence.py:3658-3682`) still omits v1 `packetPath` / directory / `manifestSha256` / `files`, v2 `directory`, SDK `manifestSha256` / remaining files, and `set(historical)`. `PreReviewRejectsCorruptedSelector` does not mutate those holes. No new action beyond the Group J row.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Sealed 404/1970 counts and the new `--pre-review` tests are not reproducible on the remint tree after the public-document overlay was omitted.
  evidence: Widens the Group J live-hash public-document deferral. Live `docs/guides/configuration-reference.md` is `edd38e7c…` vs pin `e2fde4db…`; `docs/reference/command-api.md` is `1f19e75b…` vs `6b0bfd40…`. `CreateCandidateFixture` copies those live files; `--pre-review` hashes them in `validate_review_subject` before selector checks. The v3 test receipt still records isolated-tree 404/1970. Belongs to the later public-document group.

## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff.md (2026-09-10, Group L)

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Remaining `https://localhost:5001` curl/Location examples on the Command API page were not part of this hunk.
  evidence: Pre-existing. This chunk switched Complete Flow submit to `${EVENTSTORE_URL}` but left other examples on `https://localhost:5001` (`docs/reference/command-api.md:99,116,132,153,246,302,390`). Step 3 of Complete Flow is a separate patch.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Sibling public docs still teach `dotnet run --project` AppHost and `localhost:8180` token recipes.
  evidence: Pre-existing, outside this four-file chunk. Blind Hunter cited `docs/guides/troubleshooting.md` and `docs/assets/regenerate-demo-checklist.md`.

## Deferred from: code review of spec-5-4-admin-surface-safety-hygiene (2026-09-10)

- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: AppHost always injects `EventStore__AdminServer__SwaggerUrl` as `{adminServerHttps}/swagger/index.html`, including publish, while non-Development Admin hosts now omit Swagger.
  evidence: Host/OpenAPI chunk (`src/Hexalith.EventStore.AppHost/Program.cs:374-376`). Pre-existing topology wiring outside this slice; Story 5.4 forbids later DAPR/topology stories. Local Development Aspire can still serve that URL.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: `docs/guides/configuration-reference.md` still documents only public `EventStore:OpenApi:Enabled`; Admin discovery is already stated in `api-contracts.md`.
  evidence: Host/OpenAPI chunk decision (2026-09-10). Deferred: do not remint the already-drifting OQ8 public-document seal from this slice; add the Admin catalog paragraph on the Docs chunk / later public-document remint.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-7-tenants-query-provenance-follow-up.md`
  summary: Make the Tenants no-Keycloak Aspire topology provision valid local JWT authentication without process-level test overrides.
  evidence: EventStore now exits 134 with `OptionsValidationException` because the Tenants AppHost disables Keycloak but supplies neither an authority nor signing key; process-local JWT settings make the exact Story 4.7 proof pass in both modes, so permanent repair belongs to Tenants AppHost authentication composition rather than producer provenance.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-7-tenants-query-provenance-follow-up.md`
  summary: Add real-browser evidence that Admin destructive-dialog close paths restore focus to the initiating control.
  evidence: Existing bUnit tests assert only the `focusElementById` interop call and do not execute `interop.js`; deleting the underlying `element.focus()` would leave them green while keyboard focus restoration fails.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-7-tenants-query-provenance-follow-up.md`
  summary: Add Tenants browser automation proving the global-administrator removal modal wraps focus from its start sentinel to Cancel.
  evidence: The current component test injects a synthetic successful `focusElementById` result and no browser test loads `tenantsFocus.js`, so deployed focus can remain on the invisible sentinel without a failing test.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-7-tenants-query-provenance-follow-up.md`
  summary: Merge handler query-type catalogs across multiple registrations for the same EventStore domain.
  evidence: `AdminOperationalIndexHostedService.RefreshAsync` writes only the refreshed registration's handler set to `admin:query-types:{domain}`, allowing one same-domain registration to overwrite sibling handlers and misroute their queries.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Live Admin CLI mutation commands still have no confirmation gate.
  evidence: Story 5.4 only required unavailable stub commands to return `ExitCodes.Error`; callable `projection pause/resume/reset` and other live groups still execute without a preview/confirm step.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Admin UI token acquisition does not map empty or non-JSON OIDC bodies to a bounded parse error.
  evidence: `AdminApiAccessTokenProvider` JSON parsing is Story 5.3 authentication code in the same baseline window, not this Admin hygiene envelope.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Token-response size-limit handling can classify network `HttpRequestException` as an oversized OIDC body.
  evidence: `LoadIntoBufferAsync` exception filtering is Story 5.3 token-acquisition code in the same baseline window.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Non-int32 `expires_in` values can throw during Admin token parse.
  evidence: `expires_in` handling is Story 5.3 token-acquisition code in the same baseline window.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Sample BlazorUI token acquisition has the same OIDC empty/non-JSON parse gap as Admin UI.
  evidence: `EventStoreApiAccessTokenProvider` is the Story 5.3 sample twin, not Admin surface hygiene.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Publish-mode Tenants source inclusion can omit previously included tenant projects.
  evidence: `HEXALITH_TENANTS_SOURCE` publish topology is later DAPR/authentication work this story forbids entering.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Named Admin/Sample token HTTP clients are not proven through `AddAdminUI` / host composition.
  evidence: Redirect-refusal tests call `AddHttpClient` on a fresh `ServiceCollection`, so removing the production registration would leave those tests green.

## Deferred from: code review of spec-5-4-admin-surface-safety-hygiene.md (2026-09-10, Host+MCP+CLI+docs)

- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Bash health completions still advertise a non-existent `--interval` flag (`--timeout` is the real option).
  evidence: Pre-existing `CompletionScripts.GenerateBash` health stanza. This chunk only rewrote backup and tenant inventories; zsh/PowerShell health already offer `dapr` without `--interval`.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: `docs/guides/configuration-reference.md` JWT, AppHost, and publish-mode UI grant edits sit beside the new Admin OpenAPI section.
  evidence: Other-story content in the same baseline window (Story 5.3 authentication / later topology). Story 5.4 Never forbids reworking that authentication surface from this hygiene story.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: CLI inventory still says profiles persist to `.eventstore-admin-profiles.json` while `ProfileManager` uses `~/.eventstore/profiles.json`.
  evidence: Pre-existing sentence in `docs/brownfield/component-inventory.md`; this chunk rewrote the adjacent backup inventory and left the path line unchanged.

## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff.md (2026-09-10, Group B re-review)

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Bound-path Git tests named fail-closed still expect pass.
  evidence: Restates DW-496 / Group B owner acceptance. `ChangedOrDeletedBoundCapabilityPathFailsClosed`, `HiddenBoundCapabilityPathFailsClosed`, and `NonDescendantHeadFailsClosed` keep pre-review pass assertions (`Oq8PlatformClosureTests.cs:1890-1968`). Live current-source Git rejection remains the validator remint, not this tests-only chunk.

## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff.md (2026-09-10, Group M)

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Bound-path `currentVerification` is JSON-pinned, not Git-checked against HEAD.
  evidence: Restates DW-496. v1 `source-artifact-identity.json` `currentVerification.source` is `"current HEAD Git tree"` and the three receipts claim 24-path HEAD/worktree equivalence, but `validate_source_state` hashes `LANDED_SOURCE` / `COMPLETED_V1_CLOSURE_COMMIT` and `git_diff_is_clean` has no callers. The packet records no `reviewedAtCommit`. Keep v1 historical; live proof stays on the reduced v3 gate-input set.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Sealing validator bytes are not the landed-commit blob.
  evidence: `validator-sha256.txt` is `96520190…`; landed `5e8f175b` is `585e4d86…`. `landedGitByteOverrides` and `closureEvolvedPaths` already state that split. Reminting v1 limitations/handoff to repeat it is the DW-496 keep-historical path. Live consumer instructions are the v3 handoff.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: The tests that execute this packet are not a required merge check.
  evidence: Not caused by the v1 packet files. Already the Group D ruleset decision: `Oq8PlatformClosureTests.ApprovedSourceOnlyHandoffPasses` runs in `ci / contracts`, which is not a Protect required check; `live-sidecar` invokes the validator only with `--capture-directory`.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: The sealed test receipt attests workflow and Tenants reruns that the bound execution log does not contain.
  evidence: Owner deferred 2026-09-11: v1 receipt prose is not a gate; reminting for two unbound clauses contradicts keep-historical. `reviews/test.json` finding 4 names workflow guards and Tenants skip/token guards; `pre-review-execution.json` has 32/237 and no `ReleasePackageManifestTests` or Tenants command. If v1 is reminted for a real gate-input change, drop those two clauses then.

## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff.md (2026-09-11)

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: The active v3 consumer handoff exposes no erratum for the historical v1 test receipt's unreproducible qualitative rerun claims.
  evidence: The v1 receipt predates the reviewed ledger delta and remains immutable historical evidence. The validator binds the receipt bytes but only requires nonblank findings; the v1 execution inventory contains no workflow-guard or Tenants command, and the v3 handoff/limitations disclose no erratum. A consumer-visible correction requires an owner-authorized v3 reseal and fresh content-bound review.

## Deferred from: code review of spec-5-4-admin-surface-safety-hygiene.md (2026-09-11, Host/OpenAPI follow-up)

- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: AppHost advertises an unavailable Admin Swagger URL outside Development.
  evidence: Reconfirmed the existing Story 5.4 deferred item at `src/Hexalith.EventStore.AppHost/Program.cs:374-376`; the unconditional publish-time `EventStore__AdminServer__SwaggerUrl` predates this review baseline and points at a route non-Development Admin hosts intentionally omit.

## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-12)

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: The declared 24-path current-source proof still hashes historical commits and never checks the current HEAD/worktree.
  evidence: Restates DW-496 and the owner's accepted split: keep v1/v2 historical and use the reduced active-v3 gate-input set rather than freeze the original 24 paths. `git_diff_is_clean` remains unused; `validate_source_state` hashes `LANDED_SOURCE` / `COMPLETED_V1_CLOSURE_COMMIT` (`tools/validate-oq8-platform-evidence.py:910,1977-2025,2773-2803`).
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Story/sprint frontmatter extraction can miss YAML-equivalent duplicate status keys.
  evidence: Restates the previously accepted Group G defer. Replacing the bounded status extractor with full YAML parsing adds dependency and compatibility complexity for a low-frequency repository-authoring error (`tools/validate-oq8-platform-evidence.py:3582-3594`).
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Workflow bootstrap checks are substring-based and not scoped to executable workflow steps.
  evidence: Restates the previously accepted Group G defer. The workflow is content-bound, and structural workflow parsing was judged disproportionate for the current threat model (`tools/validate-oq8-platform-evidence.py:3408-3418`).
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Full validation requires lifecycle values already at `review` / `done` instead of advancing them only after validation succeeds.
  evidence: Restates DW-497 and the owner's accepted lifecycle disposition: keep spec `done` and sprint `review` until the lifecycle contract is redesigned (`tools/validate-oq8-platform-evidence.py:3606-3632,3811-3822`).

## Deferred from: code review of spec-5-4-admin-surface-safety-hygiene.md (2026-09-12)

- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Valid tenant identifiers `admissions`, `export-stream`, and `import-stream` collide with fixed backup controller routes, so `backup-trigger` cannot reach the deferred tenant-backup action for those names.
  evidence: The collision predates Story 5.4's MCP preview changes. Resolving it requires a controller route/versioning or tenant-compatibility decision outside this story's deferred-backup boundary (`BackupWriteTools.cs:36`; `AdminBackupsController.cs:58,144,183,228`).
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: CLI inventory names `.eventstore-admin-profiles.json` instead of the implemented `~/.eventstore/profiles.json` path.
  evidence: Unchanged pre-existing text already recorded by the earlier Story 5.4 chunk review (`docs/brownfield/component-inventory.md:61`; `ProfileManager.cs:29-45`).
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Authentication documentation omits published-UI settings from its exhaustive table, omits the symmetric `AllowedAlgorithms` rule, and permits Development HTTP token endpoints that the Aspire helper rejects.
  evidence: Story 5.3 authentication/AppHost content in the mixed baseline window; Story 5.4 explicitly excludes reworking that boundary (`docs/guides/configuration-reference.md:419,446,460,753-804`; `HexalithEventStoreSecurityExtensions.cs:472-475,717-735`).

## Deferred from: code review of spec-5-4-admin-surface-safety-hygiene.md (2026-09-12, Group 1 adversarial review)

- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: CLI inventory still names `.eventstore-admin-profiles.json` instead of the implemented `~/.eventstore/profiles.json` path.
  evidence: Reconfirmed unchanged pre-existing text already tracked by the earlier Story 5.4 review (`docs/brownfield/component-inventory.md:61`; `ProfileManager.cs:29-45`).
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Authentication documentation omits published-UI quick-reference settings and symmetric-mode rules, and permits Development HTTP token endpoints that publish composition rejects.
  evidence: Reconfirmed Story 5.3 authentication/AppHost content from the mixed baseline window; Story 5.4 explicitly excludes reworking that boundary (`docs/guides/configuration-reference.md:419,446,460,753-804`; `HexalithEventStoreSecurityExtensions.cs:472-475,717-735`).
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Valid tenant `admissions` collides with the fixed backup route and cannot reach the deferred tenant-backup action.
  evidence: Reconfirmed pre-existing controller-route ambiguity requiring a route/versioning or tenant-compatibility decision outside Story 5.4 (`BackupWriteTools.cs:36`; `AdminBackupsController.cs:58,228`).

## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-12, resumed build)

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Story 4.14 `observations.json` is parsed before any input-size bound is enforced.
  evidence: The raw CTRF correction does not cover this pre-existing evidence input, so a hostile oversized observation document can consume unbounded memory before validation.
  tracked_as: DW-503 — close together; this bullet carries no id of its own.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: The historical SDK successor directory does not reject extra unmanifested entries.
  evidence: `validate_successor_manifest` verifies the declared manifest files but never compares the actual successor tree with the expected exact set, allowing unreviewed material beside the sealed packet.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Existing PostgreSQL image mutation tests fail on historical source identity before exercising semantic workflow and fixture extraction.
  evidence: The `semantic-workflow-tag` and `semantic-fixture-tag` rows therefore do not prove the semantic image-drift diagnostics they are intended to guard.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Story 4.14 pending-review history lacks a direct immutable mutation test.
  evidence: Existing coverage mutates `observations.json` and exact directory contents but does not rewrite the pending fields in `review-records.json` and assert fail-closed rejection.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Protected-content scanning rejects `password=<value>` but not the equally secret-like `password: <value>` form.
  evidence: A credential embedded in an otherwise permitted reviewer finding or evidence string can pass the pre-existing leakage scan and be committed.
  tracked_as: DW-504 — close together; this bullet carries no id of its own.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Sprint-status size validation occurs only after the entire file has been read into memory.
  evidence: `parse_development_status` enforces `MAX_SPRINT_STATUS_BYTES`, but its caller uses unbounded `read_text` first, so the limit does not bound initial allocation.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Historical closure validation still hashes mutable live Dapr component files.
  evidence: `validate_capture_packet` reads current `deploy/dapr/statestore-postgresql.yaml` and `resiliency.yaml` even in historical-only modes, so legitimate later configuration drift can invalidate immutable history.
- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: PostgreSQL workflow extraction ignores `docker pull` commands outside the named authority step.
  evidence: `extract_v2_workflow_image` searches only the matched `Pull PostgreSQL container image` step body, so an additional mutable pull elsewhere is not rejected by the pre-existing semantic guard.

## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-12, Group O)

### DW-498: PyYAML hash set is manylinux-x86_64-CPython-only with no disclosed platform constraint.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-12 Group O)
location: requirements-oq8.txt:1-8; tools/validate-oq8-platform-evidence.py:83-92
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: medium
reason: Verified against the PyPI 6.0.3 file list — the seven pinned digests are exactly the cp38-cp314 manylinux x86_64 wheels. Every aarch64, musllinux, s390x and cp314t free-threaded wheel and the sdist are absent, so under `--require-hashes --no-deps --only-binary=:all:` the documented consumer bootstrap hard-fails on arm64 Linux, Alpine, or a free-threaded interpreter. `limitations.json` states no platform constraint while all four public documents instruct every clean consumer to run that command. CI on ubuntu-latest x86_64 is unaffected. Both remedies are Zone B: adding digests changes a bound validator constant, and disclosing changes sealed limitations. `run2-blind-07` declined broadening on macOS/Windows grounds without considering these Linux cases.
status: open

### DW-499: actionlint is canonical receipt evidence and a documented rotation step but is gated by no workflow.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-12 Group O)
location: .github/workflows/ci.yml; .github/workflows/integration.yml; docs/ci.md:106
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: medium
reason: `V3_ACTIONLINT_COMMAND` appears in the pre-review execution record, the test receipt and step 4 of the rotation guide, but `grep -rn actionlint .github/` returns nothing. The receipt's own verification command is therefore not reproducible in CI, and a later workflow edit lands with no static validation. `run2-blind-09` already declined repository-wide tool installation.
status: open

### DW-500: Raw CTRF inputs bypass the new candidate depth, node and protected-content scans.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-12 Group O)
location: tools/validate-oq8-platform-evidence.py:1364,1484
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: medium
reason: `sanitize_ctrf` and `sanitize_support_ctrf` call `load_json_bytes`, not `load_candidate_json`, so up to 8 MiB of caller-supplied CTRF is parsed without the depth/node bounds and protected-content scans this change added elsewhere. A direct fix is not available: `PLACEHOLDER_RE` matches `<[^>]+>`, so applying the candidate scan would reject any test name containing a generic type parameter.
status: open

### DW-501: PLACEHOLDER_RE applies to all candidate evidence JSON and will fail closed on the word "unknown".

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-12 Group O)
location: tools/validate-oq8-platform-evidence.py:639,824
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: medium
reason: `scan_json_protected_content` now applies `PLACEHOLDER_RE` (`\bTBD\b|\bTODO\b|\bUNKNOWN\b|<[^>]+>`, IGNORECASE) to every string in every candidate evidence JSON. Nothing trips it today, but a future reviewer finding, scope string or command containing the word "unknown" — including this repository's own AD-15 `Unknown` provenance value — or any angle-bracket token will fail validation with `Candidate JSON contains a placeholder`. Settled by deciding whether the placeholder scan should apply to reviewer prose at all.
status: open

### DW-502: Duplicate-support-case diagnostic echoes an unscanned caller-controlled test name.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-12 Group O)
location: tools/validate-oq8-platform-evidence.py:1504
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: medium
reason: The new `Duplicate deterministic support test case: {name}` message echoes an unscanned value from the raw CTRF to stderr, and `fail()`/`require()` bound nothing — only the generic `except Exception` branch truncates and redacts. Pre-existing pattern: the adjacent `Unexpected or ambiguous deterministic support test` message already echoes the same value, and the 8 MiB raw cap added by this change is a net improvement over the previously unbounded read.
status: open

### DW-503: observations.json is parsed with no input-size or symlink bound.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-12 Group O)
location: tools/validate-oq8-platform-evidence.py:1191-1192,1559
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: medium
reason: Both CTRF inputs were routed through `read_bounded_raw_input` by this change, but the sibling `observations.json` from the same `--capture-directory` still reaches `read_text` then `load_json` with no size or symlink check, and the `is_file()` guard follows symlinks. Duplicate of the id-less entry filed by the same change and of `run2-blind-10`; recorded here only so the class has a citable id — close both together.
duplicate_of: id-less bullet "Story 4.14 `observations.json` is parsed before any input-size bound is enforced." under `## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-12, resumed build)`; and `run2-blind-10`. Closing DW-503 closes all three.
status: open

### DW-504: Protected-content scanning rejects `password=<value>` but not `password: <value>`.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-12 Group O)
location: tools/validate-oq8-platform-evidence.py:818
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: medium
reason: A credential written in the `password:` form can pass the leakage scan and be committed inside an otherwise permitted reviewer finding or evidence string, while this same change hardened the surrounding scanner with depth/node bounds and placeholder/claim scans. Duplicate of the id-less entry filed by the same change and of `run2-edge-01`; recorded here only so the class has a citable id — close both together.
duplicate_of: id-less bullet "Protected-content scanning rejects `password=<value>` but not the equally secret-like `password: <value>` form." under `## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-12, resumed build)`; and `run2-edge-01`. Closing DW-504 closes all three.
status: open

### DW-505: Story 4.15 is pinned at sprint review plus spec done, now hardened by an always-on repository probe.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-12 Group O)
location: tools/validate-oq8-platform-evidence.py:3713; tests/Hexalith.EventStore.Contracts.Tests/Packaging/Oq8PlatformClosureTests.cs:2087-2097
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: medium
reason: The final lifecycle map requires sprint `review` and spec `done` simultaneously, and the new `CheckedInRepositoryLifecyclePassesWithoutMutation` runs the final validator against the checked-in repository, so flipping either value turns the entire Contracts lane red with no explanatory message. This hardens the inversion accepted as DW-497; reversing it is that lifecycle-contract decision, not a local fix.
status: done
resolution: Story 4.15 v4 moved the checked-in probe to select the exact ready-to-close or closed lifecycle mode, added a complete default-validation probe, and made isolated final/closed modes lifecycle-only and explicitly non-authorizing for evidence.

## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-13, Group P)

### DW-506: Both v3 canonical encoders emit non-JSON NaN/Infinity, a third hand-written copy survives, and no test falsifies any of it.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-13 Group P)
location: tools/release_evidence_handlers/v3.py:80,544; tools/deployed_runtime_parity_handlers/v1.py:222; tools/capture-corrected-deployed-runtime-parity-smokes.py:58
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: medium
reason: `canonical_bytes` and `_publisher_canonical_bytes` both omit `allow_nan=False`, so they encode the JavaScript literals `NaN`/`Infinity` and hash bytes no conforming JSON reader can parse. Measured after the Group P revert: `canonical_bytes({"a": nan})` returns `b'{"a":NaN}\n'` and `_publisher_canonical_bytes` returns `b'{\n  "a": NaN\n}\n'`, the latter feeding `record_hash`. The branch is reachable — `load_json_bytes` and `_load_json_value_bytes` call plain `json.loads` with no `parse_constant`, so `{"a": NaN}` parses. Three hand-written copies of the canonical encoder remain (`grep -rn "def canonical_bytes" tools/`), and the capture copy is itself a pinned verifier input of the same Story 3.15 packet. No test under `tests/` exercises non-finite values through any of them. Commit `e9292354` fixed the first two and consolidated v1 onto v3, but was reverted as `ec5c3da8` because it moved three sealed pins with no re-mint; the fix is correct and blocked only on that re-mint. All four files are Zone B.
status: done 2026-09-23 (Story 3.15 DW-508 trust-path re-mint)
resolution: Both v3 canonical encoders now set `allow_nan=False`, all trusted JSON loaders reject nonfinite numbers and exponent overflow, and `CanonicalCodecsRejectNonFiniteNumbers` exercises the encoders and loaders. The capture tool still contains a separate hand-written canonical encoder; it also sets `allow_nan=False` and is covered by that test. Consolidating that safe duplicate remains outside this correction because capture bytes are subject-bound.

### DW-507: The assembler-identity guard is tautological and accepts a layout-preserving copy executed from outside the repository.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-13 Group P)
location: tools/assemble-corrected-deployed-runtime-parity.py:116,142-154; tests/Hexalith.EventStore.Contracts.Tests/Packaging/CorrectedDeployedRuntimeParityClosureTests.cs:3941-4004
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: medium
reason: `repository_root()` returns `Path(__file__).resolve().parents[1]` and `executing_assembler_path()` compares `Path(__file__).resolve()` against `(root / ASSEMBLER_FILE).resolve()`, so both sides derive from the same path and the comparison cannot fail. The guard exists to stop a copied assembler from stamping the pristine repository file's digest into the closure it produces. `e9292354` attempted a fix but did not close it: reproduced during this review that a `tools/` copy plus `git init` plus an empty `Hexalith.EventStore.slnx` marker still passed `repository_root`, `executing_assembler_path` and `verify_handler_provenance`, and that `GIT_DIR`/`GIT_WORK_TREE` redirect the supposedly independent root. That attempt was reverted as `ec5c3da8`, restoring this defect knowingly. A correct fix must first settle what an independent root is and whether a hard git-and-work-tree precondition is acceptable, since the attempted version broke the guard's only test by aborting before it. Zone B.
status: done 2026-09-23 (Story 3.15 DW-508 trust-path re-mint)
resolution: The assembler now derives its repository root through Git with `GIT_*` redirections removed, verifies the release commit is an ancestor of `HEAD`, and compares its executing path with the bound path. The Contracts suite covers unrelated and redirected repositories. `AssemblerRefusesOffPathCopyInsideValidReleaseLineage` uses a checked-out clone with the Story 3.14 producer inputs present, reaches the bound-path refusal, and asserts that both the retained and copied closure stay unchanged. With the path guard disabled, that same off-path copy can re-mint and rewrite the copied closure, so the unchanged-closure assertion is load-bearing.

### DW-508: The A7/A8 corrections and the Story 3.15 re-mint that must carry them.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-13 Group P)
location: _bmad-output/implementation-artifacts/evidence/story-3-15/f343bb0153e9cdcb8b12ec10153813072f5ad38d/{subject,closure}.json; tools/validate-corrective-release-evidence.py:35; tools/validate-corrected-deployed-runtime-parity.py:48; _bmad-output/implementation-artifacts/3-15-corrected-deployed-runtime-parity-closure-proof-packet.md:55
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: high
reason: `tools/release_evidence_handlers/v3.py`, `tools/deployed_runtime_parity_handlers/v1.py` and `tools/assemble-corrected-deployed-runtime-parity.py` are sha256+size-pinned decision inputs of the Story 3.15 closure packet and of both retained-evidence validators. Any correction to them — DW-506, DW-507, or the subprocess hardening and path-redaction items recorded in the Group P findings — moves those pins and requires one re-mint of the subject, the closure, the proof-packet table and both validators' pins, which rejects the three existing 3.15 receipts and needs fresh architecture, security and test sign-off. Landing them one at a time is what turned the Contracts lane red at 1987/204/0 and failed both validators, requiring revert `ec5c3da8`. Batch every item into a single authorized re-mint. Note the asymmetry that hid this: none of the three files is an OQ8 v3 gate input, so `validate-oq8-platform-evidence.py` stayed green throughout, and `Contracts.Tests` is absent from `unit-test-projects` in `.github/workflows/ci.yml`, so the failures surfaced only in `ci / contracts`, which the live `main` ruleset does not require.
status: done 2026-09-23 (Story 3.15 corrected subject `7d64f87e...`)
resolution: The batched trust-path correction re-minted the subject to `7d64f87e...`; the retained verifier passes with three subject-bound receipts. The Group P subprocess hardening landed as bounded Git subprocesses with `GIT_*` redirections removed, UTF-8 replacement decoding, and checked output; root and lineage failures use support-safe reasons without echoing the checkout path, closing the path-redaction item. The smoke-capture producer's top-level `subprocess` shadowing gap remains deferred under the 2026-09-24 owner-authorization closure EH1 entry below; fixing its sealed bytes requires a new subject and receipts. Under review decision D2, the owner chose to count the spec Change Log's 2026-09-23 architecture sign-off statement (a narrative result), the self-attested `bmad:murat` Test Architect receipt (parity-subject acceptance), and the four-layer 2026-09-23 receipt-collection code review (findings and triage) toward DW-508. No dedicated Story 3.15 architecture review, Security Reviewer record, or trust-path-test attestation is retained; Story 4.15 v4 reviews bind a different subject. Issue #352 comment `5803577826` is a separate as-observed, mutable external citation for after-the-fact owner ratification of receipt collection, not a hash-closed packet input or part of the verifier's 3/3 verdict; it grants no operational authority.

## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-13, Group Q)

### DW-509: The sealed v3 gate-input digest for `global.json` hashes the CRLF worktree file, not the committed blob, so the OQ8 gate cannot pass on a clean checkout.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-13 Group Q)
location: _bmad-output/implementation-artifacts/evidence/story-4-15-successors/v3/source-artifact-identity.json:40; .gitattributes:1; tools/validate-oq8-platform-evidence.py:3001-3006
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: high
reason: `global.json` begins `7b 0d 0a` (CRLF). Its worktree sha256 is `75eb0b352fe66139782d7d635e60a74b66a51ea2cd2a483e93f0e0d35f6da654`, which is exactly the pinned `gateInputs` value, while `git cat-file blob HEAD:global.json` hashes to `25b36d45123efa1d03786506dadad7546069f8563cddd4b509849b5c3631e9f5`. `.gitattributes` carries `* text=auto` and has no rule for `global.json`; of the 13 v3 gate inputs it is the only one whose pin matches the worktree rather than the committed blob. Measured: substituting the committed blob makes `validate-oq8-platform-evidence.py` fail closed with `Story 4.15 v3 gate-input identity drift: global.json`, exit 1, and CI at `dfc0ac55` shows `ci / contracts` failing with 23 such failures — identical at the control `17779677`, so this is pre-existing. Consequence: every "validator exits 0 in all four modes" and "Contracts 1987/0/0" measurement in the Group O and Group P records is reproducible only on a CRLF worktree, and the Group P Decision 3 disposition was closed on that basis. This is the Story 3.3 CRLF-in-worktree/LF-in-index class, which leaves `git status` clean. Fix = add `global.json text eol=lf` to `.gitattributes` and re-mint that digest across `source-artifact-identity.json`, `review-subject.json` and `pre-review-execution.json`, plus an `Oq8PlatformClosureTests` case asserting every `gateInputs` entry equals `git cat-file blob HEAD:<path>`. Sealed work — batch into the DW-508 re-mint.
blocks: (cleared 2026-09-19) DW-515 is no longer blocked by this entry: the mechanism was resolved by `76051c70`, so `ci / contracts` can now be sequenced on its own merits.
status: done 2026-09-19 (code review, Story 4.15 Group R)
resolution: Resolved by `76051c70` (`fix(gitattributes): enforce crlf for global.json and lf for v3 evidence`), which added `global.json text eol=crlf` at `.gitattributes:38`. Note the fix is the INVERSE of the remediation prescribed above: rather than normalising the file to LF and re-minting the digest, it makes the CRLF worktree form deterministic on every checkout, so the existing sealed pin `75eb0b35...` is what a clean clone now materialises. Verified 2026-09-19 at local HEAD: `git check-attr text eol -- global.json` reports `text: set` / `eol: crlf`; the worktree hash equals the sealed v3 gate-input pin; and the validator exits 0 in all four modes (default, `--historical-v1-only`, `--historical-v2-only`, `--lifecycle-mode final`). The prescribed acceptance test -- "an `Oq8PlatformClosureTests` case asserting every `gateInputs` entry equals `git cat-file blob HEAD:<path>`" -- was never added and is UNSATISFIABLE under the chosen approach, because `global.json`'s pin deliberately does not equal the committed blob (12 of 13 gate inputs match the blob; `global.json` matches only the worktree). Residual risk is carried forward as Group R decision #10: `.gitattributes` is not itself a gate input and its hash is pinned nowhere, so removing line 38 silently re-breaks the gate with no sealed guard noticing. That is folded into the Group R reseal.

### DW-510: Two required checks, `advisory` and `ci / build-and-test`, are red on `main`.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-13 Group Q)
location: .github/workflows/ci.yml; tests/Hexalith.EventStore.Server.Tests
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: medium
reason: At HEAD `dfc0ac55` the check runs are `advisory: failure`, `ci / build-and-test: failure`, `ci / contracts: failure`, with `ci / tenants-source-mode`, `codeql`, `commitlint`, `live-sidecar` and `ci / semantic-release-governance` green. All three failures are identical at the control `17779677`, so none is caused by the Group Q delta. `ci / build-and-test` fails on `tests/Hexalith.EventStore.Server.Tests` (Dapr `SocketException (111): Connection refused`), the project already documented as excluded from the baseline. The review-relevant consequence is that `main` sits red on two required contexts, so a genuine new regression on either lane would be indistinguishable from the standing failure, and the ruleset cannot be relied on as a signal while that holds.
status: open

### DW-511: The layout-preserving-copy refusal case and a NaN characterization case are missing and can only go green with the sealed fix.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-13 Group Q)
location: tests/Hexalith.EventStore.Contracts.Tests/Packaging/CorrectedDeployedRuntimeParityClosureTests.cs:3941-4004
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: medium
reason: `AssemblerRefusesExecutionOffTheBoundRepositoryPath(mode: "assembler")` copies the assembler to a flat `Path.GetTempPath()/*.py`, where `parents[1]` is `/` and the comparison fails for reasons unrelated to repository identity — so it passes against the tautological guard and reports it as covered. No case copies `tools/` intact; measured, such a copy passes `repository_root`, `executing_assembler_path` and `verify_handler_provenance`. Separately, no test anywhere exercises `NaN`/`Infinity` through the Python canonical encoders. Both assertions can only pass together with the DW-506/DW-507 code change, so they belong in the DW-508 batch, and that batch also owes a rewrite of the message-shape assertion the current test pins. Worth recording: this test file is **not** pinned by the Story 3.15 packet (0 hash hits, 0 mentions in `subject.json`), so it is Zone A and costs no reseal of its own.
status: done 2026-09-23 (Story 3.15 DW-508 trust-path regression coverage)
resolution: `CanonicalCodecsRejectNonFiniteNumbers` covers the trusted and capture encoders, and `AssemblerRefusesOffPathCopyInsideValidReleaseLineage` now proves the bound-path refusal after the release-lineage check succeeds. The older flat `/tmp` copy test remains as coverage of repository-root refusal. The capture tool's hand-written encoder remains separate but rejects nonfinite values.

### DW-512: Only `references/Hexalith.Builds` is pinned by a test; the other four root gitlinks are governed by nothing.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-13 Group Q)
location: tests/Hexalith.EventStore.Contracts.Tests/Packaging/ContainerPublishingGovernanceTests.cs:632
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: low
reason: `ContainerPublishingGovernanceTests` asserts the `references/Hexalith.Builds` gitlink against an approved release SHA, but `references/Hexalith.Commons`, `references/Hexalith.FrontComposer`, `references/Hexalith.Memories` and `references/Hexalith.Tenants` are asserted by no test, no validator and no required check. That is the mechanical reason three undisclosed bumps rode into `dfc0ac55` unnoticed, and why the Builds/Commons pair in `9f0714ef` had to be caught by a human reading a diff. Closing it adds new governance surface rather than correcting a defect in this delta, so it is deferred rather than patched; the frozen Ask-First clause naming "submodule state" is the policy this would mechanize.
status: open

### DW-513: `spec-4-7` asserts in the present tense a root Tenants gitlink that the Group Q delta falsifies.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-13 Group Q)
location: _bmad-output/implementation-artifacts/spec-4-7-tenants-query-provenance-follow-up.md:91
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: low
reason: The line reads "Validation resumed on 2026-09-10 at EventStore `293c69c4…` and published Tenants `2fac18396ff11a4459de053b3ebb7ddfe7c13e30`; the root gitlink selects that exact Tenants SHA." The Tenants bump in `dfc0ac55` moves that gitlink to `ff43dc941b01d4a68070f92dde0536f5ab1ef4df`, so the present-tense claim is now false in a story recorded `done`. The fix edits another story's spec, which this review does not do unilaterally; record it so the next Tenants-provenance pass or the 4.7 record owner can restate it as an as-of-date observation.
status: done 2026-11-24
resolution: Tie the Tenants pin to the 2026-09-10 EventStore revision rather than the moving root checkout. git ls-tree on 293c69c42d35dee26682d42f05c943c0b65786f4 confirms the exact published Tenants SHA.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-2-payload-protection-contracts-and-golden-vectors.md`
  summary: Existing typed unreadable outcome record formatting can expose the sensitive-by-default metadata key alias when callers log the whole outcome.
  evidence: `PayloadUnprotectionOutcome` and `SnapshotUnprotectionOutcome` predate Story 8.2 and retain `EventStorePayloadProtectionMetadata`; none overrides generated record formatting, so its pre-existing `KeyAlias` can appear in `ToString()`. Story 8.2 must preserve those v1 contracts, so a bounded diagnostic-format change belongs to a separately authorized compatibility change.

### DW-514: Hexalith.Memories and Hexalith.Tenants pin `references/Hexalith.EventStore` at the reverted `4502913c` and need corrective bumps.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-13 Group Q, Decision 1)
location: references/Hexalith.Memories (`d99bc963`); references/Hexalith.Tenants (`ff43dc94`)
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: high
reason: `dfc0ac55` advanced both gitlinks to commits whose own `references/Hexalith.EventStore` pin is `4502913cafbb6151a17544923b5b1ba76ea5e5ec` — measured, `Memories` from `6b0247ac` and `Tenants` from `8745b14b`. That is the merge `dfc0ac55` exists to revert: at that tree `Contracts.Tests` is 1987/204/0 and `validate-corrective-release-evidence.py` exits 1 with "trusted live handler source does not match its pinned SHA-256". So EventStore removed the broken handlers from its own `main` while simultaneously republishing them as two consumers' pins. EventStore's own build surface is unaffected (no `Directory.Packages.props`, `Directory.Build.*`, `global.json`, `.csproj` or `release-packages.json` change in any of the three bumps) and all gitlinks are reachable on their submodule `origin/main`, so this is not a dangling-pointer or build-break issue in this repository — the exposure is downstream, in any Memories or Tenants checkout or CI lane that resolves its EventStore submodule. Owner decision 2026-09-13 (Decision 1): **leave EventStore's gitlinks as they are and open corrective bumps in Hexalith.Memories and Hexalith.Tenants that re-pin EventStore past the revert.** That work is external-repository scope under the frozen Ask-First clause and is not performed by this review. The third bump in the same commit, `references/Hexalith.FrontComposer` `1b3608c9`→`b0ad2fb6` (30 files / +15,446 lines upstream), pins EventStore at `059f6a89` and is unchanged from its predecessor, so it needs disclosure but no corrective bump.
status: open

### DW-515: `ci / contracts` must become a required check on `main`, sequenced behind DW-509.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-13 Group Q, Decision 2)
location: .github/workflows/ci.yml:45,88-100; repository ruleset `repos/Hexalith/Hexalith.EventStore/rules/branches/main`
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: high
reason: The Story 3.14/3.15 handler-pin cascade is correctly asserted at `CorrectedDeployedRuntimeParityClosureTests.cs:2257`, but only inside `tests/Hexalith.EventStore.Contracts.Tests`, which `.github/workflows/ci.yml:24-42` excludes from `unit-test-projects`; it runs solely as `ci / contracts`. Re-verified live 2026-09-13: the required contexts are `advisory`, `ci / build-and-test`, `ci / tenants-source-mode`, `codeql / analyze`, `commitlint / commitlint`, `dependency-review / dependency-review`, `live-sidecar` — `ci / contracts` is not among them, and the one required job running a Python validator (`live-sidecar`) uses a gate-input set containing none of the three handler files. Net: no required check observes the pins, which is why `4502913c` merged green over a 204-red lane. Owner decision 2026-09-13 (Decision 2): **add `ci / contracts` to the required checks, after DW-509 lands.** Sequencing is mandatory — the job is currently red for the unrelated `global.json` gate-input reason, so requiring it first would block every merge. The two alternatives were examined and rejected: moving the validators into `ci / build-and-test` would require changing `Hexalith/Hexalith.Builds/.github/workflows/domain-ci.yml@main` (shared, submodule-owned) and would wire in `validate-corrected-deployed-runtime-parity.py`, which exits 1 at HEAD on its pre-existing receipt gate; folding Contracts back into `unit-test-projects` would drop the `--filter-not-trait "Category=HeavyweightContainerPublish"` exclusion, which `ContainerPublishingGovernanceTests.cs:1006` asserts must be present in `ci.yml`. This is a repository-settings change, owner-only; not applied by this review.
status: open
unblocked: 2026-09-19 (code review, Story 4.15 Group R) -- DW-509 is resolved, so the stated sequencing precondition is met. Requiring `ci / contracts` is now gated only on the Group R reseal landing and being published, since `main` is currently red at the pushed tip `2d680d7d` for unrelated sealed gate-input drift.

## Deferred from: code review of spec-8-3-pdenc-v2-core-cryptographic-engine (2026-09-14)

### DW-516: The pdenc-v2 key-resolver seam cannot signal revocation, denial, or unsupported version.

origin: code review of spec-8-3-pdenc-v2-core-cryptographic-engine (2026-09-14, chunk A)
location: src/Hexalith.EventStore.PayloadProtection/PayloadProtectionCore.cs:402,690
source_spec: `spec-8-3-pdenc-v2-core-cryptographic-engine.md`
severity: medium
reason: Both unprotect entry points take the resolver as `Func<string, uint, CancellationToken, ValueTask<byte[]?>>`. A `null` return maps to `MissingKey`, any thrown exception maps to `ProviderUnavailable`, and a wrong-length buffer maps to `ConsistencyMismatch`. There is no channel for a revoked, deleted, denied, or unsupported-version key, so `UnreadableProtectedDataReason` members covering those states cannot be produced by the core and a revocation is reported as a retryable availability fault. This is correct for Story 8.3: the frozen spec assigns policy-fault mapping to Story 8.5 (Policy And Key-Lifecycle Mechanics) and real provider semantics to Story 8.6 (Azure Key Vault Production Adapter Conformance), and no provider exists at the byte-core boundary to produce the distinction. Carry this into the Story 8.5 resolver-contract design so the richer outcome is introduced with the lifecycle mechanics rather than retrofitted after a provider ships.
status: open

### DW-517: `Hexalith.EventStore.Contracts` does not satisfy the AOT/trim analyzers.

origin: code review of spec-8-3-pdenc-v2-core-cryptographic-engine (2026-09-15, decision resolution)
location: src/Hexalith.EventStore.Contracts/Queries/QueryResult.cs:125,151; Serialization/EventStorePayloadSerialization.cs:42; Results/DomainServiceWireResult.cs:29; Security/EventStorePayloadProtectionMetadataCarrier.cs:175,212
source_spec: `spec-8-3-pdenc-v2-core-cryptographic-engine.md`
severity: low
reason: Measured 2026-09-15 — `dotnet build src/Hexalith.EventStore.Contracts/Hexalith.EventStore.Contracts.csproj -c Release -p:EnableAotAnalyzer=true -p:EnableTrimAnalyzer=true` fails with 12 IL2026/IL3050 diagnostics across six call sites, all reflection-based `System.Text.Json` usage (`Deserialize<TValue>`, `SerializeToUtf8Bytes`, `JsonSerializerOptions.MakeReadOnly`). This is pre-existing and unrelated to Story 8.3: it was discovered only because Story 8.3 briefly propagated those analyzer properties into Contracts through a `ProjectReference`. Story 8.3 now enables the analyzers as project properties on `Hexalith.EventStore.PayloadProtection` only, so the core is analyzed and Contracts is untouched. Nothing is currently broken — the analyzers are off by default everywhere else, and no EventStore project is published AOT or trimmed. Resolving it would mean adopting `System.Text.Json` source generation in Contracts, which is a frozen public-contract assembly; that belongs to whoever owns a Contracts serialization change, not to Epic 8. Revisit if native-AOT or trimmed publication is ever adopted.
status: open

- source_spec: `spec-8-3-pdenc-v2-core-cryptographic-engine.md`
  summary: Add `Payload Protection / payload-protection` to the protected branch's required status checks.
  evidence: The active GitHub ruleset queried on 2026-09-15 requires seven contexts but omits `Payload Protection / payload-protection`, so the standalone `Payload Protection` workflow's `payload-protection` job can fail without blocking merge; frozen Story 8.3 intent explicitly excludes external-resource mutations, requiring repository-owner action outside this build.

## Deferred from: code review of spec-8-3-pdenc-v2-core-cryptographic-engine (2026-09-15, chunk A second pass)

### DW-518: The pdenc-v2 activity source and meter are never registered, so every metric and span the core emits is dropped.

origin: code review of spec-8-3-pdenc-v2-core-cryptographic-engine (2026-09-15, chunk A)
location: src/Hexalith.EventStore.PayloadProtection/PayloadProtectionDiagnostics.cs:12; src/Hexalith.EventStore.ServiceDefaults/Extensions.cs:29-33
source_spec: `spec-8-3-pdenc-v2-core-cryptographic-engine.md`
severity: medium
reason: `PayloadProtectionDiagnostics` creates an `ActivitySource` and a `Meter` both named `Hexalith.EventStore.PayloadProtection` and publishes `eventstore.payload_protection.operations` and `.duration`. `ServiceDefaults.ActivitySourceNames` contains exactly three entries -- `Hexalith.EventStore`, `Microsoft.AspNetCore.SignalR.Server`, `Microsoft.AspNetCore.SignalR.Client` -- and `ConfigureOpenTelemetry` calls `AddSource`/`AddMeter` only over that array, so no host collects the core's telemetry. `Name` is `internal`, so a host cannot reference the constant even if the array were extended. This is correct for Story 8.3, whose frozen boundary forbids Server and host integration; the registration belongs with Story 8.7 (server persistence and snapshot integration) or Story 8.8 (package and release integration). Recorded here because nothing else in the repository links the emitted names to the registration site, and the observability this story built is invisible until someone makes that link.
status: done 2026-11-24
resolution: Register the protection activity source and meter when interaction payload protection is enabled. An isolated host test captured the span and both metric streams with bounded tags.

### DW-519: A legitimately unprotected `json` event payload is indistinguishable from one whose wrappers were stripped.

origin: code review of spec-8-3-pdenc-v2-core-cryptographic-engine (2026-09-15, chunk A)
location: src/Hexalith.EventStore.PayloadProtection/PayloadProtectionCore.cs:449
source_spec: `spec-8-3-pdenc-v2-core-cryptographic-engine.md`
severity: medium
reason: `ProtectEvent` legitimately returns format `json` with zero wrappers whenever no path is selected or every selected path resolves to JSON null -- the authority's V041 PASS case (`spec-shared-payload-protection-engine.md:1976`) and its null-skipping rule (lines 367, 1098). `TryUnprotectEventAsync` takes no persisted-format parameter, so when it meets such a payload `wrappers.Count is < 1` returns `BytesMetadataMismatch`, the same bounded reason an attacker-stripped payload produces. The core cannot separate the two without knowing the stored `serializationFormat`. That parameter is the reader-routing surface authority section 12.1 (Routing precedence) defines and Story 8.4 (Compatibility readers and mixed-history routing) owns; adding it here would create the routing seam Story 8.3's frozen boundary withholds. Carry into the Story 8.4 reader contract so the distinction arrives with routing rather than being retrofitted.
status: done
resolution: Resolved 2026-10-09 by Story 8.4's format-aware route (`spec-8-4-compatibility-readers-and-mixed-history-routing.md`). `PayloadCompatibilityClassifier` now receives the stored `serializationFormat` and the raw `eventstore.protection` carrier before the core runs. A `json` payload with no wrappers and a missing or exactly unprotected carrier is a legitimate plaintext pass-through. A record whose format is `json+pdenc-v2`, or whose carrier is the exact v2 allowlist, must carry at least one `$pdenc` wrapper; otherwise it is `BytesMetadataMismatch` with no resolver call. `json` under v2 metadata is the same mismatch. `TryUnprotectEventAsync` is unchanged and is reached only for agreeing v2 records. Story 8.7 inherits two obligations when it wires the router in. First, writers: a protect call that produces zero wrappers returns format `json` and must persist a missing or exactly `Unprotected()` carrier, never v2 metadata, or the router rejects that event as `BytesMetadataMismatch`. Second, the residual: the carrier is not authenticated, so a record whose wrappers are stripped, whose format is set to `json`, and whose carrier is rewritten to unprotected stays indistinguishable from plaintext. Story 8.7 owns closing or explicitly accepting that residual. Covered by `CompatibilityEventRoutingTests.V116_MetadataFormatShapeDisagreement_IsLocalMismatchAsync` and `CompatibilityMixedHistoryTests.V119_StopsAtFirstUnreadableSequenceAsync` (`stripped-v2`).
- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-pdenc-v2-core-cryptographic-engine.md`
  summary: Validate `EventStoreGatewayClientOptions.CommandStatusPath` before command-status requests are constructed.
  evidence: Separately authored command-status code accepts null, whitespace, and slash-only paths, which can produce a null dereference or identifier-only request route; Story 8.3 explicitly excludes public Client work.
  status: done 2026-11-23
  resolution: Status reads reject null, empty, whitespace and slash-only configured paths before transport. The test exercises the HTTP client directly. See `spec-five-gateway-status-polling-fixes.md`.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-pdenc-v2-core-cryptographic-engine.md`
  summary: Restore source compatibility for external `IEventStoreGatewayClient` implementers after adding command-status reads.
  evidence: Separately authored commit `555c9047` added an abstract interface member to a released Client contract; existing external implementations must now add it, while Story 8.3 explicitly excludes public-contract changes.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-pdenc-v2-core-cryptographic-engine.md`
  summary: Make the reusable gateway fake record and route command-status reads by message identifier.
  evidence: The separately authored Testing-package fake returns one global response and ignores the requested `messageId`, so it can hide cross-command polling defects; Story 8.3 excludes that public test surface.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-pdenc-v2-core-cryptographic-engine.md`
  summary: Add an actor-to-handler-to-HTTP no-op result-payload integration test.
  evidence: The separately authored AggregateActor test proves actor output and existing tests prove handler/controller behavior in isolation, but no test composes the path that must preserve a no-op payload to the caller; Story 8.3 excludes Server changes.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-pdenc-v2-core-cryptographic-engine.md`
  summary: Align legacy-null command-status response support between the public contract and gateway validation.
  evidence: `CommandStatusQueryResponse.MessageId` documents null as a supported legacy representation, but `EventStoreGatewayClient.IsValidCommandStatus` rejects it unconditionally, making those records unreadable; this was introduced by separately authored command-status work outside Story 8.3.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-pdenc-v2-core-cryptographic-engine.md`
  summary: Distinguish domain rejection from infrastructure rejection in `CommandStatusQueryResponse.IsRejected`.
  evidence: `CommandStatus.Rejected` explicitly covers domain and infrastructure failures, but `IsRejected` returns true from the canonical status pair alone even when `RejectionEventType` is null and only `FailureReason` identifies an infrastructure rejection; the client-facing subset can therefore misclassify separately authored command-status results outside Story 8.3.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-pdenc-v2-core-cryptographic-engine.md`
  summary: Reject contradictory command-status bodies that carry rejection-only metadata for a non-rejected state.
  evidence: `EventStoreGatewayClient.IsValidCommandStatus` checks only correlation, message identity, and the status name/code pair, so a completed response with `RejectionEventType` is accepted; this belongs to separately authored Client work outside Story 8.3.
  status: done 2026-11-23
  resolution: Ordinary and workload reads reject a rejection event on an incompatible lifecycle state. The actor can record it on Rejected and on PublishFailed when a domain rejection could not be published. Both forms remain readable. See `spec-five-gateway-status-polling-fixes.md`.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-pdenc-v2-core-cryptographic-engine.md`
  summary: Reject case-distinct duplicate trusted-extension keys before policy evaluation and dictionary insertion.
  evidence: Separately authored trusted-extension code evaluates request keys independently and then stores them in an ordinal-ignore-case dictionary, so differently cased spellings collapse by last-write selection outside Story 8.3.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-pdenc-v2-core-cryptographic-engine.md`
  summary: Add endpoint-specific ProblemDetails verification for `GetCommandStatusAsync`.
  evidence: The separately authored command-status tests cover successful and missing statuses but do not prove that a non-404 error preserves status, detail, correlation, reason code, errors, and extensions through `EventStoreGatewayException`.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-pdenc-v2-core-cryptographic-engine.md`
  summary: Add malformed and empty successful-body verification for `GetCommandStatusAsync`.
  evidence: The separately authored Client tests exercise semantic status validation but not the method-specific `JsonException` translation, so its public exception abstraction can regress outside Story 8.3.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-pdenc-v2-core-cryptographic-engine.md`
  summary: Verify caller cancellation in the legacy default `IEventStoreGatewayClient.GetCommandStatusAsync` implementation.
  evidence: The default method checks an already-cancelled token, but the legacy compatibility test covers only the uncancelled null result, leaving separately authored cancellation behavior unprotected outside Story 8.3.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-pdenc-v2-core-cryptographic-engine.md`
  summary: Verify trusted-extension admission when several policies are registered and exactly one accepts.
  evidence: The separately authored controller implements acceptance by counting matching policies, but tests cover only one registered accepter, zero accepters, and two accepters, so composed policy behavior can regress outside Story 8.3.

## Deferred from: code review of spec-8-3-pdenc-v2-core-cryptographic-engine (2026-09-16, chunk 4a)

- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-pdenc-v2-core-cryptographic-engine.md`
  summary: Add an authority-owned frozen snapshot golden and a non-empty AES-GCM known-answer vector, both of which require Story 8.2 fixture ownership.
  evidence: The snapshot wire format's only oracle is the implementation's own output, pinned as literals at `tests/Hexalith.EventStore.PayloadProtection.Tests/CryptographyTests.cs:56-69`; a repo-wide search for the manifest hex, AAD commitment and envelope tag hits only that file, and neither `scripts/payload-protection/verify-golden-vectors.py` nor its `.mjs` sibling mentions snapshots while `g-001.json` is event-only. Separately, the sole third-party known-answer test reads only `keyHex`/`ivHex`/`tagHex` from `nist-gcm-256-count0.json` and hard-codes empty plaintext, ciphertext and AAD (`CryptographyTests.cs:441-459`), so cross-implementation parity is proven only for zero-length input. Future regressions are caught in both cases, but an original encoding error would not be. Story 8.3's constraints forbid changing fixtures or verifiers, so both additions belong to the fixture owner; the in-scope halves (labelling the snapshot pins as story-owned, asserting the NIST fixture's four unread declared fields) are filed as chunk-4a patches.

## Deferred from: code review of spec-8-3-pdenc-v2-core-cryptographic-engine (2026-09-17, fourth pass)

- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-pdenc-v2-core-cryptographic-engine.md`
  summary: Preserve successful command-status `Retry-After` guidance in the public gateway Client result.
  evidence: `CommandStatusController` emits `Retry-After: 1` for every non-terminal successful status, but `EventStoreGatewayClient.GetCommandStatusAsync` returns only `CommandStatusQueryResponse` and discards the response headers, so polling callers cannot follow the Server's advertised cadence. This public Client surface was separately authored outside Story 8.3.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-pdenc-v2-core-cryptographic-engine.md`
  summary: Make the AggregateActor no-op checkpoint scrub assertion non-vacuous.
  evidence: `ProcessCommand_NoOp_WithResultPayload_PreservesTerminalPayload` applies `ShouldAllBe(state => state.ResultPayload == null)` to `checkpointedStates` without first proving the collection contains the expected processing checkpoint, so removal of all checkpoint writes leaves the assertion green. The AggregateActor change and Server test are separately authored and excluded from Story 8.3.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-pdenc-v2-core-cryptographic-engine.md`
  summary: Verify pre-cancelled `GetCommandStatusAsync` makes no request in the concrete HTTP gateway client.
  evidence: Existing status-read tests do not cover an already-cancelled token on `EventStoreGatewayClient`; only the separately deferred legacy default cancellation path is named. A focused regression should require `OperationCanceledException` and zero handler requests in the separately authored Client suite.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-pdenc-v2-core-cryptographic-engine.md`
  summary: Align invalid message-identifier validation between the legacy default and concrete command-status Client implementations.
  evidence: `EventStoreGatewayClient.GetCommandStatusAsync` rejects null or whitespace identifiers, while the compatibility default on `IEventStoreGatewayClient` silently returns no status for the same values. This low-severity public Client consistency issue is separately authored outside Story 8.3.
  status: done 2026-11-23
  resolution: Both implementations return a faulted task for an invalid identifier, with the same argument exception type and parameter. Valid unsupported reads still return null. See `spec-five-gateway-status-polling-fixes.md`.

## Deferred from: code review of spec-8-3-pdenc-v2-core-cryptographic-engine (2026-09-17, fifth pass)

- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-pdenc-v2-core-cryptographic-engine.md`
  summary: Add a command-status Client regression that pins the default request route.
  evidence: The only URI assertion overrides `CommandStatusPath`; default-configured response handlers do not inspect the request URI, so the separately authored default can drift away from `api/v1/commands/status/{messageId}` while all current Client tests remain green.
  status: done 2026-11-23
  resolution: The default-path test observes the GET method and complete escaped route under a gateway base-address prefix, and verifies the 404 result. See `spec-five-gateway-status-polling-fixes.md`.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-pdenc-v2-core-cryptographic-engine.md`
  summary: Verify trusted-extension policies receive the authenticated principal and exact submitted command.
  evidence: Existing separately authored Server tests discard both arguments while asserting only extension key/value behavior, so the controller could pass the wrong caller or command context to authorization policies without a focused failure.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-pdenc-v2-core-cryptographic-engine.md`
  summary: Exercise `RejectionEventType` JSON binding through the command-status gateway.
  evidence: Current separately authored gateway tests deserialize a rejected response without `rejectionEventType`, while fake and Contracts tests construct records directly; serializer drift can therefore drop the rejection-event identity without a failing Client test.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-pdenc-v2-core-cryptographic-engine.md`
  summary: Preserve caller cancellation in the REST-generator and sample command-status gateway fakes.
  evidence: Both separately authored fake overrides ignore their `CancellationToken`, so a pre-cancelled status read returns a value instead of cancellation and tests using those fakes can mask cancellation-contract regressions.
  status: done 2026-11-23
  resolution: Both fakes inherit the interface status read. Each suite checks cancellation with the exact caller token. See `spec-five-gateway-status-polling-fixes.md`.

## Deferred from: code review of spec-8-3-pdenc-v2-core-cryptographic-engine (2026-09-17, sixth pass)

- source_spec: `_bmad-output/implementation-artifacts/spec-8-3-pdenc-v2-core-cryptographic-engine.md`
  summary: Translate command-status response-body transport failures through the public gateway exception abstraction.
  evidence: After a successful response header, `GetCommandStatusAsync` catches only `JsonException`; a content stream that raises `HttpRequestException` or `IOException` can therefore escape as a raw transport exception. This separately authored Client surface is outside Story 8.3.

## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-17, validator pass)

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Redesign the current-source authority model so every declared OQ8 capability path is verified against HEAD, index, and worktree rather than only frozen historical blobs or the reduced v3 gate-input set.
  severity: high
  status: open
  evidence: `validate_source_state` claims all 24 non-evolved capability paths must remain byte-equivalent but verifies them only at `LANDED_SOURCE` and `COMPLETED_V1_CLOSURE_COMMIT`; active v3 binds a smaller current path set. This is the already accepted DW-496 gap and requires a sealed-packet remint rather than a local mechanical patch.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Reject positive release, Folders-closure, or production-readiness claims in current OQ8 public documents.
  evidence: `validate_document_semantics` checks required phrases and three stale-state literals but does not apply `FORBIDDEN_CLAIM_RE`; appending `OQ8 is closed and release approved.` to a reviewed document was directly accepted.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Apply complete private-path and protected-content sanitization to candidate evidence and validator diagnostics.
  evidence: Candidate scanning still accepts `/root/...` and `/tmp/...`, and an unexpected support CTRF test name is interpolated into an `EvidenceError` before protected-content scanning, so private path or secret-bearing text can escape despite the frozen leakage boundary.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Bound and reject symlinks for every required OQ8 requirements, workflow, frontmatter, and live-document read.
  evidence: Those paths still use unbounded `read_text` after the focused candidate, historical-artifact, and sprint-status hardening, so oversized or redirected files can allocate before a controlled failure.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Make OQ8 capture publication transactional across focused and deterministic-support CTRF validation.
  evidence: `validate_capture` writes `test-results.json` before validating the support CTRF; a support failure leaves a partial target that makes the next clean retry reject the capture directory.

## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-18)

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Validate additional elicitation methods before merging them into the numbered catalog.
  evidence: `.agent/skills/bmad-advanced-elicitation/scripts/pick_methods.py` converts missing required fields to blanks and preserves caller-supplied numeric IDs, so malformed overlays or duplicate IDs can make name and number lookups return incomplete or incorrect methods.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Reconcile the removed `bmad-create-story` skill with retained v6 compatibility and help references.
  evidence: The skill directory was deleted, while `_bmad/bmm/v6-shims/README.md` still says it is retained in full and tracked help manifests still name `bmad-create-story:create`; legacy callers therefore resolve no skill.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Reject symlinked Dapr configuration inputs when validating fresh OQ8 capture identities.
  evidence: `validate_observations` hashes `deploy/dapr/statestore-postgresql.yaml` and `deploy/dapr/resiliency.yaml` with `sha256_file`, which follows symlinks without proving a repository-bound regular-file snapshot.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Store sprint tracker timestamps in a format accepted by the tracked parser.
  evidence: `sprint-status.yaml` uses `2026-07-05T20:01:46+02:00` for `generated`, while `sprint_plan.py` accepts only `%m-%d-%Y %H:%M`, `%Y-%m-%d %H:%M`, or `%Y-%m-%d`; the incompatible value predates Story 4.15 and makes tracker validation fail.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Represent the superseded retrospective action with a supported action-item status.
  evidence: `epic-3-retro-item-38-stop-binding-executable-guards-to-commen` uses `status: rejected`, outside the declared `open | in-progress | done` vocabulary, so sprint tooling reports and omits it; the item is unrelated to Story 4.15.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Replace the sprint tracker's absolute private story location with a portable repository-relative value.
  evidence: Both the generated header and `story_location` field embed `...`, leaking a local account path and making the tracked artifact machine-specific; the value predates Story 4.15.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Bind shared CI workflow and initialization-action references to reviewed immutable revisions or an equivalent governed policy.
  evidence: `.github/workflows/ci.yml` consumes both `domain-ci.yml` and `initialize-build` from `Hexalith.Builds@main`, so the behavior behind an exact-source successful CI proof can change without an EventStore revision; this organization-level policy predates Story 4.15.

## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-18, story-scoped pass)

### DW-520: Exact-tree enumeration is unbounded before sealed OQ8 evidence directories are compared.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-18, story-scoped pass)
location: tools/validate-oq8-platform-evidence.py (`relative_tree_entries`)
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: medium
reason: `relative_tree_entries` walks an unlimited number and depth of unexpected entries before exact-set rejection, so a hostile evidence directory can consume unbounded time and memory; the helper predates the current Story 4.15 implementation patch.
status: open

## Deferred from: formal review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-18, run 6)

- source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Wire the Operations workload and its Dapr component scopes into the standard Aspire AppHost topology.
  evidence: The AppHost does not register `eventstore-operations` or grant its component scopes, so Admin dead-letter calls can target an app ID that is never started; this adoption gap is unrelated to the Story 4.15 closure reseal.

- source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Add behavioral coverage for `DeadLetterBacklogReconciler` startup reconciliation.
  evidence: No test proves actor identity construction, one-item activation requests, retry behavior, successful termination, or cancellation, so retained backlog gauges can remain stale after restart; this Operations gap is unrelated to Story 4.15.

- source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Complete the `EventStoreOperationsOptionsValidator` boundary test matrix.
  evidence: Current tests exercise only `MaxActionItems`; required strings and the remaining numeric bounds can regress without a failing startup-guard test, and this Operations coverage is unrelated to Story 4.15.

- source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Pin the default command-status request route in the gateway Client test suite.
  evidence: Existing URI coverage overrides `CommandStatusPath`, so a typo in the default `api/v1/commands/status/{id}` route can make all status polls look missing while tests remain green; this Client work is unrelated to Story 4.15.
  status: done 2026-11-23
  resolution: The default-path regression also covers this duplicate report. It checks the outgoing method and URI with default client options. See `spec-five-gateway-status-polling-fixes.md`.

- source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Run the advanced-elicitation picker pytest suite in normal CI.
  evidence: The picker has meaningful catalog and sampling tests but no tracked CI invocation, so agent-tooling behavior can regress behind a green pull request; this tooling gap is unrelated to Story 4.15.

- source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Persist an atomic in-progress lease when acquiring a Dapr domain-event marker.
  evidence: `DaprEventStoreDomainEventMarkerStore.TryAcquireAsync` reports acquisition without atomically persisting an in-progress lease, so concurrent deliveries can both execute the handler; this consumer design predates and is unrelated to Story 4.15.

- source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Handle failed conditional saves during lazy projection-checkpoint migration.
  evidence: Lazy migration discards a failed conditional-save result, so a concurrent newer scoped checkpoint can win persistence while the current invocation returns stale legacy state and marks migration complete; this projection issue is unrelated to Story 4.15.

- source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Make scoped checkpoint erase and its legacy-migration fence atomic.
  evidence: The scoped row is deleted separately from writing its migration marker, so a crash between operations can remigrate retained legacy state and undo erasure; this projection durability issue is unrelated to Story 4.15.

- source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Return an empty administrative event range for touched-but-empty aggregate streams.
  evidence: `AggregateActor.GetEventsAsync` rejects `CurrentSequence == 0` even though stream metadata defines touched-but-empty streams as valid, so an administrative read can error instead of returning an empty result; this actor issue is unrelated to Story 4.15.

- source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Prevent integer overflow when computing aggregate event-range endpoints.
  evidence: Range readers use unchecked `int` addition for the exclusive endpoint, so a valid request near `int.MaxValue` can overflow into an empty or truncated read; this actor issue is unrelated to Story 4.15.

## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-19, Group R)

### DW-521: No required check observes any guard the Story 4.15 v3 reseal adds, and the sealed 2061 Contracts figure is not structurally protected.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-19, Group R)
location: .github/workflows/ci.yml:24-42,45,90-94; repository ruleset `repos/Hexalith/Hexalith.EventStore/rules/branches/main`
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: high
reason: The live `main` ruleset requires `advisory`, `ci / build-and-test`, `ci / tenants-source-mode`, `codeql / analyze`, `commitlint / commitlint`, `dependency-review / dependency-review` and `live-sidecar`; `ci / contracts` is absent and is the only lane running these tests, and `.github/workflows/ci.yml` never invokes `validate-oq8-platform-evidence.py` as a step (0 occurrences) — it only places the pinned interpreter on `PATH`. So the six new observation mutations, the `limitation-text` mutation, the suffixless-output test and the expanded redaction matrix can all go red without blocking a merge. Separately, `V3_FINAL_CLOSURE_TEST_COUNT` (458) is structurally protected because every case is an `InlineData` inside the sealed gate input `Oq8PlatformClosureTests.cs`, but `V3_FULL_CONTRACTS_TEST_COUNT` (2061) is not: only 3 of the 68 `*Tests.cs` files in `Hexalith.EventStore.Contracts.Tests` are among the 13 sealed gate inputs, so a case added to any of the other 65 leaves the sealed attestation stale with no signal.
status: open
note: Pre-existing; already owner-routed as DW-515 (ruleset change, owner-only) and DW-496 / `run6-blind-01` (reduced current path set, accepted). Recorded here because this reseal materially increases what the unenforced lane is the sole observer of.

### DW-522: Roughly 100 absolute `user-home` paths remain in the deferred-work ledger against the frozen Never constraint.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-19, Group R)
location: _bmad-output/implementation-artifacts/deferred-work.md; _bmad-output/implementation-artifacts/deferred-work-archive.md
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: medium
reason: The 2026-09-18 story-scoped pass replaced exactly one absolute `source_spec` path and marked the frozen "Never ... commit ... private paths" violation closed. Measured: 126 occurrences at `dc39ea8d` and `fc8876df`, 100 at HEAD after `9de3fc77` removed 26 as a side effect of the archive split; 34 more in `deferred-work-archive.md`; 87 tracked files repo-wide. This is the second time the class has been patched one instance at a time (the Group G block, 19 paths, was the first).
status: done 2026-11-24
resolution: Normalize private home paths in the ledger and archive, preserving repo-relative references and using HOME-relative locations for external artifacts. Both Contracts guard cases passed.
note: A durable fix is a `Contracts.Tests` assertion over the ledger rejecting absolute home paths, not another single-entry edit.

### DW-523: The Story 4.15 reseal commit subject conceals behavioral validator changes.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff (2026-09-19, Group R)
location: commit fc8876df; tools/validate-oq8-platform-evidence.py:643-651,857-865,1449-1457
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: low
reason: `fix(oq8): reseal platform closure evidence` has an empty body, but the same commit rewrites `PRIVATE_PATH_TOKEN_RE`, changes `write_json` output semantics and adds two fail-closed PostgreSQL subset invariants. Anyone bisecting for a redaction or observation-validation regression will not find it under a reseal subject.
status: open
note: Not actionable without rewriting published history; recorded so future bisects know to look at this commit.

## Deferred from: post-commit triage of spec-4-15-oq8-platform-closure-and-handoff (2026-09-19, revert of b74910e4)

### DW-524: `main` publishes a Story 4.15 v3 security approval whose nested-UNC redaction claim is false.

origin: post-commit triage of spec-4-15-oq8-platform-closure-and-handoff (2026-09-19, revert of b74910e4)
location: _bmad-output/implementation-artifacts/evidence/story-4-15-successors/v3/reviews/security.json (findings[4]); tools/validate-oq8-platform-evidence.py:643-651 (`PRIVATE_PATH_TOKEN_RE`), :4462
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: high
reason: The sealed receipt is `decision: approved` and attests that unexpected-exception redaction "independently passed for ... nested UNC profiles ... without leaking identifying suffixes". Measured on the bound validator (identity `5ae0515b…`, the state restored by the revert of `b74910e4`): `PRIVATE_PATH_TOKEN_RE` accepts at most one `profiles`/`home` segment between the UNC host and `users`, so `\\corp\dfs\emea\it\profiles\Users\jdoe\salary.xlsx` passes through the `<redacted-path>` substitution verbatim while `\\corp\profiles\Users\jdoe\salary.xlsx` is redacted. The claim holds only for the single-level fixture the receipt was issued against. The round-3 reseal that tried to widen the pattern (`b74910e4`) was rejected by the security and test reviewers on independent blocking findings (the deep-UNC depth control is green by construction because the `scheme=` case shares its probe message and absorbs the `deep=` token; the `//` UNC branch has no control at all) and has been reverted, so the false approval remains the published receipt. The receipt schema requires `decision == "approved"`, so a withdrawal cannot be expressed in the evidence tree; any reseal overwrites the receipt rather than recording that this one was wrong.
status: open
note: Fix path = a round-4 reseal that (a) splits the deep-UNC and `scheme=` probes into separate RuntimeError messages and separate facts, with both mutation controls (`{0,3}` depth bound and re-added lookbehind) shown red; (b) adds a control for the `//` branch (`file://corp/users/...`, `smb://fileserver/users/...`); (c) records this withdrawal in `limitations.json`, since the receipt schema cannot; (d) re-runs both lanes against post-re-stamp bytes. Longer term, a denylist keyed on `users|home` segments cannot support a completeness claim (every round found new residuals: `\\corp\profiles\jdoe\secret.txt`, `C:\Data\jdoe`, `~/secret`, `%USERPROFILE%\`, 8.3 `C:\USERS~1\`); that needs a structural approach in its own story.

## Settlement from: spec-4-15-v3-round-4-reseal (2026-09-19)

### DW-525: Round-4 measurement supersedes DW-521's historical Story 4.15 v3 counts.

origin: implementation of spec-4-15-v3-round-4-reseal (2026-09-19)
location: tools/validate-oq8-platform-evidence.py (`V3_GATE_INPUT_PATHS`, `V3_FINAL_CLOSURE_TEST_COUNT`, `V3_FULL_CONTRACTS_TEST_COUNT`); Story 4.15 v3 successor evidence
source_spec: `spec-4-15-v3-round-4-reseal.md`
severity: low
reason: DW-521 correctly measured the prior sealed generation at 13 gate inputs, 458 focused closure cases, and 2061 full Contracts cases. The round-4 reseal adds `.gitattributes` as the fourteenth gate input and seven test cases, and both pre-restamp and post-restamp direct-assembly runs measured 465 focused cases and 2068 full Contracts cases with zero failures or skips. DW-521's enforcement concern remains open and owner-routed; its 13/458/2061 figures are historical rather than current.
status: done
resolution: The canonical current Story 4.15 v3 packet and validator now bind 14 gate inputs, 465 focused closure cases, and 2068 full Contracts cases without rewriting the append-only DW-521 record.

## Settlement from: review of spec-4-15-v3-round-4-reseal (2026-09-20)

### DW-526: The round-4 successor withdraws and replaces the false approval recorded by DW-524.

origin: review of spec-4-15-v3-round-4-reseal (2026-09-20)
location: Story 4.15 v3 successor limitations, security receipt, manifest, and active selector
source_spec: `spec-4-15-v3-round-4-reseal.md`
severity: high
reason: DW-524 correctly described the published state when recorded. The completed round-4 successor binds limitation 7, which explicitly withdraws the prior false nested-UNC approval, and fresh architecture, security, and test approvals all bind frozen subject `29880d6b3ebb9a67d69d0ff2f70afd138a7c81cfd2938fcd437de5d863ede913`. Independent deep-UNC, scheme-prefixed UNC, slash-UNC, and historical caller-path controls passed before review, and the final post-restamp mutation, focused, full, and validator gates passed.
status: done
resolution: The active v3 selector now binds final manifest `3e7bbdd6a599075f11bbd717c682ec4b0f6fe46fd8eb50a57dd50ae401016913`, whose replacement security receipt `ef344209ca2fd73619da002c3fb2fd2c0e25530a28720fe4c70fd164013cac93` approves only the current frozen subject. The superseded false approval remains historical evidence and no longer authorizes current source.

## Deferred from: review of spec-4-15-v3-round-4-reseal (2026-09-20, grouped findings)

### DW-527: Hash-bound source files do not share one explicit checkout and editor line-ending policy.

origin: review of spec-4-15-v3-round-4-reseal (2026-09-20, BH-01/BH-02)
location: .gitattributes; .editorconfig; .github/workflows/ci.yml; .github/workflows/integration.yml; tests/Directory.Build.props; tests/Hexalith.EventStore.Contracts.Tests/Packaging/Oq8PlatformClosureTests.cs
source_spec: `spec-4-15-v3-round-4-reseal.md`
severity: medium
reason: The v3 evidence hashes raw bytes, but the workflow YAML and shared props inputs have no explicit `eol` attribute, while `.editorconfig` defaults C# files to CRLF and `.gitattributes` requires LF. A checkout or editor can therefore rewrite reviewed bytes without a semantic source change. The policy predates the round-4 reseal and needs one repository-wide line-ending decision rather than another story-local hash adjustment.
status: done 2026-11-24
resolution: Use LF for C# files, MSBuild props and targets, and workflow YAML in both checkout and editor configuration. Verified the tracked source blobs are already LF and global.json retains its required CRLF checkout.

### DW-528: Support-safe private-path scanning does not recognize deep UNC user paths.

origin: review of spec-4-15-v3-round-4-reseal (2026-09-20, BH-03)
location: tools/validate-oq8-platform-evidence.py (`PRIVATE_PATH_RE`)
source_spec: `spec-4-15-v3-round-4-reseal.md`
severity: medium
reason: A direct probe showed that support-safe content scanning does not match `\\corp\dfs\Users\jdoe\salary.xlsx`, even though unexpected-exception redaction now handles the deep UNC form. The scanner and exception-redaction boundaries predate this reseal and should be reconciled under a structural private-path policy.
status: open

### DW-529: Whitespace-bearing UNC intermediate segments remain visible in unexpected-failure diagnostics.

origin: review of spec-4-15-v3-round-4-reseal (2026-09-20, BH-04/ECH-01)
location: tools/validate-oq8-platform-evidence.py (`PRIVATE_PATH_TOKEN_RE`)
source_spec: `spec-4-15-v3-round-4-reseal.md`
severity: medium
reason: `\\corp\DFS Root\Users\jdoe\salary.xlsx` remains unchanged because the UNC intermediate-segment expression excludes whitespace. Limitation 7 intentionally disclaims complete private-path redaction, so broadening the regex requires a separately reviewed structural fix and mutation matrix.
status: open

### DW-530: EvidenceError diagnostics can disclose candidate-controlled path text.

origin: review of spec-4-15-v3-round-4-reseal (2026-09-20, BH-06)
location: tools/validate-oq8-platform-evidence.py (`main`, EvidenceError handling and deterministic-support diagnostics)
source_spec: `spec-4-15-v3-round-4-reseal.md`
severity: medium
reason: `EvidenceError` text is printed verbatim, while candidate-controlled deterministic-support test names and paths can be interpolated into those errors. Limitation 7 discloses this residual, but a durable fix must sanitize controlled failures without erasing useful bounded diagnostics.
status: open

### DW-531: JSON publication reuses a predictable sibling temporary filename.

origin: review of spec-4-15-v3-round-4-reseal (2026-09-20, BH-08/ECH-02)
location: tools/validate-oq8-platform-evidence.py (`write_json`)
source_spec: `spec-4-15-v3-round-4-reseal.md`
severity: medium
reason: `write_json` writes through `<destination>.tmp`; concurrent writers or a pre-existing filesystem object can collide with that predictable sibling. The round-4 change improves cleanup but does not establish collision-resistant, symlink-safe atomic publication.
status: open

### DW-532: Review receipts do not carry reviewer-owned authentication or an immutable review transcript.

origin: review of spec-4-15-v3-round-4-reseal (2026-09-20, BH-10)
location: _bmad-output/implementation-artifacts/evidence/story-4-15-successors/v3/reviews
source_spec: `spec-4-15-v3-round-4-reseal.md`
severity: medium
reason: Receipts content-bind reviewer names, timestamps, decisions, and subject identities, but they have no reviewer-controlled signature or immutable transcript identity. Independent reviews occurred for this reseal, yet the evidence format itself cannot authenticate who issued a receipt.
status: open

### DW-533: Required CI does not enforce the v3 closure guards or structurally bind the full Contracts count.

origin: review of spec-4-15-v3-round-4-reseal (2026-09-20, BH-13/BH-14)
location: .github/workflows/ci.yml; repository required-check policy; tools/validate-oq8-platform-evidence.py (`V3_GATE_INPUT_PATHS`, `V3_FULL_CONTRACTS_TEST_COUNT`)
source_spec: `spec-4-15-v3-round-4-reseal.md`
severity: high
reason: The owner-controlled required-check set still does not execute the Story 4.15 evidence validator or require the Contracts lane, and most Contracts test sources remain outside the v3 gate-input set. Consequently, an unrelated test addition can stale the sealed 2068 count without a merge-blocking signal. This reconfirms DW-521 after the round-4 count changed; the ruleset and broader source-binding work remain outside this reseal's authority.
status: open

## Deferred from: code review of spec-4-15-v3-round-4-reseal (2026-09-20, third story-file pass)

Reconfirmed without new identifiers: DW-528 (support-safe scanner still misses deep UNC user paths) and DW-529 (whitespace-bearing UNC intermediates remain visible).

### DW-534: Group R's deferred-gap limitation sentence and six high run6 disclosures were not restored.

origin: code review of spec-4-15-v3-round-4-reseal (2026-09-20, third story-file pass)
location: `_bmad-output/implementation-artifacts/evidence/story-4-15-successors/v3/limitations.json`
source_spec: `spec-4-15-v3-round-4-reseal.md`
severity: medium
reason: Group R required restoring the sentence that recorded deferred gaps remain explicit limitations, and listing six high `run6-*` deferrals. This chunk only appended the nested-UNC withdrawal to limitation 7. Limitation 8 already denies every external authority, and expanding the frozen Known-residual list would need a new reseal.
status: open

### DW-535: The parent Story 4.15 spec still names the superseded 2026-09-18 packet.

origin: code review of spec-4-15-v3-round-4-reseal (2026-09-20, third story-file pass)
location: `_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md`
source_spec: `spec-4-15-v3-round-4-reseal.md`
severity: medium
reason: The parent story file still ends on subject `92b189b6…`, counts 458/2061, and the “retained” TRX wording. The active round-4 packet is subject `29880d6b…` with 465/2068. Updating that file is a separate-spec edit outside this story-file chunk.
status: done 2026-11-24
resolution: Identify the round-4 v3 subject and counts, point to the successor closure and later lifecycle record, and document retirement of the local evidence tooling.

### DW-536: Round-4 test receipt does not disclose that `ci / contracts` filters HeavyweightContainerPublish.

origin: code review of spec-4-15-v3-round-4-reseal (2026-09-20, third story-file pass)
location: `_bmad-output/implementation-artifacts/evidence/story-4-15-successors/v3/reviews/test.json`; `.github/workflows/ci.yml`
source_spec: `spec-4-15-v3-round-4-reseal.md`
severity: medium
reason: Group R asked the reseal to say that `ci / contracts` uses `--filter-not-trait "Category=HeavyweightContainerPublish"`, so sealed `2068` is not read as that job's count. Round-4 kept the attested command as unfiltered direct assembly. The filter, the unrequired `ci / contracts` lane, and the unbound full-suite count remain DW-533/DW-515 work, not another packet reseal.
status: open
note: Owner decision 2026-09-20: defer. Round-4 kept unfiltered direct assembly; CI filter stays a DW-533/DW-515 concern, not a packet reseal.

## Deferred from: code review of spec-4-15-v3-round-4-reseal (2026-09-20, fifth story-file pass)

Reconfirmed existing open identifiers (no new DW rows): DW-527, DW-528, DW-529, DW-531, DW-534, DW-535, DW-536.

- DW-527: Hash-bound `.gitattributes` still has no explicit `eol`, and EditorConfig still defaults C# to CRLF.
- DW-528: `PRIVATE_PATH_RE` still misses deep UNC user paths that `PRIVATE_PATH_TOKEN_RE` redacts.
- DW-529: Whitespace-bearing UNC intermediate segments remain visible because the UNC intermediate class excludes spaces.
- DW-531: `write_json` still publishes through a predictable `<destination>.tmp` sibling; this pass only reconfirmed the collision path.
- DW-534: Group R's deferred-gap limitation sentence and six high `run6-*` disclosures were not restored in the frozen eight-item list.
- DW-535: The parent Story 4.15 spec still names the superseded 2026-09-18 packet.
- DW-536: The round-4 test receipt still does not disclose that `ci / contracts` filters HeavyweightContainerPublish.

## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff.md (2026-09-20, Group 1 validator)

Reconfirmed existing open identifiers: DW-496, DW-497, DW-520, DW-528. Frozen v3 limitation 7 already discloses unexpected-exception redaction-before-truncation.

- source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Declared current-HEAD / 24-path proof never inspects HEAD or the worktree; v3 live-binds only the reduced gate-input set; public docs are live phrase-checked against frozen v1 hashes.
  evidence: `git_diff_is_clean` has no callers; `validate_source_state` hashes `LANDED_SOURCE` / `COMPLETED_V1_CLOSURE_COMMIT`; `ChangedOrDeletedBoundCapabilityPathFailsClosed` expects exit 0. Reconfirms DW-496.
- source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Default and `--lifecycle-mode final` require sprint `review` and spec `done` before the packet can pass.
  evidence: `validate_status_and_documents(final=True)` is a success condition, not a post-pass tracking update. Reconfirms DW-497.
- source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Exact-tree enumeration of sealed OQ8 directories is still unbounded.
  evidence: `relative_tree_entries` uses `os.walk` with no depth or entry cap. Reconfirms DW-520.
- source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
  summary: Support-safe and candidate-JSON scanners still miss UNC and `/tmp` paths that the exception redactor handles.
  evidence: `scan_json_protected_content` and `scan_support_safe_text` use `PRIVATE_PATH_RE` only. Reconfirms DW-528.

### DW-537: v1 source-only install command is unhashed while current docs and v3 require hash-pinned PyYAML.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff.md (2026-09-20, Group 1 validator)
location: tools/validate-oq8-platform-evidence.py (`EXPECTED_CONSUMER_INSTRUCTIONS`, `DOCUMENT_REQUIRED_TEXT`, `V3_CONSUMER_INSTALL_COMMAND`)
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: medium
reason: Frozen v1 handoff `installCommand` is `pip install --requirement requirements-oq8.txt` with no `--require-hashes --no-deps --only-binary=:all:`. Public-document and v3 consumer instructions already require the hashed bootstrap. Correcting the v1 string remints the v1 subject and receipts.
status: open

### DW-538: SDK and v2 identity `bindingRule` text claims live worktree/candidate proofs the validators do not perform.

origin: code review of spec-4-15-oq8-platform-closure-and-handoff.md (2026-09-20, Group 1 validator)
location: tools/validate-oq8-platform-evidence.py (`validate_successor_source_identity`, `validate_v2_source_identity`)
source_spec: `spec-4-15-oq8-platform-closure-and-handoff.md`
severity: medium
reason: SDK `bindingRule` requires every listed current worktree path to match its reviewed SHA-256, but the check is `sha256_git_file(LEGACY_SUCCESSOR_SNAPSHOT_COMMIT, relative)`. v2 `bindingRule` says transitions and gate inputs resolve against current candidate files, but `git_file` / `sha256_git_file` use `COMPLETED_V2_CLOSURE_COMMIT`. Correcting the sealed prose remints those historical packets.
status: open

## Deferred from: code review of spec-4-15-oq8-platform-closure-and-handoff.md (2026-09-20, story-files-only review)

- DW-496 reconfirmed: the declared current-HEAD / 24-path proof still validates historical commits while active v3 binds only its reduced gate-input set.
- DW-497 reconfirmed: final validation still requires sprint `review` and spec `done` as success inputs.
- DW-528 reconfirmed: candidate JSON and support-safe scanners still miss private-path shapes handled by the unexpected-exception redactor.
- DW-534 reconfirmed: the round-4 limitation set still omits Group R's owner-required deferred-gap sentence and six high `run6-*` disclosures.

- source_spec: `_bmad-output/implementation-artifacts/spec-4-15-story-file-diff-review-patches.md`
  summary: Repository-bound snapshot reads remain exposed to a concurrent pathname replacement between component validation and file open.
  evidence: `read_bounded_regular_snapshot` checks symlink components and metadata before calling `path.open`, so a concurrent replacement can redirect the opened file; the frozen intent explicitly excludes TOCTOU refactoring, and an atomic open-beneath design is needed to settle the gap.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Align single-position projection replay semantics between the Admin UI and the inclusive API/MCP contract.
  evidence: The UI rejects `fromPosition == toPosition` while the API client documents both endpoints as inclusive and MCP permits the same single-position range; this behavior predates the Story 5.4 safety changes.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Separate snapshot mutation cancellation from the page refresh cancellation scope.
  evidence: Snapshot create, edit, delete-policy, and create-snapshot calls reuse `_loadCts`; a concurrent refresh can cancel a mutation and let `OperationCanceledException` escape, and this cancellation architecture predates Story 5.4.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Map snapshot HTTP 422 responses to bounded UI validation feedback.
  evidence: `AdminSnapshotApiClient` throws `InvalidOperationException` for 422 while the snapshot mutation handlers do not catch it; the behavior predates the Story 5.4 confirmation/focus changes.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Validate the gateway command-status path before constructing status requests.
  evidence: An explicitly blank or null `CommandStatusPath` can construct the wrong URI or fail at runtime in `GetCommandStatusAsync`; this gateway feature belongs to separate command-status work in the mixed baseline window.
  status: done 2026-11-23
  resolution: The same configured-path fix covers this duplicate report. Missing and slash-only paths are rejected before the HTTP handler runs. See `spec-five-gateway-status-polling-fixes.md`.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Exercise oversized unknown-length OIDC discovery and token responses.
  evidence: Story 5.3 tests use `StringContent` and cover only the known-length precheck, so a chunked-response regression in bounded buffering would remain undetected; token acquisition is outside Story 5.4.

## Deferred from: code review of spec-5-4-admin-surface-safety-hygiene.md (2026-09-21, Host/OpenAPI chunk)

- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: AppHost advertises an unavailable Admin Swagger URL outside Development.
  evidence: Reconfirmed `src/Hexalith.EventStore.AppHost/Program.cs:374-376`. Unconditional `EventStore__AdminServer__SwaggerUrl` still points at `{adminServerHttps}/swagger/index.html` for every environment, including publish, while non-Development Admin hosts omit that route. Pre-existing topology wiring; already recorded 2026-09-10 and 2026-09-11. Story 5.4 forbids entering later DAPR/topology stories.

## Deferred from: code review of spec-5-4-admin-surface-safety-hygiene.md (2026-09-21, Host+MCP+CLI+docs)

- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Live Admin CLI mutation commands still have no confirmation gate.
  evidence: Reconfirmed callable `projection pause|resume|reset` and other live groups execute without preview/confirm. Story 5.4 only required unavailable stubs to return `ExitCodes.Error`. Already recorded 2026-09-10.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: CLI inventory still says profiles persist to `.eventstore-admin-profiles.json` while `ProfileManager` uses `~/.eventstore/profiles.json`.
  evidence: Reconfirmed pre-existing sentence in `docs/brownfield/component-inventory.md:61`. Already recorded 2026-09-10 and 2026-09-12.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: `docs/guides/configuration-reference.md` JWT, AppHost, and publish-mode UI grant edits sit beside the Admin OpenAPI section.
  evidence: Reconfirmed Story 5.3 / topology content in the mixed baseline window. Story 5.4 Never forbids reworking that authentication surface. Already recorded 2026-09-10 and 2026-09-12.

## Deferred from: code review of spec-5-4-admin-surface-safety-hygiene.md (2026-09-21, Chunk 1 bmad-code-review)

- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: MCP `ValidateTenantId` allows reserved tenant `system` on backup, projection, and consistency writes.
  evidence: Canonical grammar in `ToolHelper.ValidateTenantId` matches Epic 5 (`^[a-z0-9]([a-z0-9-]*[a-z0-9])?$`) and does not reject `system`. Reserved-name rejection is Story 5.10.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: MCP `consistency-detail` interpolates unvalidated `checkId` into the Admin GET path and into `not-found` error text.
  evidence: `ConsistencyTools.GetCheckDetail` only runs `ValidateRequired`; write tools in this chunk gained `ValidatePathSegments`, but this read tool was not in the diff.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Published-UI `TokenEndpoint` / audience-parameter keys are documented in prose but missing from the configuration quick-scan table.
  evidence: Reconfirmed Story 5.3 authentication content in the mixed baseline window (`docs/guides/configuration-reference.md:450-462` versus the scan table at `:793`). Already recorded 2026-09-10 and 2026-09-12.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Sanitize credential-shaped identifiers rendered outside Admin UI confirmation facts.
  evidence: Projection, backup, tenant, and snapshot identifiers can be rendered in titles or explanatory text outside `ConfirmationFacts`; this presentation behavior predates the Story 5.4 facts-component hardening.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Make consistency result display and export support-safe.
  evidence: `Consistency.razor` still renders raw `Exception.Message`, `ErrorMessage`, and anomaly `Details`, and exports the complete result; these paths predate the Story 5.4 baseline.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Restore consistency-dialog focus when an authentication-state change removes capabilities.
  evidence: `RefreshCapabilitiesAsync` clears open trigger/cancel dialogs and initiator ids without invoking the focus-restoration path; this Story 5.3-era behavior predates the Story 5.4 baseline.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Preserve trailing slashes inside allowed token-endpoint query values during URI normalization.
  evidence: `AdminApiAccessTokenProvider.ValidateEndpoint` trims the full absolute URI, so a trailing slash in an OAuth resource query can be removed; the token-acquisition code belongs to Story 5.3 and predates Story 5.4.

## Deferred from: code review of spec-5-4-admin-surface-safety-hygiene.md (2026-09-21, Admin-surface slice)

- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Browser `activeElement` after Fluent dialog teardown is not proven.
  evidence: bUnit only records `hexalithAdmin.focusElementById`. Spec frontmatter already defers this pending an authenticated Admin UI E2E fixture with controllable write-denial responses.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Published-UI `TokenEndpoint` / audience-parameter keys are missing from the configuration quick-scan table.
  evidence: Reconfirmed Story 5.3 authentication content (`docs/guides/configuration-reference.md:450-462` versus the scan table at `:793`). Already recorded 2026-09-10, 2026-09-12, and 2026-09-21 Chunk 1.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: CLI inventory still says profiles persist to `.eventstore-admin-profiles.json`.
  evidence: Reconfirmed pre-existing sentence in `docs/brownfield/component-inventory.md:61` while `ProfileManager` uses `~/.eventstore/profiles.json`. Already recorded 2026-09-10 and 2026-09-12.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Replay UI still requires `from < to` while API/MCP treat the range as inclusive.
  evidence: `ProjectionDetailPanel.ConfirmReplayAsync` still rejects `from >= to`. Already recorded as the inclusive single-position mismatch.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Capability refresh clears open consistency dialogs without restoring the initiator.
  evidence: `RefreshCapabilitiesAsync` was not changed in this Admin-surface slice. Already recorded as Story 5.3-era behavior.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: MCP maps HTTP 403 to `unauthorized` / expired-token copy.
  evidence: `ToolHelper.HandleHttpException` still folds `Forbidden` into the same `unauthorized` token message. Pre-existing Admin MCP error taxonomy; this slice only wrapped existing serialization.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Consistency cancel focus ids embed raw `checkId`.
  evidence: `GetCancelFocusId` concatenates `checkId` without the encoding used by backup/snapshot initiators. Unverified whether produced check ids can contain characters that break `getElementById`.

## Deferred from: bmad-build review of Story 5.4 (2026-09-21)

- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Key dead-letter UI loading and selection by tenant plus message identifier.
  evidence: The page's pre-existing `_loadedMessageIds` and `_selectedIds` sets use `MessageId` alone, so a cross-tenant identifier collision can drop or ambiguously select an entry; correcting the selection model is separate from this story's confirmation patch.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Keep dead-letter support text within its declared 240-character bound including ellipses.
  evidence: The pre-existing `Sanitize` and `BuildFailedMessageSummary` paths take 240 characters and then append `...`, producing 243-character output.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Sanitize deferred backup backend messages before rendering them to operators.
  evidence: The pre-existing `SelectDeferredResultMessage` accepts any backend message containing `deferred`, `unsupported`, or `unavailable` and returns it verbatim without credential detection or a length bound.

## Deferred from: code review of spec-5-4-admin-surface-safety-hygiene.md (2026-09-21, MCP chunk)

- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Read and list MCP tools still interpolate or trim tenant and path IDs that write tools now reject.
  evidence: `ValidateTenantId` / `ValidatePathSegments` sit on write tools only. `ConsistencyTools.GetCheckDetail`, `ProjectionTools.GetProjectionDetail`, tenant/stream/diagnostic path reads still use `ValidateRequired` and can send `..` or non-canonical tenants. Pre-existing read surface; `consistency-detail` is already tracked.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Valid tenants `admissions`, `export-stream`, and `import-stream` collide with fixed backup controller routes.
  evidence: Reconfirmed `BackupWriteTools` POSTs `/api/v1/admin/backups/{tenantId}` while `AdminBackupsController` reserves those literals. Pre-existing route/versioning decision; already recorded 2026-09-12.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: `ValidateTenantId` allows reserved tenant `system`.
  evidence: Reconfirmed canonical 1-64 lowercase/digit/hyphen grammar in `ToolHelper.ValidateTenantId`. Reserved-name rejection is Story 5.10. Already recorded 2026-09-21.

## Deferred from: bmad-build review of Story 5.4 (2026-09-22)

- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Handle consistency-cancel conflict and validation responses with bounded feedback and focus restoration.
  evidence: The pre-existing client maps HTTP 409/422 to `InvalidOperationException`, while `Consistency.OnCancelConfirm` does not catch it, so the dialog path can escape without bounded feedback or restored focus.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Validate public query producer ETags before assigning them to response headers.
  evidence: The public `QueriesController` accepts a projection-backed producer ETag without `SelfRoutingETag.TryDecode` validation and assigns it to `Response.Headers.ETag`; this unrelated public-gateway path is outside Story 5.4's Admin surface.

## Deferred from: code review of spec-5-4-admin-surface-safety-hygiene.md (2026-09-22, chunk 1 host/CLI/docs/marker)

- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: CLI inventory still names `.eventstore-admin-profiles.json`.
  evidence: Reconfirmed the unchanged sentence at `docs/brownfield/component-inventory.md:61` while `ProfileManager.GetDefaultProfilePath` uses `~/.eventstore/profiles.json`. Already recorded 2026-09-10, 2026-09-12, and 2026-09-21.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Bash health completion still offers `--interval` and omits `--timeout` and `--quiet`.
  evidence: `CompletionScripts.GenerateBash` still completes `health` with `dapr --wait --interval --strict` at line 65, while `HealthCommand` registers `--timeout` and `--quiet`. This diff changed the backup and tenant stanzas only.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: A non-boolean Admin OpenAPI flag throws during Development startup.
  evidence: `Program.cs` evaluates `GetValue<bool>("EventStore:Admin:OpenApi:Enabled")` only in Development. Blank, whitespace, `yes`, `1`, and `0` throw `InvalidOperationException` before routes are mapped. A missing key returns false and omits discovery. The previous `GetValue(..., true)` already threw on a present non-boolean. Production short-circuits before the read.

## Deferred from: code review of spec-5-4-admin-surface-safety-hygiene.md (2026-09-22, MCP slice)

- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Read and list MCP tools still accept tenant and path values that write tools reject.
  evidence: `ProjectionTools.GetProjectionDetail` still uses only `ValidateRequired`. `projection-list`, `stream-list`, `stream-events`, and `stream-state` were not given `ValidateTenantId` or `ValidatePathSegments`. Pre-existing read surface; already tracked on 2026-09-21.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Startup usage no longer pinned to the authentication-credential wording.
  evidence: `ConfigurationValidationTests` asserts the variable names and the invalid-URI sentence, not `Admin API authentication credential`. Restoring the old Bearer parenthetical would still pass. The parenthetical does not change exit behavior.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Validate command-status fields against the canonical lifecycle state in the gateway client.
  evidence: `EventStoreGatewayClient.IsValidCommandStatus` checks identity and the status name/ordinal pair but accepts contradictory terminal evidence such as `Completed` with failure or retry fields; this client-contract work is unrelated to Story 5.4.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Preserve command-status polling metadata in the gateway-client contract.
  evidence: The status endpoint emits `Retry-After` for every non-terminal result, but `GetCommandStatusAsync` returns only `CommandStatusQueryResponse`, so consumers cannot observe the server's polling cadence; this is unrelated gateway work.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Prevent payload-protection write-result cloning from bypassing constructor invariants.
  evidence: `PayloadProtectionWriteResult` and `SnapshotProtectionWriteResult` expose init-only record members, so `with` expressions can produce invalid result/context pairs without rerunning validation; this belongs to the separate payload-protection workstream.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Require coherent v2 format, carrier, metadata, and completion-context evidence at payload-protection write seams.
  evidence: Event and snapshot write results classify v2 when either of two independent markers says v2, allowing contradictory bytes or state and metadata to cross the seam; this belongs to the separate payload-protection workstream.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Enforce durable invariants on protected snapshot v2 carriers.
  evidence: `ProtectedSnapshotPayloadV2` accepts arbitrary format, type-id, and envelope strings even though its contract requires the exact v2 format, a stable type id, and a canonical unpadded base64url envelope; this belongs to the separate payload-protection workstream.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Bind payload-protection completion contexts to the exact protected result returned by a provider.
  evidence: Write-result validation checks only completion-context presence and does not prove the context's key, version, identity, and occurrence describe the returned result, risking completion of the wrong lifecycle record; this belongs to the separate payload-protection workstream.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Validate event and snapshot occurrence type identifiers before payload-protection provider or reservation work.
  evidence: `ValidateOccurrenceContext` rejects only blank type ids and omits the documented canonical event and snapshot type-id constraints; this belongs to the separate payload-protection workstream.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Run the independent Node and Python payload-protection golden-vector verifiers in blocking CI.
  evidence: The payload-protection workflow runs only the .NET suite, so both advertised cross-runtime verifiers and the Python dependency can rot without failing CI; this belongs to the separate payload-protection workstream.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Validate OAuth token type before caching and sending externally acquired access tokens.
  evidence: Both Story 5.3 token providers accept an absent or non-Bearer `token_type` and then send the value as a Bearer token; nonpositive expiry handling is already tracked separately, and authentication changes are excluded from Story 5.4.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Remove tracked Playwright trace artifacts and prevent regenerated traces from entering source control.
  evidence: The repository still tracks 247 trace resources, and five contain cookie, antiforgery, token, or SignalR marker text; the Story 5.4 baseline window deletes only one generated resource.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Configure source-enabled Tenants hosts for the Keycloak-disabled local authentication mode.
  evidence: The run-mode branch configures local symmetric validation for EventStore, Admin, and Sample API but leaves the Tenants domain and API hosts without the shared validation settings; this is excluded authentication/topology work.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Report and recover ownership-safe cleanup failures after rendered Keycloak realm creation fails.
  evidence: `KeycloakRealmTemplate.Render` ignores a false `DeleteOwnedDirectory` result, so a tampered or reparse-point run directory can retain rendered credentials while only the original construction exception is surfaced.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Reject null and case-insensitively duplicate public command extension values before policy evaluation.
  evidence: Null JSON dictionary values are dereferenced by validation and sanitization, while differently cased keys are evaluated independently and then collapse by input order in the ordinal-ignore-case trusted dictionary; the public gateway is outside Story 5.4.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Translate command-status response-stream failures through the gateway exception abstraction.
  evidence: `GetCommandStatusAsync` catches malformed JSON only, allowing `IOException` or `HttpRequestException` raised while reading a successful response body to escape as transport implementation details.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Extend the payload-protection key resolver contract to preserve terminal provider outcomes.
  evidence: The current bytes-or-null resolver maps every non-cancellation fault to provider-unavailable and cannot express declared provider-denied or invalidated-key outcomes owned by later protection lifecycle work.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Register payload-protection activity and meter names with standard host telemetry.
  evidence: The payload-protection engine emits `Hexalith.EventStore.PayloadProtection` traces and metrics, but ServiceDefaults registers neither source, so standard-host exporters omit them.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Add independent non-empty and snapshot payload-protection golden-vector coverage.
  evidence: The external NIST AES-GCM fixture has empty plaintext and AAD, and the cross-runtime fixture set has no snapshot vector; the project-owned event vector covers non-empty event plaintext/AAD but not those independent gaps.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Prove Sample Blazor token-client redirect hardening through application composition.
  evidence: Existing tests call the token-provider registration helper directly, so removing the Sample host's registration can restore credential-bearing redirects while helper tests stay green; this belongs to excluded Story 5.3 token acquisition.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Prevent rapid repeated Admin UI confirmations from issuing duplicate write requests.
  evidence: Confirmation handlers already lacked an entry guard at the Story 5.4 baseline; they set `_isOperating` but a second queued callback can run before the disabled DOM update reaches the browser.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Verify and route native or Escape-key Fluent dialog dismissal through teardown and initiator-focus restoration.
  evidence: The Admin pages expose explicit cancel handlers but no dismissal callback; a browser test pressing Escape is needed to establish whether Fluent closes the dialog without clearing component state and restoring exact focus.

## Deferred from: code review of spec-5-4-admin-surface-safety-hygiene.md (2026-09-22, Admin UI slice)

- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Add a blocking browser test that proves `hexalithAdmin.waitForRender` exists and that Admin dialogs return `document.activeElement` to the initiating control.
  evidence: bUnit runs JS interop in `JSRuntimeMode.Loose`, so any identifier succeeds; `Dw5DialogAccessibilityBrowserAtddTests` dialog cases are skipped and the E2E lane is advisory. Removing `waitForRender` from `interop.js` would break every close/denial path while all tests stay green. Same blocker as the spec frontmatter deferral.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-4-admin-surface-safety-hygiene.md`
  summary: Replace raw `result?.Message` / `ex.Message` toasts and Snapshots "created" completion wording with support-safe, accepted-versus-completed copy.
  evidence: `Tenants.razor` lifecycle `catch (InvalidOperationException ex) => ShowErrorAsync(ex.Message)` and the add/remove/change-role, snapshot policy, and consistency failure toasts are identical at `da5accfc`; Snapshots success toasts still say "Snapshot policy created." / "Manual snapshot created.".

## Deferred from: code review of Story 3.15 DW-508 trust-path re-mint (2026-09-23)

- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: Load the assembler's trusted handler from verified source bytes before executing it.
  evidence: `assemble-corrected-deployed-runtime-parity.py` imports `v1` before its repository and handler provenance checks. A copied handler can execute during that import even though the isolated pinned verifier remains the final verdict authority; this import path predates DW-508 and was already accepted as residual producer risk.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: Reconcile the Story 3.15 subject in docs/ci.md with the separately sealed Story 4.15 gate.
  evidence: `docs/ci.md` still calls `86c59c79...` current while the Story 3.15 operator packet now binds `7d64f87e...`. The guide was stale before this re-mint; editing it changes a Story 4.15 OQ8 gate input and requires that packet's own controlled reseal.
  resolution: 2026-09-23 owner-authorized v4 reseal bound corrected `docs/ci.md` to Story 4.15 review subject `171d8e3bd9f9a39fbb0a79e4f028f00c3653bd3269b3bba387088baf752f46ac`. Fresh AI architecture, security, and self-attested BMAD Test Architect reviews passed; the active OQ8 validator now passes. Story 3.15 owner receipts remain separate.
  follow-up: The rostered owner and self-attested Test Architect then accepted Story 3.15 subject `7d64f87e3e6d85163651e7748c751222ca1f0fb4f0c47f21408a2bde4eba5274` at 3/3. The guide's positive verdict was resealed again under final Story 4.15 v4 subject `8a59c89c276e0958f2066dfe8173d15ace2df6df2efb0120f6589c0ce20809b5`, with fresh architecture/security/test reviews, manifest, selector, and lifecycle binding. Both current validators pass; the intermediate `171d8e3b...` subject is historical.

## Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure.md (2026-09-23, receipt-collection closure commit a2f5cba2)

- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: Reconcile the Story 3.14 records with the DW-508 edit to its frozen handler.
  evidence: `spec-3-14-corrective-oci-provenance-release-2.md:61` still says `v3.py` and `validate-corrective-release-evidence.py` are "do not change; freeze-verify only", and `spec-3-14-corrective-oci-provenance-release.md:361` quotes the pre-DW-508 `v3.py` digest. `a2f5cba2` changed both files under DW-508 authority; predecessor `pass sha256:4d1a0c33...` still reproduces.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: Make the receipt limitations state the one-account owner roster and stop describing the unposted Test Architect record as credential-posted.
  evidence: The four `accepted_limitations` in the `7d64f87e...` receipts omit that both owner roles resolve to `github:jpiquot` (disclosed only in the sprint caveat and security review). Limitation 4 says every receipt is "posted with the rostered role holder's credential", but the `bmad:murat` source is a local `bmad-test-architect-record`. These are handler constants, so changing them re-mints the subject and burns all three receipts.
  resolution: The credential-posting mismatch was corrected in subject `66be1b4a...` after a fresh two-platform Production capture. Limitation 4 now names the two owner comments and the local self-attested Test Architect source separately. The one-account mapping remains subject-bound in the owner-role registry rather than repeated in the limitations, so that distinct request remains open.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: Replace the exact-second `created_at == updated_at == accepted_at` receipt rule with a design that does not require scripted retry posting.
  evidence: The 2026-09-23 collection left six `SUPERSEDED — INVALID TIMESTAMP-MISMATCH ATTEMPT` comments on `#352` (ids 5789886766-5789888628, 06:00:03Z-06:00:14Z) before two posts matched. The equality proves the tool predicted GitHub's clock, not when a human decided.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: Story 4.15 v4 reseal governance - the review-date constant lives in the sealed validator, the review receipts are batch-issued, and the final v4 validation is not retained.
  evidence: `validate-oq8-platform-evidence.py:409` `V4_REVIEW_DATE` moved `2026-09-20` to `2026-09-23` in `a2f5cba2`, so each reseal edits the gate's own hashed validator. All three v4 `reviews/*.json` carry `issuedAt` `2026-09-23T06:10:25Z`. `reviews/test.json` says final active v4 validation is separately required, but no record of it is retained. The reseal rode inside a Story 3.15 commit. It was owner-authorized, and the default OQ8 validator passes.

## Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure.md (2026-09-24, owner-authorization closure)

- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: Isolate the Story 3.15 smoke-capture producer before importing shadowable Python standard-library modules.
  evidence: `tools/capture-corrected-deployed-runtime-parity-smokes.py` imports `subprocess` at top level without a hermetic re-execution boundary. A `tools/subprocess.py` shadow could execute before Docker and curl capture, and the capture script is a sealed producer input of the accepted `7d64f87e...` subject. Changing its bytes requires a new subject and replacement receipts; the current patch did not change this producer.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: Distinguish a missing timed-out Docker container from a transient inspect failure before recording cleanup as passed.
  evidence: `_reap_timed_out_run_container` in `tools/capture-corrected-deployed-runtime-parity-smokes.py` returns `True` for every nonzero `docker inspect` exit, including a daemon error after `docker run` may have created the uuid-named container. The `finally` path then records `cleanup: pass`. The capture producer is sealed into the accepted subject, so the correction requires a controlled re-mint and replacement receipts.

## Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure.md (2026-09-24, review-patch commit a37ec86f)

- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: `prd.md` still presents superseded Story 3.15 subject `aafe9040...` as current, with 0/3 receipts and G-RUNTIME-PARITY FAIL/BLOCKED.
  evidence: `_bmad-output/planning-artifacts/prd.md:176,611,613,644,682` name `aafe9040786c4f3af496b7ecbe62282c89396a15362b668a7b81ee148fe3f9c5` as the current subject, and OR15 tells readers to adopt it. The packet binds `7d64f87e...` and the verifier passes at 3/3. `prd.md` is not among the surfaces `SubjectRestatingSurfacesNameTheCurrentSubject` guards.
  resolution: 2026-09-24 commit `06aaf950` reconciled `prd.md` to current subject `7d64f87e...` with 3/3 receipts and G-RUNTIME-PARITY `TECHNICAL PASS; INDEPENDENT GATE BLOCKED`; `CorrectedDeployedRuntimeParityClosureTests.PlanningRuntimeParityAccountMatchesCurrentPacketAndPendingControl` now binds those PRD lines and rejects `aafe9040...` in their current clauses.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: `ProofPacketDaprConflictProcessContractTests.ProcessContractDistinguishesOwnedExternalAndExitedProcesses` is timing-flaky under full-suite load.
  evidence: One full Contracts run at `a37ec86f` failed it on a `WaitForExit(5000)` timeout; it passed twice alone (~2.5 s each) and in two other full runs. The test is not touched by this review's diff.

## Deferred from: code review of Story 3.15 review-patch completion (2026-09-24)

- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: Independently authenticate retained GitHub owner-comment envelopes before treating them as receipt sources.
  evidence: `v1.py` checks packet-retained JSON against fixed account, issue, body, and timestamp facts but does not refetch the comment or verify a signature. A forged internally consistent envelope is outside those checks. The operator records disclose that the mutable external citation and the packet verdict are distinct; changing this accepted evidence contract requires a new subject and receipts.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: Retain independent NuGet download provenance for the fourteen public package archives.
  evidence: The packet stores package bytes and a URL derived from package ID and version, but no HTTP response or registry-signed metadata that ties those bytes to that URL. The current verifier checks archive identity and the signature entry, which do not establish transport origin.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: Bound a second Docker inspect after a timed-out run before recording an absent container as cleaned up.
  evidence: Dockerd can finish creating the uuid-named container after `_reap_timed_out_run_container` observes one absent result. The helper then returns success and the capture records cleanup pass although the container and port may remain. This pre-existing capture producer is sealed into the accepted subject, so changing it requires a controlled re-mint and replacement receipts.

## Deferred from: review of Story 3.15 tracker reconciliation (2026-09-24)

- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-tracker-reconciliation.md`
  summary: Reconcile epics.md's FR36 completion rule and Story 3.15 acceptance with the newer independent authority gates.
  evidence: `epics.md:376` closes FR36 from source/package and deployed-runtime parity alone, while current `prd.md:322-324` also requires release availability, production promotion, and per-consumer removal authority. `epics.md:2803-2807` treats three receipts as Story 3.15 completion without the tracker review handoff required by the approved 2026-09-23 proposal. The epics text predates this tracker clarification and requires its separate owner-reviewed baseline reconciliation.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-tracker-reconciliation.md`
  summary: Date and reconcile Story 5.4's stale lifecycle account in PRD OR15.
  evidence: The current Story 5.4 tracker and wrapper both say `done`, while `prd.md:682` still calls `review`/`in-progress` the current values. This unrelated story status conflict predates the Story 3.15 reconciliation and needs Story 5.4 owner disposition.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-tracker-reconciliation.md`
  summary: Reconcile FrontComposer's main-push EventStore successor default with its updated EventStore gitlink.
  evidence: FrontComposer commit `d7553fb2d54b5a5ad16f7328149b31dbb9295f65` pins `references/Hexalith.EventStore` to `b15ad59abca82d5980ef92a510c2379e05f4d46f`, while `.github/workflows/quality.yml:208` and `eng/eventstore_runtime_evidence.py:46` still default the successor source to `bf03d57cf459b329d709622af6c616c1635b83d9`. The validator compares that value to the checked-out gitlink, so Gate 2c rejects the main-push pair. The gitlink change arrived in an unrelated external update during this task; fix belongs in FrontComposer.

## Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure.md (2026-09-26, tooling chunk)

- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: Assembler imports handler modules before checking their provenance.
  evidence: `tools/assemble-corrected-deployed-runtime-parity.py:20,167` executes ordinary imports before `verify_handler_provenance`; DW-452 already tracks the producer import gap, while the isolated verifier remains verdict authority.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: Smoke capture permits a local Python module shadow before evidence production.
  evidence: `tools/capture-corrected-deployed-runtime-parity-smokes.py:19` imports `subprocess` without the dispatchers' isolation; the earlier EH1 finding records this sealed-producer risk.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: Retained GitHub receipt sources prove internal consistency but not independent authenticity.
  evidence: `tools/deployed_runtime_parity_handlers/v1.py:1049-1073` checks retained JSON fields without a live fetch or signature; the 2026-08-22 story decision accepted and disclosed this limitation.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: NuGet.org package transport origin has no independent retained proof.
  evidence: `tools/deployed_runtime_parity_handlers/v1.py:649-683` checks archive identity and a derived URL but no service response or registry attestation; an earlier deferred item records the gap.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: Failed Docker inspect can be mistaken for absence after a timed-out container run.
  evidence: `tools/capture-corrected-deployed-runtime-parity-smokes.py:114` returns cleanup success on any nonzero inspect result, including daemon failure; previously tracked as EH2.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: A container created after the sole Docker inspect can escape timeout cleanup.
  evidence: `tools/capture-corrected-deployed-runtime-parity-smokes.py:107-115` inspects once and immediately treats a missing name as clean; previously tracked as an accepted-subject race.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: A failed Docker run can leave a created container without cleanup.
  evidence: `tools/capture-corrected-deployed-runtime-parity-smokes.py:213-218,288` sets `container_created` only after exit 0 and deliberately skips removal on nonzero exit under an existing owner policy.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: Retained-file and nuspec reads have no memory or decompression bound.
  evidence: `tools/deployed_runtime_parity_handlers/v1.py:398` reads whole files before size validation and `tools/release_evidence_handlers/v3.py:488` expands a nuspec with `archive.read`; DW-413/DW-433 already track the gap.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: Subject-bound receipt limitation misdescribes the Test Architect record as credential-posted.
  evidence: `tools/deployed_runtime_parity_handlers/v1.py:83` says every receipt was posted with a role holder's credential, but `v1.py:1073` accepts a local self-attested Test Architect source; prior BH7 deferred the wording change because it re-mints the accepted subject.
  status: resolved 2026-09-26 by corrected limitation 4 in subject `66be1b4a...`; the fresh Test Architect report accepts the technical evidence, and on 2026-09-26 the packet later validated at 3/3 receipts for that subject.
- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: Incomplete assembler rollback restores only closure.json and can leave mismatched support files.
  evidence: `tools/assemble-corrected-deployed-runtime-parity.py:98,489` restores only the prior closure after build_document writes the registry, inventory, and subject; the existing deferred-work ledger already records this packet consistency risk.

## Deferred from: Story 3.15 curl-isolation re-mint (2026-09-26)

- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: Reconcile the updated CI guide with Story 4.15's separate OQ8 evidence seal.
  evidence: The active Story 4.15 v5 packet pins `docs/ci.md` SHA-256 `8e12004e30ef06295afc7630de8fe0d07ce612d08572fa415d5eb78370058721`, while the current guide hashes to `3800b3d457c4876939f623155d8df0cfee175dc14ee904a6e1bfb3051e5d4d04`. It was `28e02f35915f6bca84ecb4b683f90e3ec3a6e16adea746937800e4315c7b188a` after the Story 3.15 fresh-smoke and limitation correction, and changed again when the 2026-09-26 code review corrected the Story 3.15 section to the 3/3 verdict; reseal against the final text. The guide's OQ8 section still calls v4 active and v5 pending although the selector and lifecycle select v5. The v5 source seal also binds the tracked tree, file modes, and root submodule pins, so changing one guide hash cannot restore the gate. A separate, reviewed Story 4.15 successor/source reseal is required after the source settles; preserve the existing v5 packet history and submodule pointers.
  verification: 2026-09-26 clean-HEAD check — `python3 tools/oq8-v5-packet.py --validate-active` exited 1 with `V5 source tree changed outside reviewed evidence and selector`; `python3 tools/validate-oq8-platform-evidence.py` exited 1 with `Story 4.15 v5 reviewed packet, selector, or lifecycle validation failed`. With this preparation's uncommitted files present, the active-v5 command instead exits 1 at its clean-committed-checkout precondition. Neither result approves current OQ8 evidence.
  status: open

## Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-09-26)

- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: Retained Production smoke records cannot show which producer or curl arguments captured them.
  evidence: `smokes/smoke-linux-{amd64,arm64}.log` and `smoke-results.json` under the `f343bb01…` packet carry no producer SHA-256, curl argv, or curlrc indicator. The 2026-09-26 `curl -q` re-mint to `66be1b4a…` therefore rests on narration plus the producer's current file hash. That gap is why the Test Architect declined `c98fdef2…`, and the fresh decision accepts it as a disclosed limit. Recording the producer digest in the smoke schema would re-mint the subject and burn all three receipts, so batch it with the next controlled re-mint, which carries the deferred capture-producer items.
  status: open

## Deferred from: code review of spec-3-15-corrected-deployed-runtime-parity-closure (2026-09-26, review-patch commit adc3aae8, reworded from ddf87f25)

- source_spec: `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md`
  summary: PRD current-slice superseded-subject checks catch only `c98fdef2` in short form, and the G-RUNTIME-PARITY row checks only `aafe9040`.
  evidence: `CorrectedDeployedRuntimeParityClosureTests.PlanningRuntimeParityAccountMatchesCurrentPacketAndPendingControl` (~4571/4584) checks `PreRecaptureSupersededSubjectSha256[..8]` in the `currentSummary` and `currentHistory` slices, but its five other superseded-subject checks use the full 64-hex value: `IntermediateTrustPathSupersededSubjectSha256` (`aafe9040`) and `CurlIsolationSupersededSubjectSha256` (`7d64f87e`) in both slices (~4569/4570, ~4582/4583), plus `aafe9040` in the `parityGate` slice (~4590). A current slice that names `7d64f87e...` in short form therefore stays green. The `parityGate` slice checks neither `7d64f87e` nor `c98fdef2` in any form, so a G-RUNTIME-PARITY row naming either one stays green even after a short-form switch. No current slice checks the six older superseded subjects. The gap predates `adc3aae8`. Switching all five checks to `[..8]` and adding the two missing `parityGate` checks passes today, because none of the three current slices contains any of these prefixes.
  status: open


## Deferred from: Story 6.5a candidate review (2026-09-27)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5a-event-contract-writer-and-migration-evidence-2.md`
  summary: Restore the explicit zero-state-write and zero-checkpoint-advancement rule for already-current projections in the compiled epic context.
  evidence: BH1-9, BH2-8 and EC2-2 identify the same pre-existing edit in `epic-6-context.md` Requirements & Constraints: the current summary retains zero reads/handler calls but omits zero state writes/checkpoint advancement present at baseline `02cf007c9860326aa03b32a78541a00b5717bd4a`. Future projection work could perform metadata writes on this short circuit. Preserve the user's context edits and reconcile the rule in a separate context update.
  status: open
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5a-event-contract-writer-and-migration-evidence-2.md`
  summary: Restore authoritative Current-only mutation, implemented/current snapshot-action prerequisites and denied-view non-disclosure in the compiled epic context.
  evidence: BH1-10, BH2-10 and EC2-3/4 identify pre-existing omissions in `epic-6-context.md` UX & Interaction Patterns compared with baseline `02cf007c9860326aa03b32a78541a00b5717bd4a`. The remaining lifecycle and payload-hiding prose does not forbid mutations on stale/unknown views, unimplemented snapshot actions, or disclosure of hidden-resource existence through denial. Reconcile against the authoritative UX rules in a separate context update; this story preserves the user's bytes.
  status: open
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5a-event-contract-writer-and-migration-evidence-2.md`
  summary: Restore explicit full-replay/incremental handler declarations and the approved fallback path in the compiled epic context.
  evidence: BH2-9 identifies a pre-existing deletion from `epic-6-context.md` Technical Decisions: baseline `02cf007c9860326aa03b32a78541a00b5717bd4a` requires each handler to declare semantics and unsupported, ambiguous or failed incremental routes to use approved full replay/rebuild. The current tail-processing summary omits that capability distinction and could direct future projection work to send tails to full-replay-only handlers. Preserve the user's edit while reconciling this requirement separately.
  status: open


## Deferred from: code review of spec-6-5a-event-contract-writer-and-migration-evidence-2.md (2026-09-27)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5a-event-contract-writer-and-migration-evidence-2.md`
  summary: The 6.5a integration handoff omits the codec-02 ActorBundleReadbackHash preimage change.
  evidence: Candidate [A5, step 8](spec-6-5a-event-contract-writer-and-migration-evidence.md#a5-complete-acyclic-intent-and-post-save-commit-proof) replaces the draft's codec-01 preimage (`spec-event-versioning-upcasting.md:331`, referenced at 118/360/370) that the batch root stores, but the [Integration handoff](spec-6-5a-event-contract-writer-and-migration-evidence.md#integration-handoff) lists only the codec-02 certificate/receipt for 6.5b. Reconcile during Story 6.5 integration.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-07] in `spec-event-versioning-upcasting.md` §7.1, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5a-event-contract-writer-and-migration-evidence-2.md`
  summary: Six new typed outcomes proposed by the 6.5a candidate are not enumerated as additions to the draft outcome set.
  evidence: `CommandIdentityConflict`, `AppendPreparationStale`, `CommandOutcomeHold`, `MetadataLimit`, `EventIdentityMismatch` and `UnknownEventContract` occur in the candidate but not in `spec-event-versioning-upcasting.md`. Neither the [A9 table](spec-6-5a-event-contract-writer-and-migration-evidence.md#a9-failure-cancellation-and-ordered-migration) nor the [Integration handoff](spec-6-5a-event-contract-writer-and-migration-evidence.md#integration-handoff) lists them for draft §8. Reconcile during Story 6.5 integration.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-40] in `spec-event-versioning-upcasting.md` §8.1, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5a-event-contract-writer-and-migration-evidence-2.md`
  summary: The outcome-head predecessor/CAS-preparation evidence record has no codec, key or cap.
  evidence: Candidate [A8, Complete publication observations](spec-6-5a-event-contract-writer-and-migration-evidence.md#complete-publication-observations), in the latest-pointer paragraph, makes recovery of revision `r+1` before the head CAS depend on "durable CAS-preparation evidence binding predecessor key/revision/hash", but defines no record name, key, fields or size bound. Specify it during Story 6.5 integration.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-08] in `spec-event-versioning-upcasting.md` §7.1, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5a-event-contract-writer-and-migration-evidence-2.md`
  summary: The K02/K07 known-answer fixtures use marker state keys that do not follow the stated key derivations.
  evidence: [K02/K07, Local codec known-answer vectors](spec-6-5a-event-contract-writer-and-migration-evidence.md#local-codec-known-answer-vectors) stage `batch-member-root:op` instead of `batch-member-root:` plus ScopeOpHash ([A5 key derivation](spec-6-5a-event-contract-writer-and-migration-evidence.md#a5-complete-acyclic-intent-and-post-save-commit-proof)), and `aggregate-operation-result:op` instead of the draft's hashed key (`spec-event-versioning-upcasting.md:336`), respectively. The fixed hashes freeze those keys, and the local-vector preamble disclaims only the marker after-images. Regenerate or disclaim during Story 6.5 integration.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (Story 6.6 verification obligation O-01 in `spec-event-versioning-upcasting.md` §11.7, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5a-event-contract-writer-and-migration-evidence-2.md`
  summary: Candidate A3 restates the V1 64 MiB/event and 128 MiB scratch limits that open BH37-4 contests, without marking them provisional.
  evidence: `story-6-5-review-triage.md:549` (BH37-4) shows one 64 MiB legacy event plus 64 MiB prior state exhausts 128 MiB scratch. The [Integration handoff](spec-6-5a-event-contract-writer-and-migration-evidence.md#integration-handoff) routes BH37-4 to integration, but [A3, boundary ceiling table](spec-6-5a-event-contract-writer-and-migration-evidence.md#a3-bounded-producer-and-whole-response-ingress) presents the numbers as settled inputs for 6.5b.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-38] in `spec-event-versioning-upcasting.md` §8.1, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5a-event-contract-writer-and-migration-evidence-2.md`
  summary: Case variants of the writerMode/registryFingerprint negotiation property names are unspecified.
  evidence: Candidate [A2, negotiation rules](spec-6-5a-event-contract-writer-and-migration-evidence.md#a2-canonical-metadata-registry-and-compatibility) does not explicitly reject a wrong-case `WriterMode`/`RegistryFingerprint` in V1 mode, and [K06 `negotiated`](spec-6-5a-event-contract-writer-and-migration-evidence.md#local-codec-known-answer-vectors) treats it as implicit V1. The authenticated capability comparison still prevents a V2 downgrade. Clarify during Story 6.5 integration.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-03] in `spec-event-versioning-upcasting.md` §2.1, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5a-event-contract-writer-and-migration-evidence-2.md`
  summary: A failed publication observation row at an unchanged attempt can swap its failure receipt.
  evidence: [K09 `reduce_set`](spec-6-5a-event-contract-writer-and-migration-evidence.md#local-codec-known-answer-vectors) requires only that a same-attempt failed row stays failed, and [A8, complete-vector reduction](spec-6-5a-event-contract-writer-and-migration-evidence.md#complete-publication-observations) does not state that a failed row is immutable for its attempt. Clarify during Story 6.5 integration.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-11] in `spec-event-versioning-upcasting.md` §7.1, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5a-event-contract-writer-and-migration-evidence-2.md`
  summary: The 6.5a recovery-token and retry-lifetime numbers are grounded but uncited.
  evidence: The "one 30-second attempt" in [A9, caller cancellation](spec-6-5a-event-contract-writer-and-migration-evidence.md#a9-failure-cancellation-and-ordered-migration) matches `src/Hexalith.EventStore.Server/Actors/AggregateActor.cs:2142`, and "at least 24 hours" in [A8, retry retention](spec-6-5a-event-contract-writer-and-migration-evidence.md#existing-retry-and-status-integration) matches the draft command-continuation budget (`spec-event-versioning-upcasting.md:383`), but neither source is cited. Add citations during Story 6.5 integration.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (Story 6.6 verification obligation O-02 in `spec-event-versioning-upcasting.md` §11.7, disposition register §11.5) no longer governs Story 6.6.


## Deferred from: Story 6.5a resumed build review (2026-09-27)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5a-event-contract-writer-and-migration-evidence-2.md`
  summary: Specify the authenticated preparation-write evidence contract required to recover response preparation from Rendering with both output blobs.
  evidence: BH4-3 identifies [A8, Fenced first-response preparation, step 3](spec-6-5a-event-contract-writer-and-migration-evidence.md#fenced-first-response-preparation): authenticate which fenced owner wrote both response/outcome records, without a complete record schema, deterministic key, concrete cap or cross-reference contract. Missing authority already yields CommandOutcomeHold; Story 6.5 integration with 6.5c must define interoperable evidence before runtime readiness. The separate outcome-head predecessor/CAS evidence omission is already recorded and remains open.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-09] in `spec-event-versioning-upcasting.md` §7.1, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5a-event-contract-writer-and-migration-evidence-2.md`
  summary: Reconcile per-attempt private publication failure with the permanent public PublishFailed contract during Story 6.5/6.5c integration.
  evidence: BH4-2 identified that [A8, Complete publication observations](spec-6-5a-event-contract-writer-and-migration-evidence.md#complete-publication-observations) permits later attempts after private failed, while CommandStatus and CommandStatusController make PublishFailed terminal and tell clients to stop polling. Under the pass-5 decision, the candidate deterministically holds status inspection of an unmapped private failed head; first POST replies remain publication-independent, and failed observations create ordinary private revisions/head transitions, including revision zero and its first pin (A10 V13/V20/V22/V23). Append truth and original pins remain intact. Integration must define the exact terminality evidence, existing public fields/polling semantics and permitted transitions before that mapping can become ready.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-10] in `spec-event-versioning-upcasting.md` §7.1, disposition register §11.5) no longer governs Story 6.6.


## Deferred from: code review of spec-6-5a-event-contract-writer-and-migration-evidence-2.md (2026-09-27, pass 5)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5a-event-contract-writer-and-migration-evidence-2.md`
  summary: The tenant-wide one-scope-per-execution-MessageId rule (A8 "Explicit Review-32 replacement") has no retention horizon and no legacy coverage.
  evidence: The only enforcing record is the `required`-class `command-execution-scope:` lookup, retained only "through all retry/status obligations". Legacy executions have only the 24 h advisory `CommandStatusConstants.BuildKey` row and the `SubmitCommandHandler` archive check, which compares MessageId/CommandType but not scope. Same-tenant cross-scope reuse after reclamation, or after a legacy admission, is admitted or rejected depending on reclamation timing. Story 6.5 integration must state the uniqueness horizon (or retain a compact tenant/MessageId tombstone) and the legacy coverage.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-12] in `spec-event-versioning-upcasting.md` §7.1, disposition register §11.5) no longer governs Story 6.6.


## Deferred from: Story 6.5a pass-5 patch completion review (2026-09-27)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5a-event-contract-writer-and-migration-evidence-2.md`
  summary: Define the exact publication destination-ID derivation during Story 6.5/6.5c integration.
  evidence: BH6-1 identifies [A8 ExpectedEntries](spec-6-5a-event-contract-writer-and-migration-evidence.md#complete-publication-observations), whose U destinationId denotes pinned component/topic/configuration without a canonical string codec or immutable source field. The exact outbox/pin hashes still bind the destination, but independent producers/verifiers can derive different ExpectedSetHash values for equivalent evidence. Specify one bounded derivation and delimiter/configuration-change known answers before interoperable runtime readiness; retain the existing one-destination-per-event contract.
  status: resolved 2026-09-29 by the Story 6.5c candidate's C1 "Canonical destination ID": `destinationId` is `hxdst1-` plus lowercase-hex SHA-256 over framed outbox-intent component, topic and destination-configuration hash (71 bytes; component/topic 1..1,024 strict UTF-8), with four fixed C01c known answers covering the inline/reference forms, both delimiter shifts and a configuration change. Every destination field and both accepted-delivery keys carry that value, and the Story 6.5 integration handoff imports it with the one-destination-per-event contract unchanged.


## Deferred from: code review of spec-6-5a-event-contract-writer-and-migration-evidence-2.md (2026-09-27, pass 7)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5a-event-contract-writer-and-migration-evidence-2.md`
  summary: The tenant/execution-MessageId scope lookup key hashes non-canonical tenant and MessageId strings.
  evidence: Candidate [A8, Existing retry and status integration](spec-6-5a-event-contract-writer-and-migration-evidence.md#existing-retry-and-status-integration) keys `command-execution-scope:` on SHA-256(`U tenant || U executionMessageId`) with no canonicalization or rejection of non-canonical forms. Case or Unicode variants of one logical tenant or ULID MessageId could therefore bind two lookup keys, and so two scopes, despite create-if-absent. Pre-existing: the same inputs feed ScopeOpHash and the current `CommandStatusConstants.BuildKey(tenantId, messageId)`, and tenant canonical form is an open architecture-level gap. Reconcile during Story 6.5 integration.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-13] in `spec-event-versioning-upcasting.md` §7.1, disposition register §11.5) no longer governs Story 6.6.


## Deferred from: code review of spec-6-5b-verified-read-replay-and-projection-2.md (2026-09-27)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5b-verified-read-replay-and-projection-2.md`
  summary: After v2 activation, existing full-replay projections on long streams hold readiness where today they work.
  evidence: Candidate [B7](spec-6-5b-verified-read-replay-and-projection.md#b7-projection-capability-durable-checkpoint-and-named-query-visibility) treats routes without a `5a` row as legacy full-replay, whose complete input is bounded by the draft §8 legacy complete array (`spec-event-versioning-upcasting.md:381`: 256 MiB accounting at 8,192 B/event, so at most about 32,768 events, or 64 MiB readable, whichever first). Otherwise it holds readiness. `ProjectionUpdateOrchestrator.UpdateProjectionAsync` currently reads `GetEventsAsync(0)` with no such bound. The limit is pre-existing in the draft; neither the draft nor the candidate inventories affected streams or offers a remediation path (incremental capability is opt-in per route). Reconcile during Story 6.5 integration.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-06] in `spec-event-versioning-upcasting.md` §6.1, disposition register §11.5) no longer governs Story 6.6.


## Deferred from: code review of spec-6-5c-publication-subscription-and-rollout-2.md (2026-09-29, pass 15, owner routing bar)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Define what happens to a held, non-poison delivery when the broker stops redelivering it, during Story 6.5 integration.
  evidence: BH15-11. Every 6.5c hold returns non-2xx and relies on redelivery ("redelivery resumes only incomplete routes"). No contract covers a DAPR/broker retry budget, dead-letter topic or TTL that stops redelivering a held route; "retry exhaustion" appears only as an unexecuted C7 poison vector. Integration must prove held deliveries are retained, or define a dead-letter continuation that keeps every route obligation, plus a provider vector. Deferred under the owner's 6.5a routing bar (2026-09-29).
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-36] in `spec-event-versioning-upcasting.md` §7.3, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Give operators a way to discover indefinitely held commands (hold inventory, metric or alert), during Story 6.5 integration.
  evidence: BH15-13. The 6.5c candidate introduces indefinite holds that need operator action, including `PublicationRetryExhaustedHold`, `FirstSendMembershipChangedHold` and `RollbackReaderCapabilityHold`, but exposes them only through per-command status reads. Today's drain-exhaustion path emits a dead-letter message and an activity error status. Deferred under the owner's 6.5a routing bar (2026-09-29).
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-37] in `spec-event-versioning-upcasting.md` §7.3, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Tighten two 6.5c local-model robustness guards (typed Hold for an absent pre-send proof; 32-byte checks on terminal-branch scope/head) if the model is carried into Story 6.5 integration.
  evidence: EC15-17: `PreSendAdmission.verify(member, None, ...)` raises `TypeError` instead of `Hold`, though it still rejects. EC15-25: `TerminalProposalStore.reserve` concatenates unframed scope/head without a length check; callers pass fixed 32-byte hashes. Neither is acceptance-breaking under the owner's routing bar.
  status: resolved 2026-09-29 by the pass-16 patch round (P10, `72c5814c`): `PreSendAdmission.verify` raises a typed `Hold` for an absent or malformed proof, and `TerminalProposalStore.reserve` frames scope and head with 32-byte `f_b32` checks. The `absent pre-send proof` and `terminal branch 32-byte framing` mutations are rejected in C08e and C11e.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Add an automated check that extracts and runs the 6.5c embedded model families and mutation harness.
  evidence: VG13-1/VG14-4/VG15-2. Normal CI never executes the fenced Python block, so its golden vectors and guards are protected only by manual runs. The frozen documentation-only boundary forbids adding the harness in Story 6.5c; it needs separately authorized test/CI work.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (Story 6.6 verification obligation O-03 in `spec-event-versioning-upcasting.md` §11.7, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Record an approval source for the McpCli course correction and carry it through FR26, the architecture context and Story 7.5.
  evidence: BH15-14/BH15-15 (found in the 6.5c review range, caused by `4fcb2b5c`, not by Story 6.5c). No sprint-change proposal mentions McpCli, although the PRD, architecture and epics banners say "Approved (2026-09-27)". Story 7.5 (`backlog`) still carries Admin.Cli typed-client work on a surface the banner declares obsolete, and the architecture's CLI/MCP wording is unchanged.
  status: open
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Re-pin `epics.md` `inputDocumentDigests` for `prd.md` and `architecture.md`.
  evidence: BH15-16. `epics.md` pins `b99effdb…` and `7e3dbc7b…`, while the files now hash to `b3febbf2…` and `3b819c6f…`. This is pre-existing drift (see the earlier `epics.md:14` entry) that commit `4fcb2b5c` widened; it is not a Story 6.5c change.
  status: open

## Deferred from: code review of spec-6-5c-publication-subscription-and-rollout-2.md (2026-09-29, pass 16, owner routing bar)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Reserve publication-retention headroom so unidentified-scope accounts or full tenants cannot block poison capture, and define lowering a ceiling below current usage.
  evidence: D1 (EC16-3, BH16-10). Each unidentified carrier is charged to its own purpose-1b scope account with no aggregate sublimit, and tenant ceilings have no guaranteed floor, so poison objects or two 1 GiB tenants can fill a 2 GiB deployment; C01d's own vector then holds an unidentified capture. The hold is deterministic, so it falls outside the 6.5c routing bar.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-30] in `spec-event-versioning-upcasting.md` §7.2, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Name where the publication-retention counters live when charged objects span the actor state store, legacy storage, AD-31 capture storage and broker-owned storage.
  evidence: D2 (BH16-9). C1 scopes both ceilings to B6's `(deployment identity, canonical backend descriptor)` for "the publication-retention backend", but broker-owned objects have no EventStore descriptor. Per-object charges stay deterministic; only the counter's home is unnamed.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-29] in `spec-event-versioning-upcasting.md` §7.2, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Bound the C01d per-object overhead `o` exactly in both prose and model.
  evidence: D3 (EC16-4). `PublicationRetention` accepts any `overhead >= 0` (2 GiB makes every charge hold), and the prose bound ("≤1 MiB protection expansion" plus framing) is not an exact byte limit.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-27] in `spec-event-versioning-upcasting.md` §7.2, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Use physically feasible object sizes in the C01d capacity known answer and add per-kind maxima to `charge`.
  evidence: D4 (BH16-6). The known answer charges a 600 MiB and a 1,023 MiB global pin and a 300 MiB legacy side record, above the ~448 MiB C1 pin maximum and C4's 193 MiB side-record cap; `charge` has no per-kind upper bound. The ceiling arithmetic itself is unaffected.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-26] in `spec-event-versioning-upcasting.md` §7.2, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Decode the C01c configuration-reference address as a strict UTF-8 `U` value.
  evidence: D5 (EC16-6). `resolve_configuration` accepts a non-UTF-8 address such as 2,000 `0xFF` bytes, while draft §7 defines it as `U` (§4: strict UTF-8). The resolved configuration is still hash-verified; §4 `U` has no general 1,024-byte cap, so only the UTF-8 half is real.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-18] in `spec-event-versioning-upcasting.md` §7.2, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: State whether destination-configuration content must agree with outbox intent tags `0a`/`0b` or is opaque to the destination ID.
  evidence: D6 (EC16-7, BH16-12). The C01c delimiter-shift known answers reuse configuration bytes naming `pubsub`/`orders` with different component/topic pairs; the derivation is deterministic either way, but admission of a contradictory configuration is unspecified.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-17] in `spec-event-versioning-upcasting.md` §7.2, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Reject or normalize the remaining illegal HTTP field-value bytes (leading/trailing SP/HTAB, other controls, DEL, obs-text) in retained header images.
  evidence: D7 (EC16-9). Pass 15 scoped EC15-5 to CR/LF/NUL; intermediaries may strip or reject the other bytes, so a later full-byte duplicate comparison can fail depending on the hop.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-20] in `spec-event-versioning-upcasting.md` §7.2, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Align the C02 model's header-name check with RFC 9110 `tchar`, or state in the prose that decision headers use only ALPHA/DIGIT/`-`.
  evidence: D8 (EC16-10). `broker_header_image` holds a proven non-decision header such as `X_Trace` although the prose admits legal HTTP names. Pre-existing model restriction.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-21] in `spec-event-versioning-upcasting.md` §7.2, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Make the C02c decoder follow the draft §7 renderer attribute set in both modes.
  evidence: D9 (EC16-11, EC16-12, EC16-13). The model requires `ce-datacontenttype` in Binary (draft §7 carries the event content type as the outer `Content-Type`), rejects Structured `time`/`subject` (draft §7: present when signed) and never compares Binary `ce-time`/`ce-subject` with the signed body. The prose rule is deterministic; these are pre-existing model deviations.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-22] in `spec-event-versioning-upcasting.md` §7.2, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Bind effect-commit tags `03` (route-decision key hash) and `08` (provider authority) to the readback, and pin the route-decision key hash formula.
  evidence: D10 (EC16-14). `effect_hash` compares the commit's operation/transaction/result/version/ETag with the readback, matching C3's explicit list, but not tag `08` or tag `03`, whose formula is not pinned in prose. Commit UTC and readback UTC legitimately differ.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-33] in `spec-event-versioning-upcasting.md` §7.3, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Give C2 parent-member observations an identity so an identical replay after a lost acknowledgement does not consume a retry attempt.
  evidence: D11 (EC16-15). `ParentMemberChain.observe` appends every result, so replaying the same `Rejected01` counts twice toward the signed maximum and the successor then holds. Pre-existing model abstraction.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-34] in `spec-event-versioning-upcasting.md` §7.3, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Bound the C11f signed drain-head count to the range C08f can project.
  evidence: D12 (EC16-16). C11f authenticates counts up to 2^63−1 while C08f projects only ≤2^31−1; unreachable under the signed 1..64 attempt maximum.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-35] in `spec-event-versioning-upcasting.md` §7.3, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Run a single-removal kill sweep over the 6.5c embedded model's pre-existing guards and add killing vectors or remove redundant guards.
  evidence: D13 (VG16-O2, EC16-17 pre-existing members). 156 of 371 `raise Hold()`/`raise Conflict()` sites can each be removed with all families still passing (an upper bound; some are redundant), including the negative-length, header-name, unknown `ce-*`, closure-subset and absence-after-head guards. Related to the VG15-2 automation entry.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (Story 6.6 verification obligation O-04 in `spec-event-versioning-upcasting.md` §11.7, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Add a per-mutation timeout to the 6.5c mutation harness.
  evidence: D14 (EC16-18). `subprocess.run` has no timeout, so a future mutation that loops would hang instead of failing; no current mutation hangs.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (Story 6.6 verification obligation O-05 in `spec-event-versioning-upcasting.md` §11.7, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Constrain edits to the integrity script's owner/automation paths (for example by pinned blob or gitlink SHAs) without breaking closure bookkeeping.
  evidence: D15 (EC16-19, EC16-21, BH16-13). `OWNER_AUTOMATION` exempts the whole content of the ledger, sprint status, three planning documents and four gitlinks; other gitlinks and protected paths are still checked.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (Story 6.6 verification obligation O-06, focused input/approval checks (§11.7)) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Make the 6.5c integrity script fail on untracked files.
  evidence: D16 (EC16-20, BH16-13). `git diff BASELINE` ignores untracked files; the acceptance criterion already requires a clean committed tree.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (Story 6.6 verification obligation O-07, focused input/approval checks (§11.7)) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Inventory today's recoverable and exhausted `PublishFailed` writers and define their retirement or fencing, `MaxDrainAttempts` mapping and reason-code casing in the 6.5c handoff.
  evidence: D17 (BH16-2). `AggregateActor.cs:1719-1727` writes `PublishFailed` with `retryable: drainReminderArmed || recoveryEntryTracked` and `drain_publish_failed` on first failure, so `Retryable` is `false` when neither a drain reminder nor a recovery entry is tracked, and `:2912` writes the exhausted record; the candidate inventory lists only terminal `PublishFailed`, and C5's `RecoveryReasonCode="PublishFailed"` differs from the shipped snake_case codes.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-14] in `spec-event-versioning-upcasting.md` §7.1, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Model the Binary `ce-*` core headers in C01b's carrier-size family.
  evidence: D18 (BH16-4). The abstract length model requires only seven headers in both modes and identifies the attestation pair by its length tuple; the prose requires Binary's `ce-*` core headers too. Size bounds are unaffected.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (Story 6.6 verification obligation O-08 in `spec-event-versioning-upcasting.md` §11.7, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: State the final disposition (retry or quarantine) of a carrier rejected for CR/LF/NUL header values.
  evidence: D19 (BH16-18). C1 makes such a carrier `DeliveryPinConflict` and forbids retaining the value in a pin or header image, but does not say whether it reaches C4 physical quarantine; with BH15-11 deferred it may retry indefinitely or be dead-lettered silently.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-23] in `spec-event-versioning-upcasting.md` §7.2, disposition register §11.5) no longer governs Story 6.6.

## Deferred from: code review of spec-6-5c-publication-subscription-and-rollout-2.md (2026-09-29, pass 17, owner routing bar)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Settle the `EventsStored` plus `Retryable=false` public-contract break through an approved breaking-change path at AD-13 approval or the Story 6.6 compatibility gate.
  evidence: AA2 (pass 17). `PublicationRetryExhaustedHold` projects nonterminal `EventsStored` with `Retryable=false`, which `CommandStatusRecord.cs:19` and `docs/operations/drain-failure-reason-codes.md:27` define as "terminal". The design predates the pass-16 patch round; P1 only disclosed it. The frozen 6.5c "Always: preserve public compatibility" and the Epic 6 "approved migration/breaking-change path" rule cannot be met inside the documentation candidate.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-42] in `spec-event-versioning-upcasting.md` §10.2, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Model C1's canonical `destinationId` recomputation at every destination-bearing record, not only the C03e accepted-delivery keys.
  evidence: VG4, BH7 (pass 17). `compact_policy_member` (C08d), `ParentMemberChain` (C02b) and `Pin.create` (C02e) accept a display name such as `orders-destination`, and the C08d fixture uses a 1,024-byte destination that no derivation can produce (a canonical ID is 71 bytes). The C5 plan-time derivation has no vector. The prose rule is deterministic, so this is a model coverage gap outside the routing bar.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (Story 6.6 verification obligation O-09 in `spec-event-versioning-upcasting.md` §11.7, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Keep a shared retained owner attachable after a capability change of the per-object overhead `o`, for example by comparing the stored charged amount or pinning `o` per owner.
  evidence: EC11 (pass 17). `PublicationRetention.charge` compares `(kind, canonical_bytes + current o)` with the stored charge, so once `o` changes every later attach of an existing shared owner raises `Conflict` and the obligation cannot be added. The comparison predates the pass-16 patch round; adjacent to D3.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-28] in `spec-event-versioning-upcasting.md` §7.2, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Align the C1 destination-configuration hash-mismatch outcome: the prose says it "holds", the C01c model raises `Conflict`.
  evidence: BH6 (pass 17). `resolve_configuration` and `destination_id` raise `Conflict` for a reference content-hash or tag-`0e` mismatch, and the vectors assert `Conflict`, while C1 says "any hash mismatch holds before pin, send or evidence write". The sentence predates the pass-16 patch round.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-19] in `spec-event-versioning-upcasting.md` §7.2, disposition register §11.5) no longer governs Story 6.6.

## Deferred from: code review of spec-6-5c-publication-subscription-and-rollout-2.md (2026-09-29, pass 18, owner routing bar)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Define the resume protocol for a pin CAS held by `PublicationPinCapacityHold`: its durable re-attempt trigger, re-validation of claim/membership/key inputs that drift during the hold, and ordering of held CASes when capacity frees.
  evidence: D1 (pass 18; BH18-8/9/10, EC18-10/11/12). C1 says "the pin CAS resumes only after authenticated capacity readback shows room" and "retries the same exact pin bytes", but names no component or schedule that re-drives it. It does not say whether an expired claim, rotated key or changed membership during the hold means re-rendering or the downstream C2 holds. Nor does it order competing held CASes, so partially pinned commands can starve one another under a full counter. Each held outcome is deterministic (`CommandOutcomeHold`), so this is liveness, deferred under the owner's 6.5a routing bar; it is adjacent to BH15-11. A capacity retry cannot reach `PublicationRetryExhaustedHold`, because no send occurs.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-31] in `spec-event-versioning-upcasting.md` §7.2, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Make a capacity-caused `CommandOutcomeHold` distinguishable and disclosed: its wire form and reason, its public-compatibility entry at the Story 6.6 gate, its place in the BH15-13 held-command inventory, and the reply for a command whose rejection-event pin is held.
  evidence: D2 (pass 18; BH18-7/12/13, EC18-13/14). Under owner option 1 (pass 17), a pin-CAS capacity hold projects A8's existing `CommandOutcomeHold`, and the candidate adds no reason code. So a committed command held for capacity looks the same as an evidence-corruption hold, and a domain rejection whose rejection-event pin is held replies `CommandOutcomeHold`, not its pinned rejection, until capacity frees. The outcome's wire form is still the open 6.5a "six new typed outcomes are not enumerated" entry. Neither the C6 public-status paragraph nor the BH15-13 inventory entry names this post-commit cause. Deferred under the owner's 6.5a routing bar.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-16] in `spec-event-versioning-upcasting.md` §7.1, disposition register §11.5) no longer governs Story 6.6.

## Deferred from: code review of spec-6-5c-publication-subscription-and-rollout-2.md (2026-09-29, pass 19, owner routing bar)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Define the global MessageId pin's canonical record encoding, or the exact components its publication-retention charge counts.
  evidence: BH19-12 (pass 19). C1 charges each object its "exact canonical encoded byte length plus `o`", and a global pin at its exact size at the pin CAS. But neither the candidate nor draft §7 defines a record codec for the global pin: only its components have canonical bytes (`ExactCanonicalPinDigest` covers the decoded body and attestation). Implementations can count the pin's own fields (scope, digests, fingerprint, claim UTC, membership hash/revision, hashes) differently, so a nearly full counter holds at different points. Refunds return each owner's recorded amount, so counters stay consistent within a deployment. The pass-18 note already says the C02e literal pins "the model's stand-in size, not a canonical pin codec".
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-25] in `spec-event-versioning-upcasting.md` §7.2, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Add C7 provider/crash vectors for a capacity-held pin CAS: resume after capacity readback, a partially pinned command keeping its sibling charges, and the charge's atomicity with the pin CAS.
  evidence: BH19-14 (pass 19). C1 charges a global pin "atomically with that CAS and before any send". The C7 "Retry and key rotation" row asks only for the hold (no pin, send or A8 revision zero; `CommandOutcomeHold`). No row requires a crash between charge and pin install, the resume with the same pin bytes and charge followed by revision zero and the first POST pin, or a partial set whose sibling pins keep their charges. The resume vector belongs with pass-18 D1.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (Story 6.6 verification obligation O-10 in `spec-event-versioning-upcasting.md` §11.7, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: D17 addendum. The handoff's "`Status` alone carries terminality" amendment requires D17's retirement or fencing of every recoverable `PublishFailed` writer, and the Story 6.6 gate must cover C5's terminal reason code.
  evidence: BH19-15, AA19-4, EC19-9 (pass 19). Besides `AggregateActor.cs:1719-1727` and `:2912`, which D17 names, `:2701-2710` and `:2750-2759` (drain retry, `retryable: retryRemains`) and `:4416-4424` (resumed pipeline, `retryable: drainReminderArmed || recoveryEntryTracked`) also write `PublishFailed` with a computed `Retryable`. An integration that makes `Status` alone carry terminality before retiring them makes those recoverable records read as terminal. The handoff's Story 6.6 gate adds only `publication_retry_exhausted_hold` to the guide's reason-code table, while C5's terminal `RecoveryReasonCode="PublishFailed"` is also missing from it (D17's casing item).
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-14] in `spec-event-versioning-upcasting.md` §7.1, disposition register §11.5) no longer governs Story 6.6.

## Deferred from: code review of spec-6-5c-publication-subscription-and-rollout-2.md (2026-09-29, pass 20, owner routing bar)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: AA2 addendum. The `EventsStored` plus `Retryable=false` public-contract break also contradicts the `CommandStatusRecord` class summary and the command-status endpoint's OpenAPI remarks, so the approved breaking-change path must amend all four shipped surfaces.
  evidence: pass 20. The open pass-17 AA2 entry (`deferred-work.md:5134`) cites only `CommandStatusRecord.cs:19` and `docs/operations/drain-failure-reason-codes.md:27`. `CommandStatusRecord.cs:4-5` also states "Non-terminal states have null values for terminal-specific fields", while `PublicationRetryExhaustedHold` fills `Retryable` and `RecoveryReasonCode` on the nonterminal `EventsStored`. `CommandStatusController.cs:37-46` lists "**PublishFailed**: Event publication failed after retry exhaustion" among the terminal states and `EventsStored` among the in-flight ones, while the hold reports retry exhaustion as `EventsStored`. The 6.5c candidate's handoff and C6 now name all four surfaces for the Story 6.6 gate.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-42] in `spec-event-versioning-upcasting.md` §10.2, disposition register §11.5) no longer governs Story 6.6.

## Deferred from: code review of spec-6-5c-publication-subscription-and-rollout-2.md (2026-09-29, pass 21, owner routing bar)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: Second AA2 addendum. The approved breaking-change path must amend every shipped surface the 6.5c candidate's handoff and C6 now list, not the four named by the pass-20 addendum, and must also amend the fields the hold carries from the committed result. The Story 6.6 gate must also search the repository for further surfaces.
  evidence: pass 21 (AA21-1, EC21-5, BH21-5, EC21-6). C5 and the C11h vector keep the committed result's `AggregateId`, `EventCount`, `RejectionEventType`, `TimeoutDuration` and `DrainAttemptCount` on the nonterminal `EventsStored` hold. This contradicts field-level surfaces: the `CommandStatusRecord.cs:10` and `:13` parameter docs ("Completed status only", "TimedOut status only") and the `docs/reference/command-api.md:311-317` response-field table ("(Completed status only)", "(Rejected status only)"; no `retryable` or `recoveryReasonCode` row). Other surfaces still make a publication failure terminal `PublishFailed`: `CommandStatus.cs:29`, `docs/reference/command-api.md:354-365` and `:439-454`, `docs/concepts/command-lifecycle.md:195-203` and `:251`, and the generated `docs/reference/api` pages for `CommandStatus` and `CommandStatusRecord`. The pass-20 addendum's "all four shipped surfaces" is superseded by this list.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (normative rule [I-42] in `spec-event-versioning-upcasting.md` §10.2, disposition register §11.5) no longer governs Story 6.6.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5c-publication-subscription-and-rollout-2.md`
  summary: D15 addendum. The integrity script's path-list-only admission now covers the ledger, the sprint row and five gitlinks; the planning documents moved to commit attribution.
  evidence: pass 21 (BH21-9, AA21-5). D15's evidence says `OWNER_AUTOMATION` exempts "three planning documents and four gitlinks". Pass 20 split it: `BOOKKEEPING` admits the ledger, the sprint row and five gitlinks by path alone, with `references/Hexalith.Builds` added in pass 19. `OTHER_OWNER` covers the planning documents, which are now checked by commit attribution against `OTHER_OWNER_COMMITS`. D15's remaining scope is the `BOOKKEEPING` set.
  status: resolved 2026-10-09 by sprint-change-proposal-2026-10-09 (Story 6.6 pragmatic rescope): withdrawn; the cited source (Story 6.6 verification obligation O-11, focused input/approval checks (§11.7)) no longer governs Story 6.6.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5-event-versioning-and-upcasting-spec.md`
  summary: Create and run Story 6.5d. It is a focused child spec that designs, under the children's routing bar, the mechanisms Story 6.5 integration had to invent: D-RESUME publication resume and legacy status-6 resume, hold inventory and redrive, pin-capacity wait queues, legacy execution-scope claims, and the long-stream activation record, together with the exits, reason codes and capacity rules they need.
  evidence: Owner decision D-SPLIT (2026-09-30). Story 6.5 review pass 1 routed 9 bad_spec groups and 1 intent gap on integration-authored rules. After the loop-1 re-derivation, review pass 2 still found about 66 raw findings on the same mechanisms (see story-6-5-review-pass-2-findings.md). E2-34 is confirmed: `[I-45]` contradicts C5's operation-namespace closure fence. This was the historical child-specification blocker; corrected 6.5d acceptance/review now satisfies that prerequisite. Story 6.5 integration and AD-13 approval remain pending.
  status: resolved (2026-10-04): owner-approved RD1–RD4 and all RP1–RP26 corrections passed parent acceptance and focused review closure. Child execution/sprint states are done and Story 6.5 may import the candidate. Review context limitation is disclosed in the correction record. Integrated AD-13 approval and Story 6.6 authorization remain pending.

## Deferred from: code review of spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md (2026-10-01, pass 7)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md`
  summary: The typed-reminder runtime, test and guide changes made after baseline `01498ac7` have no sprint story or spec that owns them, so the defects below have no acceptance criteria to be checked against.
  evidence: Story 6.5d review pass 7 (BHR7-03). The 6.5d review diff contains reminder changes from commits `fcdae3c6`, `d0f8b241`, `6dededde`, `9efe9c6d` and `d9504aa0`. The 6.5d frozen intent forbids runtime, test and product-doc edits, and `sprint-status.yaml` has no reminder row. These changes were reviewed only incidentally, and the entries below record what that review found.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md`
  summary: A reschedule can quarantine its live replacement reminder. The old witness is kept next to its replacement, both share one effect identity, so the next load quarantines both as `stored-entry-duplicate` and convergence never recreates the replacement.
  evidence: Review pass 7 (BHR7-05, ECR7-01), high. A new schedule revision or due instant creates a new reminder name with the same effect identity (`typed-reminders.md:118`), and `EffectIdentity` leaves out revision and due time. The old witness is kept as `Retrying` with the replacement after a cancel or audit failure (`ReminderCoordinator.cs` obsolete loop near :702), or through `retainedReminderNames` in `RetireStaleAsync` (:1150). `LoadAsync` groups by `EffectId` (:1522) and quarantines both. The `stored-entry-duplicate` record then removes the name from `desired` (:621-630). No test reschedules with the same source sequence.
  status: done 2026-12-12
  resolution: Verified already fixed in commit `4339eb6aa` (`ReminderCoordinator.LoadAsync` deduplicates persisted entries by `ReminderName` only rather than `EffectId`, while retaining `stored-entry-duplicate` for duplicate persisted reminder names and authoritative stream-fold `effect-collision` checks in `ConvergeCoreAsync` and `HandleCallbackCoreAsync`), alongside existing tests `RescheduleWithSameSourceCoordinatesRecoversCancellationFailure`, `CommittedUncertainSameSourceReschedulePreservesReceiptBindings`, and `StaleWitnessWithSameSourceCoordinatesArmsReplacement`. Added missing regression coverage in `ReminderCoordinatorTests.RescheduleWithSameSourceCoordinatesRecoversAuditFailure` and `ReminderCallbackAdmissionTests.StaleWitnessWithSameSourceCoordinatesRecoversCancellationFailure` covering both due-only and revision-advancing same-source reschedules across obsolete audit failures and `RetireStaleAsync` cancellation failures.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md`
  summary: Every convergence pass re-audits, re-logs at Error level and re-cancels every stored quarantine record, which overwrites the record's original disposition time.
  evidence: Review pass 7 (BHR7-06, ECR7-03, VGR7-O3), medium. The loop at `ReminderCoordinator.cs:752-772` covers all of `quarantine`, which includes `state.Quarantine`. Each record logs `ReminderLog.Quarantined` (EventId 200207, `LogLevel.Error`) and calls `TryWriteDispositionAsync(..., now)`, which overwrites the per-subject key. Records are kept until an operator acts, so this repeats every reconciliation interval.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md`
  summary: A stored item with a blank domain and two or more entries quarantines every entry as `stored-entry-duplicate`, not through the intended `domain-invalid` callback path.
  evidence: Review pass 7 (BHR7-04, ECR7-02, VGR7-O2), medium. `TryValidatePersistedEntry` returns `effectId = string.Empty` for a blank `state.Domain` (`ReminderCoordinator.cs:481-487`). The duplicate check groups by `EffectId` (:1521-1524) without excluding empty IDs. `BlankStoredDomainIsQuarantined` seeds one entry, so it does not cover this.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md`
  summary: The repair write in `LoadAsync` can throw `state-conflict` outside `ConvergeAsync`'s fail-closed handling. The `FailedClosed` log, the discovery re-ensure and the status update are then skipped, and the reload inside the catch can replace the original reason code.
  evidence: Review pass 7 (BHR7-07), medium. `LoadAsync` ends in `PersistAsync` when it repaired anything (:1563-1565), and `PersistAsync` throws `ReminderFailClosedException("state-conflict")` (:1580-1600). The first `LoadAsync` (:140) runs before the `try`, and the one inside the catch (:165) has no handling of its own. No test fails a reload or re-index inside the catch.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md`
  summary: Permanent index conditions are treated as a transient incomplete pass. A full tenant index, or a null or mismatched candidate, keeps the reconciler on `RetryInitialDelay` cadence indefinitely. Corrupt candidates are never repaired, and the guide gives operators no action for them.
  evidence: Review pass 7 (BHR7-08, ECR7-05), medium. `ReminderReconciler.RunPassAsync` adds to `incomplete` for capacity, `candidate-missing` and `actor-id-mismatch` on every pass without pruning (:73-99). `ExecuteAsync` then picks `RetryInitialDelay` whenever `Incomplete > 0` (:140-142). The guide's health table (`typed-reminders.md:283`) gives no cause or action for these codes or for `index-registry-invalid`/`index-candidates-invalid`. Log event 200219 `SubmissionUncertain` is not documented.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md`
  summary: When the index is full, a rejected first registration is not recorded anywhere durable. Readiness returns to `Healthy` once space frees up, while that item can still not be discovered.
  evidence: Review pass 7 (BHR7-09), medium. `EnsureCandidateAsync` throws `index-capacity` (`ReminderIntentIndex.cs:52-55`). With no durable state the convergence rethrows, so recovery depends entirely on the caller redelivering. `FullTenantIndexDegradesReadinessAndStillConvergesCandidates` itself shows the item "still undiscoverable" while health is `Healthy`. Whether the producer's at-least-once delivery bounds this risk is not documented.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md`
  summary: The reason-code lists in the typed-reminders guide no longer match the coordinator.
  evidence: Review pass 7 (BHR7-10), low. The guide says `Pending` witnesses use `arm-failed` (`typed-reminders.md:292`), but a failed `Registered` audit leaves `Pending` with `audit-unavailable` (`ReminderCoordinator.cs:876-883`). `tuple-mismatch` (:1045) is missing from the quarantine code list (:316-321). The callback-admission order does not show the blank-domain step or the early `Retrying` return inside the backoff window.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md`
  summary: Discovery is kept after a successful submission until the stream drains, so every reconciliation pass rebuilds the witness and resubmits it as a receipt replay. `Submitted` counts include those replays. A failed cleanup fold on the convergence path is logged as `CallbackFailed` with the reminder name `malformed`.
  evidence: Review pass 7 (BHR7-11), medium. `ReleaseDiscoveryIfIdleAsync` keeps the candidate while the fold still reports intents (`ReminderCoordinator.cs:1455-1467`) and logs fold failures with `MalformedName` (:1449-1451). The tests assert `complete.Submitted.ShouldBe(2)` with the comment "the healthy item submits again". How long a submitted intent stays current, and so how many replays happen, is not specified.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md`
  summary: (Unverified, medium if true.) `BlankDaprApplicationIdUsesHostApplicationName` changes the process-wide `DAPR_APP_ID` while other test classes in the same assembly run in parallel and resolve the app id from it.
  evidence: Review pass 7 (BHR7-12), maybe-false. The test sets `DAPR_APP_ID` to whitespace (`EventStoreReminderCompositionTests.cs:85-95`). `EventStoreDomainServiceExtensions.cs:458` reads the same variable, and `EventStoreDomainServiceExtensionsTests.cs:636` asserts an app id. To settle it, confirm whether that assertion's host reads `DAPR_APP_ID` during the window and whether xUnit runs the two classes in parallel, or route the variable through `ResolveWorkload` without touching the environment.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md`
  summary: `EnsureCandidateAsync` treats a stored registry or candidate document whose list is null as empty, so it overwrites the corrupt document with one entry and hides the corruption.
  evidence: Review pass 7 (ECR7-06), medium. The mutators use `current?.Tenants ?? []` and `current?.Candidates ?? []` (`ReminderIntentIndex.cs:30-60`). The readers fail closed on the same documents (`index-registry-invalid`, `index-candidates-invalid`, :92-128). After that one-entry overwrite, the corruption is no longer visible to readiness, and items that were registered in the corrupt document can no longer be discovered.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md`
  summary: A `Submitted` disposition (with its effect ID and receipt) is overwritten when its retained witness is later retired as `Stale` or cancelled as obsolete under the same subject.
  evidence: Review pass 7 (ECR7-07), medium. Once a `Submitted` audit is written, a failed cancel keeps the witness `Retrying` (`ReminderCoordinator.cs:1264-1281`). After the intent leaves the fold, `RetireStaleAsync` (:1132) or the obsolete path (:704) writes another disposition under the same reminder-name subject. The per-subject key is overwritten.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md`
  summary: After an item's state is erased, a fail-closed `EnsureCandidateAsync` while the fold still reports intents is only logged, so an item with neither state nor candidate is acknowledged as a normal result.
  evidence: Review pass 7 (ECR7-09), medium. `ReleaseDiscoveryIfIdleAsync` catches `ReminderFailClosedException` from `EnsureCandidateAsync`, logs `FailedClosed` and returns 1 (`ReminderCoordinator.cs:1457-1464`). It does not rethrow even when no durable state remains, so the caller's at-least-once retry never runs.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md`
  summary: No test makes a callback or translation quarantine audit fail and then asserts the witness stays `Retrying` with `audit-unavailable`, its reminder stays armed, and the quarantine completes once writes recover.
  evidence: Review pass 7 (VGR7-01), pre-verified regression gap. `SettleAsync`'s Quarantined case (`ReminderCoordinator.cs:1284-1294`) is reached only by tests that run with disposition writes succeeding. Restoring the old unconditional quarantine-and-cancel keeps every test green.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md`
  summary: `StaleWitnessWithoutAuditIsKept` does not assert the persisted retry state (`Retrying`, `audit-unavailable`, `Attempts == 1`) or one unresolved item in readiness.
  evidence: Review pass 7 (VGR7-02), pre-verified regression gap. Putting back the old branch, which leaves the witness `Armed` with no reason and 0 unresolved, still passes the test (`ReminderCallbackAdmissionTests.cs:86-104`).
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md`
  summary: No test checks that a quarantine-evidence or actor-collision audit that failed during an outage is written as `Quarantined` once writes recover.
  evidence: Review pass 7 (VGR7-03), pre-verified regression gap. `QuarantineAuditFailureRetainsOriginalWitness` (`ReminderCoordinatorTests.cs:755`) never reads the record's disposition after recovery, and `ActorCollisionIsQuarantined` (:1214) never reads the actor-collision disposition. Going back to auditing only new records keeps every test green.
  status: open

## Deferred from: code review of spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md (2026-10-01, pass 8)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md`
  summary: Two verified reminder-runtime defects were rejected in review passes 5 and 7 rather than deferred, so no ledger entry tracks them. One is an unchecked `Attempts` increment (ECR5-07/ECR7-10). The other is a corrupt-state quarantine that never restores a lost discovery index (ECR5-08).
  evidence: Review pass 8. ECR7-10 is medium. `ReminderCoordinator.cs` still increments `Attempts` unchecked at :720, :745, :881, :1141, :1180, :1297 and :1317 (`entry.Attempts + 1`). A value at `int.MaxValue` wraps negative, and the next load rejects it. ECR5-08 was high at the pass-5 checkpoint: the callback normalizes corrupt state to retained quarantine, then audits or cancels its last reminder without restoring a lost discovery index. The reminder code changed after that checkpoint, so re-verify ECR5-08 at HEAD before acting on it. Both are pre-existing, and the frozen 6.5d intent excludes runtime edits.
  status: open

## Deferred from: code review of spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md (2026-10-03, focused post-simplification pass)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md`
  summary: The 6.5d executable specification `6-5d-simplification/verify.py` is not run by any automatic CI or test path, so edits to it, `known-answers.json`, `obligations.md` or the imported candidate can break it unnoticed (FW1).
  evidence: Focused review 2026-10-03 (Verification Gap layer). A search for `6-5d-simplification`, `verify.py` and `6-5d-hold` across `.github/`, `tests/`, `.props`, `.targets`, `.ps1`, `.sh`, `.py` and `.json` matched only the `sprint-status.yaml` row. 6.5d forbids test and CI edits. Story 6.5 integration must wire the verifier in or carry an explicit re-run gate.
  status: open
- source_spec: `_bmad-output/implementation-artifacts/spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md`
  summary: A drain-limit resume may re-arm members that already have definitive class-02/03 failures, because status precedence row (4), active drain-limit, shadows row (5), terminal_evidence_hold, and drain-only resume invokes every current unresolved member (FW2). Maybe-false; medium if true.
  evidence: Focused review 2026-10-03 (Blind Hunter). Candidate D3/D4 (:48, :58, :70). The ordering is pre-existing in archive D3.1. To settle it, check whether 6.5c C2/C5 lets an active drain-limit record coexist with a definitive class-02/03 member, and whether drain-only resume must exclude such members.
  status: resolved (2026-10-03): candidate D9 explicitly imports existing C2 class-02/03 and accepted-member permanent fences; drain-limit status cannot authorize a forbidden send. Protected 6.5c C2 requires every prior chain to end in class-01 retryable Rejected before a subsequent attempt/send ID, and its C5 retry policy prohibits attempts after definitive terminal rejection while class-03 is zero-attempt permanent nonadmissibility. Integration must retain these existing predicates and qualify them in the D9 provider gate; no new policy or provider proof is inferred. The original maybe-false evidence remains above for history.

## Deferred from: code review of spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md (2026-10-04, recovery-build review)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-5d-hold-lifecycle-resume-and-legacy-admission-2.md`
  summary: Invariants added by the recovery build have no owning refusal case, so removing any of them leaves `verify.py` green (RW1). They are `registry-count-readback`/`registry-scope-readback`, `cursor-envelope-bound`/`cursor-position`, `capsule-prior-chunk`, `execution-identity`/`execution-progress`/`predecessor-generation` and `intent-binding`/`intent-phase`.
  evidence: Recovery-build review 2026-10-04 (Blind Hunter + Verification Gap) of `ab11c86a..bf11765c`. Guard-removal mutants at `6-5d-simplification/verify.py:346-357`, `:396-398`, `:1025-1031` and `:1111` pass the full suite. Deferred because owner decision FD1(a) chose a bounded behavior set rather than per-guard coverage; the persisted-intent behavior these guards back is exercised end to end at `verify.py:1424-1429`. Guards that back named fixes or the FD1 list are tracked separately as patches RP16/RP17.
  status: open

## Deferred from: code review of spec-6-1-folded-snapshot-frozen-spec.md (2026-10-04)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-folded-snapshot-frozen-spec.md`
  summary: `epics.md` Story 6.1 "Current reconciliation" still says Story 6.1 is backlog and `spec-folded-snapshot.md` is absent, although the artifact exists with normative digest `0b456b5f…` and a named approval.
  evidence: `_bmad-output/planning-artifacts/epics.md:4273` at `2242ad55`. Story 6.2 dependency inspection reads this record, and `epic-6-context.md` blocks treating 6.2 as authorized until it is reconciled. `sprint-change-proposal-2026-09-23.md` item 4 already proposes the correction; it was not applied. Deferred because the fix edits a planning spec, and the 6.1 digest may change if the 2026-10-04 review decisions reopen the normative body.
  status: open
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-folded-snapshot-frozen-spec.md`
  summary: The Admin actor-state inspector returns raw aggregate event keys (`{actorId}:events:{N}`) to Admin, so raw event payloads reach a support surface.
  evidence: `src/Hexalith.EventStore.Admin.Server/Services/KnownActorTypes.cs:31` lists the key; `DaprInfrastructureQueryService.ReadActorStateKeyAsync` returns the stored JSON value and its byte size. Owner decision D5 (2026-10-04) limits Story 6.2 to redacting the snapshot key. Deferred because event-key redaction is Epic 7 Admin hygiene, outside folded-snapshot scope.
  status: open
## Deferred from: Story 6.6 event evolution implementation

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation.md`
  summary: Story 6.6's M1 allow-listed registry, sealed dependency closure, fingerprints, and executable upcast/downserialize chain are not implemented.
  evidence: The current diff adds bounded upcaster/downserializer interfaces and payload primitives but no registry, codec resolver, or execution path; the approved M1 task requires all of them. Story 6.6 remains in review and incomplete.
  status: open
- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation.md`
  summary: Story 6.6 writer negotiation and the remaining evolution consumers still require qualified production wiring.
  evidence: Under the Dapr-only amendment, pinned command replay and manual snapshot reconstruction now use the shared Dapr logical reader. V2 and evolved domain routes remain fenced; production upcaster/validator binding, projection, publication, subscription and diagnostics integration are still open. Logical actor readback supplies no physical-byte or historical-generation receipt.
  status: open

## Deferred from: Dapr infrastructure boundary reconciliation

- source_spec: `_bmad-output/implementation-artifacts/spec-dapr-infrastructure-boundary-planning-reconciliation.md`
  summary: Unverified medium: qualify actual Dapr actor-cache behavior for Story 6.6 metadata rechecks.
  evidence: Both readers reuse IActorStateManager; upstream SDK 1.17.9 returns tracked successful values. Demonstrate a supported actor/failover metadata change without a corresponding tracker update and verify the reader result before declaring stale-read failure.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-dapr-infrastructure-boundary-planning-reconciliation.md`
  summary: Clear distinct plaintext protection output before releasing the Story 6.6 reader reservation.
  evidence: The shared reader is now reachable from pinned command replay and manual reconstruction. It clears distinct provider plaintext in its finally block on success, refusal and cancellation; owned reconstruction copies are charged and cleared on range disposal, while command replay creates no discarded domain copies. Regression: DistinctProviderPlaintextIsClearedWhileTheDomainCopyLivesUntilRangeDisposal.
  status: done 2026-10-05

- source_spec: `_bmad-output/implementation-artifacts/spec-dapr-infrastructure-boundary-planning-reconciliation.md`
  summary: Resize or transfer readable-output reservations after Story 6.6 unprotection resolves actual ownership.
  evidence: DaprLogicalEventReader.cs:105 retains 64 MiB while EventLogicalViewResolver and EventUpcastChainExecutor allocate two further copies. A valid 22 MiB no-op payload charges 130.5 MiB while actual private payload copies total 66 MiB; Blind 3 and Edge 1 confirm this medium runtime defect.
  resolution: The 2026-10-05 [repair evidence](evidence/story-6-6/verification-2026-10-05-v1-intake-and-compatibility.md) records exclusive resolver-to-executor ownership transfer, down-only reservations after provider return, passing 22/64 MiB no-op and 22 MiB distinct-output controls, clearing and zero retained budget. Typed ingress and provider-internal allocations remain unqualified; this closes the demonstrated redundant-copy accounting defect only.
  status: done 2026-10-05

- source_spec: `_bmad-output/implementation-artifacts/spec-dapr-infrastructure-boundary-planning-reconciliation.md`
  summary: Unverified medium: assess cross-page metadata generation identity before integrating Story 6.6 paging.
  evidence: ReadPageAsync accepts expected head/floor and DaprLogicalEventPage omits ETag. Establish an active multi-page caller and a supported same-head/floor generation transition to determine whether inconsistent generations can actually be accepted.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-dapr-infrastructure-boundary-planning-reconciliation.md`
  summary: Make the Story 6.6 V2-fence preflight reject disabled executable fences hidden behind matching comment text.
  evidence: A parent process-private probe changed metadataVersion == 2 to == 3 and prefixed a fence-shaped comment; scripts/verify-event-evolution.py still returned passed/fenced. The actual runtime fence and evidence bytes were preserved; this medium verifier issue is outside the planning intent.
  resolution: The 2026-10-05 [repair evidence](evidence/story-6-6/verification-2026-10-05-v1-intake-and-compatibility.md) records comment/literal blanking, adjacent executable admission checks and refusal of conditional compilation. Timed comment, block-comment, string, disabled-condition and preprocessor mutants all reject. This remains a conservative source policy, with no semantic or activation authority.
  status: done 2026-10-05

- source_spec: `_bmad-output/implementation-artifacts/spec-dapr-infrastructure-boundary-planning-reconciliation.md`
  summary: Bound the Story 6.6 application-storage symbol scan claim and cover factory-created database calls.
  evidence: A parent process-private probe with DbProviderFactories.GetFactory, inferred CreateConnection and Open passed scripts/verify-event-evolution.py. Its regex misses that actual provider-call pattern; 3.17 already owns final evaluated/HTTP/credential inventory and declared analysis limits.
  resolution: The final 2026-10-05 [refusal checkpoint](evidence/story-6-6/verification-2026-10-05-v1-intake-and-compatibility.md#final-local-refusal-checkpoint) adds DbProviderFactories to the lexical denylist and rejects the exact GetFactory/inferred CreateConnection/Open mutant at application-storage-boundary in a ten-second subprocess. All eleven mutations pass. The script explicitly disclaims complete semantic/static/SQL/runtime inventory; Story 3.17's broader inventory remains separate.
  status: done 2026-10-05

- source_spec: `_bmad-output/implementation-artifacts/spec-dapr-infrastructure-boundary-planning-reconciliation.md`
  summary: Prove fresh activation/rehydration in the Story 6.6 restart live evidence.
  evidence: DaprEventEvolutionLogicalReadbackLiveSidecarTests restarts the primary while its replica remains active; post-restart proxies may route to the remaining actor owner. Current persisted readback does not identify a freshly rehydrated owner. This medium live-proof gap is outside the planning intent.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-dapr-infrastructure-boundary-planning-reconciliation.md`
  summary: Add Story 6.6 metadata admission/snapshot regression coverage through the logical reader API.
  evidence: Reader tests use short metadata with Extensions=null; removing the 512 KiB admission calls would leave them passing. Cover fixed-field/extension limits, provider non-invocation, callback isolation, snapshot failure and reservation cleanup. Blind 9 and Gap 1 share this medium test gap.
  resolution: The final 2026-10-05 [refusal checkpoint](evidence/story-6-6/verification-2026-10-05-v1-intake-and-compatibility.md#final-local-refusal-checkpoint) records 24 passing reader tests without skips. Oversized fixed fields/extensions refuse before callbacks, callback mutation cannot replace the private snapshot, and an enumerator throws after one copied entry while 512 KiB is charged; the exact exception is preserved, provider calls remain empty and budget returns to zero.
  status: done 2026-10-05

- source_spec: `_bmad-output/implementation-artifacts/spec-dapr-infrastructure-boundary-planning-reconciliation.md`
  summary: Unverified medium: establish bounded ordinary-lane termination for the Story 6.6 live scenario.
  evidence: The new scenario creates proxies without explicit request/scenario deadlines, unlike fixture warm-up. Verify default SDK timeout/retry behavior and placement/sidecar failure termination; no genuinely unbounded call was demonstrated.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-dapr-infrastructure-boundary-planning-reconciliation.md`
  summary: Verify explicit Story 6.6 infrastructure overrides exclude all default candidate ports.
  evidence: DaprTestInfrastructurePortsTests covers Parse only; neither it nor the successful native run detects defaults appended after an override. Exercise ReadCandidates with unavailable overrides/reachable defaults or assert the entire override-only candidate list. Gap 2 is a pre-verified medium test gap.
  status: open

## Deferred from: Shared Story 6.6 reader implementation

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-2.md`
  summary: Route projection dispatch through the shared Story 6.6 evolution reader.
  evidence: Split from the 2117-token Story 6.6 spec so this change can stay on the shared reader plus replay and reconstruction.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-2.md`
  summary: Verify publication and subscription carriers before marker or handler work.
  evidence: Split from the 2117-token Story 6.6 spec so this change can stay on the shared reader plus replay and reconstruction.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-2.md`
  summary: Show support-safe stream version and typed failure diagnostics.
  evidence: Split from the 2117-token Story 6.6 spec so this change can stay on the shared reader plus replay and reconstruction.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-2.md`
  summary: Unverified medium: compare Story 6.6 logical page ETags across a multi-page range.
  evidence: Each page compares its own before/after ETag, and no same-head/floor generation change between pages was demonstrated. Settle it with an active range longer than one page where metadata ETag changes while head and floor stay equal.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-2.md`
  summary: Story 6.6 split ledger rows omit status and use absolute source paths.
  evidence: The affected split/review rows now carry explicit status and repository-relative source paths under Story 6.6 or reconciliation headings.
  status: done 2026-10-05

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-2.md`
  summary: Unverified medium: Story 6.1 post-upgrade verifier can mis-order subsecond timestamps and collapse duplicate event keys.
  evidence: `utc()` now emits microseconds and the runner maps events by key. Re-run `test_writer_quiescence_compares_subsecond_timestamps` and a duplicate-key inventory to settle the claimed false result. This is the Story 6.1 evidence runner, not the replay reader.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-2.md`
  summary: Story 6.1 evidence validator replaces IndexError and StopIteration with the exception type name.
  evidence: `validate()` catches those types and raises `Invalid evidence:` plus the type name, discarding the original message. The runner is outside the replay reader.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-2.md`
  summary: Story 6.1 wire validation accepts a receipt that omits its contract type.
  evidence: The runner compares `r.get("type", contract)` with the expected contract, so a missing type matches. This is the Story 6.1 evidence runner.
  status: open

## Deferred from: code review of spec-6-6-event-versioning-and-upcasting-implementation-2.md (2026-10-05)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-2.md`
  summary: Route Admin stream reconstruction (state-at, bisect, blame, step, sandbox) through the shared Story 6.6 evolution reader.
  evidence: Review of `65ac85a2`. `AdminStreamQueryController` still passes typed event lists to `DaprAggregateStateReconstructor.ReconstructAsync` at seven call sites, while the actor's command and manual-snapshot paths use `DaprProductionLogicalEventReader` for a pinned domain. This is pre-existing and out of slice scope: stream diagnostics stay on their current code until the split diagnostics spec lands. The commit message's "replay and reconstruction share one Dapr reader" does not cover these sites.
  status: open
- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-2.md`
  summary: Unverified medium: `ReconstructAddressedAsync` does not re-check the metadata ETag across a multi-page range.
  evidence: Review of `65ac85a2`. `EventStreamReader` ends with `RequireUnchangedMetadataAsync`, but `ReconstructAddressedAsync` relies only on per-page before/after checks. This duplicates the two open cross-page ETag rows above. Settle them together by showing a supported same-head, same-floor ETag change within one actor turn across more than 256 events.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-2.md`
  summary: Bind allow-listed production upcasters and registered schema/identity validators to the caller pin.
  evidence: FromCallerPin deliberately binds an empty upcaster map and a no-op validator. Required hops fail closed, and zero-hop schema/identity validation remains skipped. This binding seam is blocked on trusted loader and catalog closure; a verified effective domain route and fleet qualification are required before enabling evolved input or V2 writes.
  status: open

## Deferred from: replay-reader independent review (2026-10-05)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-2.md`
  summary: Stop Story 6.1 wire probing immediately after an unsupported contract result and verify the executed path.
  evidence: BH-R1/EC-R2/VG-R2: Runner.wire invokes later supported probes before checking unsupported results, but the unsupported probe creates no output. A process-local reviewer reproduction raised FileNotFoundError. This earlier runner is unchanged by the replay-reader repair.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-2.md`
  summary: Validate fixture identity and completed wire-step bindings even when Story 6.1 reports an unsupported contract.
  evidence: BH-R3: the unsupported branch in validate_operations skips fixture_input and completed-step type/hash bindings. The incompatible label grants no qualification, but evidence attribution can be substituted. Earlier Story 6.1 code remains preserved.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-2.md`
  summary: Make the Story 6.1 verifier control invocation reproducible with available, documented fixture and workspace prerequisites.
  evidence: BH-R5: python3 -m unittest discover -s _bmad-output/implementation-artifacts/evidence/6-1-p1r-3110/verification -p test_run_verification.py -q ran 116 tests with 4 failures and 62 errors in this checkout. Missing attempt-10 identity artifacts and umbrella-layout/acceptance dependencies block reproduction; this is not a replay-reader test gate.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-2.md`
  summary: Preserve the legacy compiled UnpublishedEventsRecord constructor and Deconstruct signatures in the publication-recovery change.
  evidence: BH-R6: adding optional positional CausationId replaces the prior 12-argument constructor and generated 12-output deconstructor. Compiled callers can fail despite JSON deserialization compatibility. The earlier publication change is unchanged here and excluded from the replay-reader frozen intent.
  resolution: The 2026-10-05 [repair evidence](evidence/story-6-6/verification-2026-10-05-v1-intake-and-compatibility.md#package-and-already-compiled-consumer-evidence) records restored twelve-member overloads and an unchanged already-compiled consumer executed against both current Release and final packaged Server bytes. Removing either member independently produces MissingMethodException in a timed fresh process; CausationId JSON round trips also pass. This closes the exact prior-record ABI defect, not the broad API/wire/fleet compatibility matrix.
  status: done 2026-10-05

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-2.md`
  summary: Qualify and correct conservative readable-output reservation accounting in the shared evolution primitive.
  evidence: BH-R7: a retained 64 MiB provider reservation plus resolver/executor copies charges about 130.5 MiB for a 22 MiB no-op payload whose private copies total about 66 MiB. This pre-existing reservation and production reachability remain unchanged by this repair; all ceilings remain enforced.
  resolution: The 2026-10-05 [repair evidence](evidence/story-6-6/verification-2026-10-05-v1-intake-and-compatibility.md) records the same repaired accounting and passing large-payload/cleanup controls as the earlier reservation row. Provider reservations remain conservative before invocation and shrink only after actual ownership is known; existing ceilings remain enforced. Typed ingress and provider-internal allocation qualification remain open.
  status: done 2026-10-05

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-2.md`
  summary: Add discriminating metadata-admission and private-extension-snapshot controls for the shared evolution primitive.
  evidence: BH-R9: the current short/null-extension fixtures would survive removal of the existing 512 KiB admission or snapshot isolation. Cover oversized fixed fields/extensions, callback mutation and cleanup after snapshot failure; these guards were not changed in this repair.
  resolution: The final 2026-10-05 [refusal checkpoint](evidence/story-6-6/verification-2026-10-05-v1-intake-and-compatibility.md#final-local-refusal-checkpoint) covers fixed-field/extension limit refusal, callback isolation and partial-snapshot exception cleanup through the reader API, with provider non-invocation and zero retained budget. All 24 reader tests passed without skips; broader raw-property-presence and consumer qualification remain open.
  status: done 2026-10-05

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-2.md`
  summary: Move the publication-recovery DrainProofEvent test helper into its own C# file.
  evidence: BH-R11b: the nested helper exists in the earlier unchanged EventDrainRecoveryTests change. The shared baseline requires one C# type per file; the correction belongs to that publication-recovery work, which this replay intent excludes.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-remediation-runtime.md`
  summary: Validate snapshot-aware direct hydration tail continuity and advertised head before domain callbacks.
  evidence: Pre-existing rehydrator accepts sequences [1,3] and a single event with CurrentSequence=20; reviewer probe /tmp/p1r-blind-probe-n5ou1_06 reproduces both. Captured baseline has the same absent admission; production actors use EventStreamReader.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-remediation-runtime.md`
  summary: Bind direct command hydration envelope tenant/domain/aggregate identity to the command before domain callbacks.
  evidence: Pre-existing ProcessAsync admits another tenant and aggregate; reviewer probe /tmp/p1r-blind-probe-n5ou1_06 reproduces this. Neither baseline processor passes command identity to the rehydrator; production actor reads by command identity.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-remediation-runtime.md`
  summary: Reject null entries consistently in enumerable command hydration.
  evidence: Pre-existing enumerable rehydrator skips null and applies valid surrounding entries; reviewer probe /tmp/p1r-blind-probe-n5ou1_06 reproduces [valid,null,valid]. Baseline branch also skips null.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-remediation-runtime.md`
  summary: Reject negative direct replay targets with the existing typed scalar refusal.
  evidence: LegacyReplayInput is unchanged from the captured baseline and UpToSequence=-1 produces Succeeded with initial state; reviewer probe /tmp/p1r-blind-probe-n5ou1_06 reproduces this.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-remediation-runtime.md`
  summary: Preserve cancellation when an aggregate termination getter cancels the request and throws.
  evidence: EventStoreAggregate is unchanged from the pre-build inventory; /tmp/p1r-edge-probe-3zjmiual reproduces InvalidOperationException after token cancellation at IsTerminated.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-remediation-runtime.md`
  summary: Test the BoundedV1DomainResultProducer private-copy scratch admission boundary independently of encoded-size limits.
  evidence: Verification-gap review read the producer suite and extension router/endpoint tests. Forty-two versus forty-three one-MiB serialized events isolates the 128-MiB scratch boundary; existing 100-event refusal already exceeds encoded size. Producer/test hashes match pre-build user work.
  status: resolved (2026-10-07): Story 6.6's dedicated scratch-admission theory passes 42 one-MiB serialized events and refuses 43 before a sentinel serializer callback, while the real wire admission accepts both maximum-size images. Original source bytes and detached successful output are checked. An isolated removal of only the scratch guard preserves the 42-event pass and kills the 43-event refusal assertion; the full Debug/source DomainService suite passes 494 tests. Evidence: evidence/story-6-6/verification-2026-10-07-bounded-v1-scratch-admission.md. This resolves local guard coverage only; application declarations, M1–M8 acceptance and readiness remain open.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-remediation.md`
  summary: Add a single-page behavioral regression for metadata changing only after catalog callbacks in the concurrent Story 6.6 logical event reader.
  evidence: Verification review showed existing head/ETag fixtures refuse before callbacks, while the two-page production fixture can refuse at the next page; replacing the final validation with an unchecked read leaves those assertions satisfied. Verify SourceHeadChanged, callbacks, unchanged stored bytes and zero remaining budget for equal first/second and changed third observations. Runtime edits are excluded by the approved preparation/process-control intent.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-remediation.md`
  summary: Add an HTTP composition regression exercising the real retained-history controller, source reader and client for the concurrent runtime work.
  evidence: Verification review found only direct source-reader tests and a client response handler that supplies its own expected route/response; changing the controller route leaves that verification passing. Exercise MVC routing and assert head, retained events and excluded positions using the actual client. The controller is from the external commit and runtime edits are excluded by this approved slice.

- source_spec: `_bmad-output/implementation-artifacts/spec-bounded-v1-producer-scratch-admission.md`
  summary: Extend M8 bounded V1 scratch verification with exact-capacity and finer accounting controls.
  evidence: BH-1: the passing 42/refused 43 one-MiB cases kill complete scratch-guard removal but neither lies exactly at 128 MiB, so changing the comparison from > to >= or omitting small per-event charges can survive. Derive independent exact/adjacent-capacity controls and targeted accounting mutations before claiming exhaustive M8 allocation qualification. The local guard-removal prerequisite is complete; production source remains unchanged.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-5-5-internal-and-domain-service-trust-boundary.md`
  summary: Protect the EventStore gateway's own Dapr subscription and actor routes with the sidecar app-channel policy, as the domain-service SDK now does.
  evidence: Story 5.5 review D-1 (BH-6, R2-BH-1), high. `src/Hexalith.EventStore/Program.cs:47-48` maps `MapSubscribeHandler()` and `MapActorsHandlers()` with no authorization and the gateway has no fallback policy, so anything reaching the app port can call AggregateActor, ETagActor or projection actor methods. This predates Story 5.5 and is not in its diff. The gateway is not a domain-service host, so it is outside the story's route-inventory scope.

- source_spec: `_bmad-output/implementation-artifacts/spec-5-5-internal-and-domain-service-trust-boundary.md`
  summary: Stop peer Dapr service invocation from reaching sidecar-channel-only routes (pub/sub subscriptions, /dapr/subscribe, actor routes) with nothing but the receiver's own app-channel token.
  evidence: Story 5.5 review D-2 (BH-7, EC-1, R2-BH-2), medium. The receiving sidecar adds `dapr-api-token` to every inbound call, including `/v1.0/invoke/<app>/method/<subscription-route>` from any app the Dapr ACL admits, so forged domain-event deliveries pass `RequireEventStoreSidecarChannel()`. These routes were fully anonymous before Story 5.5. Possible fixes: require publisher provenance for domain-event deliveries, or deny sidecar-channel requests carrying `dapr-caller-app-id` once Dapr's header behavior for pub/sub and actor deliveries is verified.

- source_spec: `_bmad-output/implementation-artifacts/spec-5-5-internal-and-domain-service-trust-boundary.md`
  summary: Run the Tenants source-mode authorization tests (TenantsGlobalAdministratorVerifierTests, TenantQueryHandlerGlobalAdminClaimTests) in a blocking CI lane against the source-built EventStore SDK.
  evidence: Story 5.5 review D-3 (VG-8), medium. EventStore CI runs no Tenants tests apart from `TenantsApiLaunchSettingsTests`, and Tenants CI builds in package mode, which needs an EventStore DomainService release first. The fix edits `.github/workflows/ci.yml`, an OQ8 worktree-hashed gate input, so it needs coordinated gate handling.

- source_spec: `_bmad-output/implementation-artifacts/spec-5-5-internal-and-domain-service-trust-boundary.md`
  summary: Confirm that admin authority read from the global-administrators read model cannot bring back the 'No visible tenants' failure through an empty or lagging projection.
  evidence: Story 5.5 review D-4 (EC-19), maybe-false; medium if true. Story 5.5 removed the wire-claim authorization path in Tenants query handlers and the domain-service boundary, so global-administrator authority now comes only from the eventually consistent read model. To settle it, run Tier-3 and confirm the projection is populated right after `BootstrapGlobalAdmin` and that a freshly bootstrapped administrator lists tenants.

- source_spec: `_bmad-output/implementation-artifacts/spec-5-5-internal-and-domain-service-trust-boundary.md`
  summary: Make the Tenants global-administrator bootstrap credential work with non-Keycloak OIDC authorities and enforce HTTPS before sending the administrator password.
  evidence: Story 5.5 review D-5 (R2-BH-9, R2-EC-15), medium. `TenantBootstrapCredentialProvider` keeps the earlier bootstrap's hard-coded Keycloak path `{authority}/protocol/openid-connect/token`, the ROPC password grant, and no HTTPS check, all moved from `TryAcquireAccessTokenAsync`. Authorities such as Entra, Okta or Auth0 return 404 there, or have ROPC disabled, so the documented production bootstrap is never sent. Discover the endpoint from `/.well-known/openid-configuration` and require HTTPS outside Development, or define an operator bootstrap path.

- source_spec: `_bmad-output/implementation-artifacts/spec-5-5-internal-and-domain-service-trust-boundary.md`
  summary: Add a test that a configured EventStore:ProjectionChanges:AllowedPublishers list is honored: the configured publisher accepted, the default eventstore rejected.
  evidence: Story 5.5 review D-6 (R2-VG-3), low. No test sets `AllowedPublishers`; the `unauthorized-publisher` scenario covers only the default `["eventstore"]`, so a regression that ignores the configured list goes unnoticed. Today only EventStore publishes, and only in symmetric non-production pub/sub mode, so there is no in-repo consumer of the configured path yet.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-secret-scan-evidence-exemption.md`
  summary: Classify unified-diff evidence in SecretsProtectionTests by each hunk's target path, so captured source diffs need no per-file scan exemptions.
  evidence: IsRecognizedSourceExpression applies C# runtime-expression rules by file extension, so a captured C# CancellationToken construction is a literal inside a .diff but passes in its live .cs file. GetEffectiveSourcePath already remaps Markdown fences. ExplicitEvidenceArtifactPathPattern now carries three evidence exemptions, and the 6-1-p1r-remediation capture exemption could be removed after this fix.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-secret-scan-evidence-exemption.md`
  summary: Add a `text eol=lf` rule for the hash-bound 6-1-p1r-remediation (and 6-1-p1r-qualification) evidence packets.
  evidence: `git ls-files --eol` reports `attr/text=auto` for evidence/6-1-p1r-remediation/source-candidate.diff, unlike the story-1-21, 3-13, 3-14, 3-15 and 4-15 packets. A core.autocrlf checkout would fail the packet's `sha256sum --check SHA256SUMS`; the scan binding normalizes CRLF only to tolerate this. `.gitattributes` is a sealed gate input, so the change needs its own gate-hash handling.


- source_spec: `_bmad-output/implementation-artifacts/spec-gh-33497282544-fix-ci-cd-and-release.md`
  summary: Preserve no-lifecycle/no-install execution at the relocated trusted-publishing npm boundary.
  evidence: release.yml uses npm ci before signature verification and npx semantic-release; assess the missing-executable case before grading its unverified installation risk.

- source_spec: `_bmad-output/implementation-artifacts/spec-gh-33497282544-fix-ci-cd-and-release.md`
  summary: Provide hosted coverage for the excluded heavyweight container provenance methods.
  evidence: ci.yml excludes the HeavyweightContainerPublish trait; real multi-RID and missing-provenance checks have no replacement hosted lane.

- source_spec: `_bmad-output/implementation-artifacts/spec-gh-33497282544-fix-ci-cd-and-release.md`
  summary: Align event-evolution local-guard CI with the Release/package dependency baseline.
  evidence: event-evolution-local-guards.yml uses Debug and external project references in CI.

- source_spec: `_bmad-output/implementation-artifacts/spec-gh-33497282544-fix-ci-cd-and-release.md`
  summary: Bound isolated package consumer subprocesses before shared CI test shards.
  evidence: validate-consumer-package-references.py run helper has no timeout and can delay every later shard until job timeout.

- source_spec: `_bmad-output/implementation-artifacts/spec-gh-33497282544-fix-ci-cd-and-release.md`
  summary: Retain compiled-consumer diagnostics from hosted CI.
  evidence: The event-evolution-compatibility job writes logs under runner.temp but has no artifact upload.

- source_spec: `_bmad-output/implementation-artifacts/spec-gh-33497282544-fix-ci-cd-and-release.md`
  summary: Preserve partial compiled-consumer output on timeout.
  evidence: verify-event-evolution-compiled-consumer.py writes logs only after subprocess completion; TimeoutExpired bypasses the log write.

- source_spec: `_bmad-output/implementation-artifacts/spec-gh-33497282544-fix-ci-cd-and-release.md`
  summary: Verify descendant cleanup for timed-out local guard subprocesses (medium, unverified).
  evidence: A process-tree reproduction is needed to establish surviving compiler/runtime descendants after subprocess.run timeout.

- source_spec: `_bmad-output/implementation-artifacts/spec-gh-33497282544-fix-ci-cd-and-release.md`
  summary: Strengthen structural and executable coverage of relocated trusted-publishing guards.
  evidence: TrustedPublishingReleaseTests uses string checks and does not execute the local publication freeze script; an inverted comparator can authorize a disabled flag without coverage detecting it.


### DW-539: Preflight complete bmad-loop bookkeeping subjects before staging

origin: bmad-build review of _bmad-output/implementation-artifacts/spec-fix-bmad-loop-commitlint-compatibility.md, 2026-10-08
location: bmad_loop/verify.py:commit_paths
severity: medium
reason: The unmodified helper stages operands before its git commit invokes the hook; an invalid dynamic subject can fail after staging. Add a repository-aware preflight with retained successful validation evidence without weakening hooks.
status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-fix-bmad-loop-commitlint-compatibility.md`
  summary: Preflight complete bmad-loop bookkeeping subjects before staging
  evidence: The unmodified helper stages operands before its git commit invokes the hook; an invalid dynamic subject can fail after staging. Add a repository-aware preflight with retained successful validation evidence without weakening hooks.

### DW-540: Handle long story identifiers in bmad-loop bookkeeping headers

origin: bmad-build review of _bmad-output/implementation-artifacts/spec-fix-bmad-loop-commitlint-compatibility.md, 2026-10-08
location: bmad_loop/engine.py:declared deferred-work closure
severity: medium
reason: STORY_RE accepts a 170-character slug that produces a 217-character declared-ID closure header. chore and build have equal length, so the hotfix preserves this pre-existing violation of the repository 200-character limit.
status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-fix-bmad-loop-commitlint-compatibility.md`
  summary: Handle long story identifiers in bmad-loop bookkeeping headers
  evidence: STORY_RE accepts a 170-character slug that produces a 217-character declared-ID closure header. chore and build have equal length, so the hotfix preserves this pre-existing violation of the repository 200-character limit.

### DW-541: Use conventional fallback subjects when the bmad-loop commit template is empty

origin: bmad-build review of _bmad-output/implementation-artifacts/spec-fix-bmad-loop-commitlint-compatibility.md, 2026-10-08
location: bmad_loop/engine.py:_base_commit_message; bmad_loop/sweep.py:_commit_message
severity: medium
reason: The original empty-template defaults emit story/sweep headers rejected by commitlint. This workspace currently has a nonempty configured template, so the default-path problem is outside the restored bookkeeping hotfix.
status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-fix-bmad-loop-commitlint-compatibility.md`
  summary: Use conventional fallback subjects when the bmad-loop commit template is empty
  evidence: The original empty-template defaults emit story/sweep headers rejected by commitlint. This workspace currently has a nonempty configured template, so the default-path problem is outside the restored bookkeeping hotfix.

### DW-542: Report failed Git publication after bmad-loop operator confirmation

origin: bmad-build review of _bmad-output/implementation-artifacts/spec-fix-bmad-loop-commitlint-compatibility.md, 2026-10-08
location: bmad_loop/cli.py:_land_confirmation
severity: medium
reason: The unchanged handler swallows GitError and prints confirmation completion even when records remain unpublished. The corrected operator type passes current commitlint, but other hook/repository failures can still be hidden.
status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-fix-bmad-loop-commitlint-compatibility.md`
  summary: Report failed Git publication after bmad-loop operator confirmation
  evidence: The unchanged handler swallows GitError and prints confirmation completion even when records remain unpublished. The corrected operator type passes current commitlint, but other hook/repository failures can still be hidden.

- source_spec: `_bmad-output/implementation-artifacts/spec-bump-dotnet-10-0-400-builds-and-packages.md`
  summary: Resolve the existing Tenants published-package compatibility failure for its administrator verifier APIs.
  evidence: SDK 10.0.401 package-mode Server.Tests build fails CS0246 for IDomainServiceAdministratorVerifier and DomainServiceAdministratorClaim; the governed EventStore DomainService 3.115.0 package lacks the current source APIs, while the clean source-mode build passes. The mismatch predates this SDK documentation resume; publication is outside its authorization.

- source_spec: `_bmad-output/implementation-artifacts/spec-bump-dotnet-10-0-400-builds-and-packages.md`
  summary: Disposition the existing standalone package-observation props in maintained consumer-authority validation without modifying sealed evidence or hiding executable overrides.
  evidence: Full SDK 10.0.401 Contracts MTP run passes 2272 tests but SharedConsumerAuthorityValidatorPassesForEveryTrackedMsBuildSurfaceAsync fails on the five previously tracked declarations in evidence/6-1-p1r-31150-published-run/preflight/package-observation/Directory.Packages.props; the raw validator reports 57 historical probe/evidence findings without the existing maintained exemptions.

- source_spec: `_bmad-output/implementation-artifacts/spec-bump-dotnet-10-0-400-builds-and-packages.md`
  summary: Verify the concurrent bmad-loop commitlint compatibility task retains a reproducible migration-subject execution harness.
  evidence: Unverified medium finding from the blind reviewer: that concurrent spec cites a temporary /tmp harness and a retained result JSON; the other task's final harness/instructions would settle whether the reproduction path survives temporary-file removal. No concurrent task files were modified by the SDK review.

- source_spec: `_bmad-output/implementation-artifacts/spec-gh-33497282544-fix-ci-cd-and-release.md`
  summary: Tighten scalar NuGet version metadata recognition in the secret scanner.
  evidence: The upstream regex accepts empty/prerelease numeric-leading-zero labels and overflowing components that NuGet rejects; IsNuGetVersion is unchanged by this repair, and malformed metadata can inherit the exemption.
- source_spec: `_bmad-output/implementation-artifacts/spec-gh-33497282544-fix-ci-cd-and-release.md`
  summary: Bound the generated API smoke AppHost token command.
  evidence: scripts/generated-api-smoke-preflight.sh invokes aspire resource sample-api issue-smoke-token without a deadline; a stalled connection can hang the otherwise bounded smoke diagnostic.
- source_spec: `_bmad-output/implementation-artifacts/spec-gh-33497282544-fix-ci-cd-and-release.md`
  summary: Bypass HTTPS proxies for credential-bearing loopback smoke requests.
  evidence: The generated API smoke curl options use -k and allow inherited HTTPS proxy settings; a proxy without loopback exclusion can intercept the local bearer request.
- source_spec: `_bmad-output/implementation-artifacts/spec-gh-33497282544-fix-ci-cd-and-release.md`
  summary: Assert release step presence before testing relative order.
  evidence: TrustedPublishingReleaseTests compares IndexOf values without requiring the first revalidation step name to exist; deleting that name returns -1 and still passes the ordering assertion.

- source_spec: `spec-update-latest-packages-and-aspire.md`
  summary: Verify representative Azure integration registration and publishing-model behavior for external Aspire consumers (unverified medium compatibility concern).
  evidence: The package refresh compiled and loaded public integration types and ran the local topology; no failing external Azure path was reproduced. A concrete supported consumer reproduction and an offline model test or authorized live service check would settle the concern.

## Deferred from: code review of spec-5-2-admin-endpoint-authorization-and-tenant-filters.md (2026-10-08)

- Repeated `tenantId` query values are joined with commas and fail closed. The baseline `AdminTenantAuthorizationFilter` already compared `queryValue.ToString()`, so a repeated matching key is rejected. This chunk preserved that comparison.

### DW-543: Consolidate the gateway correlation-ID predicate with the AD-32 rule

status: done 2026-11-23
origin: bmad-review of Story 6.6 (epics.md), 2026-10-09
severity: low
archived: 2026-11-23

- source_spec: `_bmad-output/planning-artifacts/epics.md` (Story 6.6)
  summary: Consolidate the gateway correlation-ID predicate with the AD-32 rule
  evidence: CorrelationIdMiddleware.IsValidIdentifier uses ^[a-zA-Z0-9]([a-zA-Z0-9-]*[a-zA-Z0-9])?$ with a 128-character limit; AD-32 (architecture.md) defines 1-128 ASCII alphanumeric or hyphen characters with no anchor rule.

## Deferred from: implementation of spec-8-4-compatibility-readers-and-mixed-history-routing.md (2026-10-09)

### DW-544: Give identity-history records an explicit route, or keep them outside the router, when Story 8.7 wires it in

origin: implementation of spec-8-4-compatibility-readers-and-mixed-history-routing (2026-10-09)
location: src/Hexalith.EventStore.PayloadProtection/PayloadCompatibilityClassifier.cs:ClassifyEvent; src/Hexalith.EventStore.Server/Security/RetainedIdentityHistorySourceReader.cs:96
source_spec: `spec-8-4-compatibility-readers-and-mixed-history-routing.md`
severity: medium
reason: `RetainedIdentityHistorySourceReader` accepts stored events in the `json`, `json+pdenc-v1`, and `json+identity-history-v1` formats. The Story 8.4 router has no identity-history route. It treats `json+identity-history-v1` as a non-reserved custom format. Under a missing or unprotected carrier the record passes through byte for byte. Under an exact v2 or Parties v1 carrier it is `BytesMetadataMismatch`; under a known scheme outside its allowlist it is `MalformedMetadata`; only an unknown protected scheme gives `ProviderOpaqueUnsupportedOperation`. Neither outcome was designed for identity-history records. When Story 8.7 wires the router into the Server read paths, it must either add an explicit, tested identity-history route or keep those records on their existing reader outside the router. It must not let them fall through to the custom-format pass-through. Story 8.4 does not touch Server code.
status: open
- source_spec: `_bmad-output/implementation-artifacts/spec-8-4-compatibility-readers-and-mixed-history-routing.md`
  summary: Before Story 8.7 wires the compatibility router into Server read paths, scan stored legacy `json`/`json-redacted` events and legacy snapshots for records outside the core JSON bounds (duplicate member names, more than 65,536 nodes, more than 16 MiB, depth above 64, invalid UTF-8).
  evidence: Story 8.4 review pass 1 (BH6/EC10/EC11, medium, unverified). Per the epics "valid bounded bytes" rule, `PayloadCompatibilityClassifier.ClassifyEvent`/`ClassifySnapshot` classify such records as `BytesMetadataMismatch`. Today's readers (System.Text.Json defaults) accept duplicates and large node counts. A stream holding one such event would therefore stop at it, and such a legacy snapshot would be retained but never deletable (replayed on every load). A scan of stored history settles whether any exist.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-4-compatibility-readers-and-mixed-history-routing.md`
  summary: Before Story 8.7 Server wiring, inspect stored plain `json` and `json-redacted` history for ordinary fields named `$enc` that the compatibility router would classify as protected markers.
  evidence: Story 8.4 review pass 2 (BH2, medium, unverified). The approved format-and-shape matrix rejects a plain record containing `$enc` as `BytesMetadataMismatch`; whether such a field exists in retained history is unknown. A stored-data inventory would settle whether replay can encounter it.

## Deferred from: code review of spec-8-4-compatibility-readers-and-mixed-history-routing.md (2026-10-09, pass 3)

- source_spec: `_bmad-output/implementation-artifacts/spec-8-4-compatibility-readers-and-mixed-history-routing.md`
  summary: When `Payload Protection / payload-protection` becomes a required check, also raise its `--minimum-expected-tests 324` floor so it covers the Story 8.4 compatibility cases.
  evidence: Story 8.4 review pass 3 (VG4). The lane passes 618 tests, 261 of them in the three `Compatibility*Tests` classes, and the 357 cases that predate 8.4 already clear 324. If those classes stopped being discovered, the lane would stay green. This extends the existing Story 8.3 entry for the required check. Story 8.4's frozen boundaries forbid editing `payload-protection.yml`.
- source_spec: `_bmad-output/implementation-artifacts/spec-8-4-compatibility-readers-and-mixed-history-routing.md`
  summary: Reconfirmed (EC5/EC7): legacy `json`/`json-redacted` events and legacy snapshots beyond the core JSON bounds become `BytesMetadataMismatch`.
  evidence: Story 8.4 review pass 3 reproduced the stop with a 70,000-element legacy array. The existing pass-1 entry above (stored legacy-history bounds scan before Story 8.7) covers it, so no new work is needed.

## Deferred from: code review of spec-8-4-compatibility-readers-and-mixed-history-routing.md (2026-10-10, pass 9)

- source_spec: `_bmad-output/implementation-artifacts/spec-8-4-compatibility-readers-and-mixed-history-routing.md`
  summary: When Story 8.7 passes live request tokens into the compatibility router, pin the v1 legacy-reader foreign-cancellation filters at `PayloadCompatibilityRouter.cs:401` (event) and `:519` (snapshot) with a live, uncancelled caller token and a reader that throws `OperationCanceledException` carrying an already-cancelled foreign token, expecting `RegisteredV1` / `ProviderUnavailable`.
  evidence: Story 8.4 review pass 9 (VG1, BH1, low, optional). `V111_ReaderForeignCancellation_MapsToProviderUnavailableAsync` throws a token-less exception with `CancellationToken.None`, and no v1 snapshot test throws a foreign cancellation. At `:401`, `when (cancellationToken.CanBeCanceled)` and `when (oce.CancellationToken.IsCancellationRequested)` pass 635/635; at `:519` those two mutants and removing the filter also pass. With live tokens, a stray cancellation inside the parties-pdenc-v1 reader could then abort a stream or snapshot load instead of returning `ProviderUnavailable`. The pass-7 fix closed the same gap for the v2 snapshot deserializer filter at `:479`.

## Deferred from: Story 6.6 review of concurrent Story 8.4 changes (2026-10-10)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-3.md`
  summary: Connect the Story 8.4 payload compatibility router to a production event and snapshot read path.
  evidence: Review of the shared baseline-to-current diff found `PayloadCompatibilityRouter` referenced only from Story 8.4 tests; no runtime caller was found.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-3.md`
  summary: Provide a production-accessible legacy payload reader contract and implementation for the Parties V1 route.
  evidence: `ILegacyPayloadReader` is internal and only a test fake implements it, so a separate Parties package cannot supply the reader described by Story 8.4.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-3.md`
  summary: Protect caller-owned ciphertext bytes from mutation by a Story 8.4 legacy reader.
  evidence: `PayloadCompatibilityRouter` passes the original byte array to the reader; a mutating reader can alter that buffer before the router returns.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-3.md`
  summary: Bound Dapr state I/O in the Story 8.4 deletion actor completion hooks.
  evidence: `DeletionConsumptionActor` awaits completion-hook state calls without an outer deadline, so an unfinished call can block the actor after its entry timeout.

## Deferred from: code review of spec-6-6-event-versioning-and-upcasting-implementation-3.md (2026-10-10)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-3.md`
  summary: Optional — when no upcaster step runs, deliver a known version-1 event to projection handlers under its stored `EventTypeName` instead of the resolved CLR full name.
  evidence: Story 6.6 code review (Auditor 11, low, outside the ACs). `EventPayloadEvolutionRegistry.ReadCore` returns `terminal.FullName` for every known type (`EventPayloadEvolutionRegistry.cs:152`), and `DomainProjectionDispatcher.UpcastRequest` copies that name into the DTO. Only stored short names or aliases differ; payload bytes are unchanged.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-3.md`
  summary: Optional — add an upgrade note that test substitutes of `IDomainProjectionHandler` must configure `Project(ProjectionRequest, CancellationToken)`.
  evidence: Story 6.6 code review (Blind 10, low, outside the ACs). The new default interface method is intercepted by NSubstitute/Castle proxies, so a substitute configured only on `Project(ProjectionRequest)` returns null, and the endpoint maps that to 404. `ProjectionRebuildProductionHarness` had to be rewritten for this. Real implementations behave unchanged.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-event-versioning-and-upcasting-implementation-3.md`
  summary: Optional — give each event in `ProjectionEventWireBuilderTests.CreateEnvelope` a distinct ULID `MessageId`.
  evidence: Story 6.6 code review (Edge 25, low, outside the ACs). Commit `7e8ad7d0` replaced `message-{n}` with the constant `01ARZ3NDEKTSV4RRFFQ69G5FAV` (`ProjectionEventWireBuilderTests.cs:107`), although its message claims distinct IDs. The three-event batches therefore cannot detect per-event `MessageId` mix-ups.

- source_spec: `spec-6-6-event-versioning-and-upcasting-implementation-3.md`
  summary: Shared projection rebuild should report the last durable accepted count after a later accumulate failure.
  evidence: The pre-existing generic dispatcher catch returns count zero after an earlier aggregate was accepted; a new upcast failure can reach the same catch. A rebuild protocol correction must read and report the persisted session state.

## Deferred from: Story 6.2 review of concurrent changes (2026-10-11)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Permit the Tenants API's authorized command invocation through production Dapr access control.
  evidence: `deploy/dapr/accesscontrol.yaml` allows `tenants-api` only `GET /ready`, while `TenantBootstrapHostedService` in the Tenants submodule invokes EventStore `POST api/v1/commands` through Dapr with a delegated human credential; this ACL change is independent of Story 6.2.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Align the module manifest's app-channel token configuration key with the runtime environment variable.
  evidence: The new module manifest declares `EventStore:AppChannelToken`, while `DaprAppChannelSecurity` reads `APP_API_TOKEN`; this manifest change is independent of Story 6.2.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Represent EventStore's domain and tenant topic naming accurately in the module manifest.
  evidence: The new manifest fixes `eventstore-events`, while `NamingConventionEngine.GetPubSubTopic` uses `{domain}.events` or `{tenant}.{domain}.events` and registration allows overrides; this manifest change is independent of Story 6.2.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Distinguish a standalone P1R refusal probe from an operation guarded by that refusal in published evidence.
  evidence: `p1r_published_executor.py` calls the probe's `admit` mode for refused cases, and that mode does not route a protected historical operation through a runtime guard; the P1R evidence change is independent of Story 6.2.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Bound process-page event serialization before allocating its full byte array.
  evidence: `CheckpointedProcessRunner.ValidatePage` calls `JsonSerializer.SerializeToUtf8Bytes` before `MaxEventBytes`; this is Epic 8 process work outside Story 6.2.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Reconcile the module manifest dead-letter strategy with deployed pub/sub configuration.
  evidence: The manifest declares `deadLetter.strategy` as `none`, while shipped Dapr pub/sub files enable dead-letter routing; the manifest change is separate from folded snapshots.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Bound owner-sidecar actor-state reads before parsing large snapshot values for Admin inspection.
  evidence: `ReadAsStringAsync` already reads the entire value before Story 6.2 redaction parses it; a large legacy snapshot can multiply allocations, and the unbounded read predates this story.

## Deferred from: code review of spec-6-2-folded-snapshot-implementation.md (2026-10-12, chunk 2)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Detect PascalCase legacy `DomainServiceCurrentState` snapshots before treating them as folded state.
  evidence: `SnapshotEnvelopeInspector` reads envelope fields case-insensitively, but `IsDomainServiceCurrentState` matches ordinal camelCase `currentSequence` and `events`, so a legacy snapshot written with PascalCase actor JSON options would rehydrate as an empty state plus the tail. This is pre-existing (the domain-side detector was already camelCase) and needs custom actor JSON options; no repository host configures them. A fix would renegotiate HX-FS-V1 §5.3.

## Deferred from: Story 6.2 proof-closure split (2026-10-12)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation-2.md`
  summary: Run the folded-snapshot compatibility harness as a blocking NuGet-mode CI job.
  evidence: Split from the 2369-token Story 6.2 proof-closure spec so the in-CI unit proofs can land first; the harness and its `ci.yml` job can ship without those test repairs.
  status: resolved (2026-10-12) — Story 6.2: the workflow job is present, actionlint passed, and the published/current harness passed twice.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation-2.md`
  summary: Persist and reload one qualified folded snapshot through a real Dapr sidecar.
  evidence: Split from the 2369-token Story 6.2 proof-closure spec; the LiveSidecar reload can follow the in-CI qualification proofs and does not block them.
  status: resolved (2026-10-12) — Story 6.2: LiveSidecar test passed 1/1 with a durable sequence-11 snapshot and snapshot-plus-tail rehydration after restart.

## Deferred from: Story 6.2 in-CI proof split (2026-10-12)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation-2.md`
  summary: Prove folded-snapshot capture limits, qualification, and the parser decoded-size bound.
  evidence: Split from the 2063-token in-CI proof spec so the Server actor and read proofs can land first; these DomainService and parser tests do not need that actor suite.
  status: resolved (2026-10-12) — Story 6.2: Contracts 2/2, DomainService 21/21, and Server parser 35/35 focused tests passed.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation-2.md`
  summary: Pin Admin snapshot evidence values and prove wire-level snapshot profile delegation.
  evidence: Split from the 2063-token in-CI proof spec; the Admin inspector pins and the `includePostCommandState: false` plus 3-arg invoker tests each live in their own test class and can ship separately.
  status: resolved (2026-10-12) — Story 6.2: Admin inspector 27/27 and Server wire/delegation matrix passed.

## Deferred from: Story 6.2 actor-proof split (2026-10-12)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation-2.md`
  summary: Prove folded-snapshot byte identity across three event prefixes and a large indented payload.
  evidence: Split from the 1660-token Server proof spec so the actor decision proofs can land first; `SnapshotManagerTests` and `FoldedSnapshotParityTests` do not need those actor tests.
  status: resolved (2026-10-12) — Story 6.2: byte-identity 2/2 passed for 1, 100, and 1,000 event prefixes and large indented refusal.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation-2.md`
  summary: Enumerate every `IDomainServiceInvoker.InvokeAsync` overload against the metadata-parameter allowlist.
  evidence: Split from the 1660-token Server proof spec; the `DomainServiceIsolationTests` scan does not depend on the actor decision proofs.
  status: resolved (2026-10-12) — Story 6.2: SEC-1 signature scan passed in the focused Server matrix.

## Deferred from: code review of spec-6-2-folded-snapshot-implementation.md (2026-10-12, gap review)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Close the five chunk-2 proof items that no Story 6.2 split owns: capture from a snapshot-plus-tail JSON `DomainServiceCurrentState` pre-state, stale typed `TryGetStateAsync<SnapshotRecord>` stubs in `SnapshotManagerTests`, a raw-byte parity compare in `FoldedSnapshotParityTests`, the V5 counts reported through `Console.WriteLine`, and `NUGET_PACKAGES` isolation in `tools/folded-snapshot-compatibility/run.sh`.
  evidence: These chunk-2 `[Review][Patch]` items remain open at `cf43d21a`; `883db9fe` touched none of those files, and the 2026-10-12 split entries above cover only the harness CI job, LiveSidecar reload, capture limits and qualification, Admin pins and delegation, byte identity, and the `InvokeAsync` scan. Story acceptance still depends on them.
  status: resolved (2026-10-12) — the five fixes are in the Story 6.2 review patch; focused DomainService and Server event tests, the full project suites, and the isolated NuGet-mode compatibility harness passed.

## Deferred from: Story 6.2 independent review (2026-10-12)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Bound actor snapshot-state reads and object-to-JSON conversion for oversized stored values.
  evidence: `SnapshotManager.ReadSnapshotCoreAsync` requests the entire actor state value and serializes non-JSON cached objects before a size check; this behavior predates the current review patch and needs a read/storage contract for legacy keys.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Detect PascalCase legacy DomainServiceCurrentState snapshots before treating them as folded state.
  evidence: `SnapshotEnvelopeInspector.IsDomainServiceCurrentState` still uses ordinal camelCase property lookup while the envelope reader is case-insensitive. A change would renegotiate the approved HX-FS-V1 section 5.3 boundary for custom actor JSON options.

## Deferred from: Story 6.2 resumed review (2026-10-12)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Preserve scoped process adapters until timed-out read workers finish.
  evidence: `ProcessReconciler.RunPassAsync` disposes its scope while `ProcessReadDeadline` allows its catalog worker to continue; R3-BH4 is separate process work.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Verify control-read progress while all process adapters synchronously block.
  evidence: R3-BH5 is medium and unverified: both adapter/control reads use Task.Run despite separate semaphores. A sixteen-adapter synchronous blocking test with a control-read deadline must establish actual starvation.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Align bound stream-proof aggregate ID admission with the canonical 256-character limit.
  evidence: `BoundStreamReadProof.ValidScope` caps IDs at 200 while `AggregateIdentity` admits 256; R3-BH6 excludes otherwise valid 201–256-character streams in separate gateway work.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Admit rebuild-transport event count and decoded bytes before full materialization.
  evidence: `DomainProjectionRebuildTransport.ResolveAsync` deserializes the complete array before MaxRebuildEventCount; R3-BH7 is separate projection work.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Provide finite retention for projection rebuild plans on non-expiring stores.
  evidence: `SavePlanAsync` falls back to ordinary save and ReclaimAsync retains the plan; R3-BH8 permits permanent plan retention without IReadModelExpiringStore.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Repair process transition preparations abandoned before the source CAS.
  evidence: `UpdateOwnedAsync` persists a transition token first, while FinishObservationAsync removes only a matching durable source token; an already observed caught-up source may leave completion blocked after a crash. R3-BH9 is separate process work.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Exercise gateway-issued stream proof forwarding at the stream-controller consumer.
  evidence: R3-VG1 found no test supplying IEventStoreGatewayStreamReadProofSource: gateway tests accept unconditional success and controller tests insert their own proof, so deleting issuance/header forwarding stays green.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Verify marked safe domain denials through invoker and terminal actor processing.
  evidence: R3-VG2 found no denial exception, header or terminal reason references in tests; deleting recognition turns folders authorization denial into infrastructure handling.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Map safe domain denial exceptions to their intended API HTTP statuses.
  evidence: `SubmitCommandHandler` reconstructs DomainServiceSafeDenialException, but no typed registered handler accepts it and GlobalExceptionHandler returns 500; R3-VG3 loses 401/403/404/503 in separate authorization work.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Preserve the published three-argument EventStoreGatewayClient constructor.
  evidence: R3-VG4/R4-BH1: replacing it with four optional arguments removes the former CLR signature and can throw MissingMethodException in existing compiled consumers.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Preserve the original FencedCommandEnvelope positional constructor and deconstruction.
  evidence: R4-BH2: a third positional receipt member replaces the old two-argument constructor and two-output Deconstruct in separate signed-authority work.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Establish finite Dapr deadlines for manual snapshot commit verification without losing committed truth.
  evidence: R4-BH4 is medium and unverified: non-cancelable save/witness calls are intentional, and dotnet-inspect confirms only their optional token API. A stalled actual sidecar/provider test must establish whether transport deadlines allow an indefinite hold before selecting a bounded completion protocol.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Bind privileged owner-query permissions to both domain and query type.
  evidence: R4-BH5: QueriesController matches AllowedQueries by QueryType only, then installs prevalidated authorization for the signed requested domain; a different domain exposing that name can receive the privileged route.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Domain-separate bound stream, query and command proof signatures.
  evidence: R4-BH6: query and command helpers reuse BoundStreamReadProof with a request digest as aggregate ID and no purpose discriminator; a stream proof for the same digest matches their verification schema.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Authorize polling for bound-workload submissions lacking tenant/domain JWT bindings.
  evidence: R4-BH7: SubmitBoundWorkload accepts unbound workloads but returns a status URL whose GetWorkloadStatus requires both bindings, preventing the accepted caller from polling.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Correct self-referential API key placeholders in mirrored Playwright agent examples.
  evidence: R4-BH10: API_KEY=${API_KEY} in .env.example yields a literal or empty value with common dotenv loaders; this correction edits agent-context resources and is outside the runtime story.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Exercise successor support-boundary measurement through real validation.
  evidence: R4-VG1: tests handcraft successor tables and mock validation; no owned test calls measure_successor_support_table or measure-boundary. Removing the measured refused treatment leaves all eleven SupportBoundaryTests green but produces an invalid owner boundary.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Bound shared aggregate replay response buffering before deserialization.
  evidence: R5-BH3: DaprAggregateStateReconstructor uses default buffered SendAsync followed by ReadFromJsonAsync before the manual candidate size check. The shared transport is unchanged since the story baseline; a separate bounded replay response/resource contract must cover ordinary Admin reconstruction as well as manual snapshots.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Verify authenticated human authority through controller, idempotency admission, handler signing, and invoker transport.
  evidence: R5-VG2: HumanAuthorityReceiptCodecTests construct authority/receipts directly; no test proves authenticated controller capture and receipt issuance against the final admitted command identity through the domain-service request. Removing controller capture leaves the existing helper tests green. This is separate signed-authority work.

## Deferred from: code review of spec-6-2-folded-snapshot-implementation.md (2026-10-12, final acceptance chunk 1)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Settle the shared-projection source write intent only after the actor batch commits.
  evidence: AggregateActor.cs:1505-1529 calls CompleteWriteAsync after PersistEventsAsync stages events but before SaveStateAsync; if PersistEventsAsync throws, the intent is never completed, and the cleanup path reuses a possibly canceled token. Introduced by cf43d21a shared-projection work, outside Story 6.2.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Settle the erasure fence intent when validation fails after BeginWriteAsync.
  evidence: AggregateActor.cs:2277 begins the erasure intent, and later inventory or pending-work validation can throw before CompleteWriteAsync at :2403; a retry uses a new nonce and intent. Introduced by cf43d21a, outside Story 6.2.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Replace the hard-coded folders domain in safe-denial recognition with a declared domain capability.
  evidence: DaprDomainServiceInvoker.cs:118 maps marked denials only when command.Domain equals "folders", so a safe denial from any other domain dead-letters. Introduced by 8eec9712 signed-authority work.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Prevent the default six-argument IDomainServiceInvoker overload from silently dropping the human-authority receipt.
  evidence: IDomainServiceInvoker.cs:27 delegates to the five-argument overload without humanAuthorityReceipt, and FakeDomainServiceInvoker does not override it, so a custom invoker loses the receipt with no error. Introduced by 8eec9712 signed-authority work.

## Deferred from: Story 6.2 independent review, iteration 2 (2026-10-12)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Validate malformed shared-projection transport parts before storage.
  evidence: R6-BH3: null Header or ProjectionTypes reaches dereferences/collection construction outside the endpoint's ProjectionDispatchValidationException catch; independent shared-projection work.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Align prerelease P1R successor input and support-table admission.
  evidence: R6-BH4: 3.121.0-rc.1 can omit tag_builds_commit during validate_inputs but reaches direct indexing in successor support-table validation and raises KeyError; independent P1R tooling.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Bound human-authority receipt issuance consistently with verification.
  evidence: R6-BH6: Issue accepts arbitrarily large subject/permission inputs while TryVerify rejects receipts above 16,384 characters; independent signed-authority work.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Clear private decoded signing-key copies after human-authority HMAC use.
  evidence: R6-BH7: ReadKey produces byte arrays retained through normal completion/failure without zeroing in Issue/TryVerify; independent signing-key lifetime hygiene.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Split shared-projection production types into their own C# files.
  evidence: R6-BH10: SharedProjectionSourceWriteFence.cs contains options, interface and implementation, and SharedProjectionSourceRosterActor.cs has additional types, contrary to the one-type-per-file baseline; independent shared-projection work.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Prove bound gateway resource-proof expiration at the exact boundary.
  evidence: R6-VG1: existing proof tests use fresh issuance and changed fields; none exercises a valid signed proof at or after expiration, so removing the expiry predicate leaves them green; independent gateway verification.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Admit actual protected snapshot representation input before built-in encoding when enabling real protection providers.
  evidence: R8-BH3: SnapshotManager encoder scratch uses the original folded-state ceiling, while a protection provider can return a larger string/object before protected envelope serialization. The configured no-op returns the admitted fold; real provider/ciphertext integration requires a reviewed input bound independent of plaintext output sizing under the separate Epic 8 scope.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Bound synchronous delegation-provider and submitter calls in the process runner.
  evidence: R8-BH8: CheckpointedProcessRunner.WithDeadline invokes operation(deadline.Token) before attaching WaitAsync; an implementation blocking before returning a Task can hold reconciliation beyond OperationTimeout. This is independent process work.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Include returned process-effect collection access and copying inside translation deadline and cancellation handling.
  evidence: R8-BH9: CaptureEnvelopeAsync awaits the bounded translator then reads translated.Count and enumerates outside the deadline with no caller-cancellation observation during copying; a blocking/lazy returned collection can hold the independent runner.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Enforce process effect limits against the number actually yielded by a translator collection.
  evidence: R8-BH10: CaptureEnvelopeAsync compares only translated.Count with MaxEffectsPerEnvelope, then adds every enumerated distinct effect until the byte ceiling. An inconsistent/changing IReadOnlyList can bypass the count limit in this independent process path.

## Deferred from: code review of spec-6-2-folded-snapshot-implementation.md (2026-10-13, maintainer acceptance chunk 1)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Re-check the execution fence before completing a command on a domain-service safe denial.
  evidence: AggregateActor.cs:1450 catches DomainServiceSafeDenialException and calls CompleteTerminalAsync, which saves the terminal state and idempotency record without EnsureExecutionFenceAsync; the no-op path at :1472 re-checks first, so an executor that lost its fence during the domain call can still record the denial. Introduced by 8eec9712 signed-authority work, outside Story 6.2.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Record a denial disposition, not NoOp, when a trusted-effect command receives a safe denial.
  evidence: CompleteTerminalAsync (AggregateActor.cs:6677-6682) always stages TrustedEffectDisposition.NoOp when effectAdmission is set, and the safe-denial catch at :1450 passes effectAdmission, so an authorization denial is recorded as accepted without events. Introduced by 8eec9712 signed-authority work, outside Story 6.2.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Validate SharedProjectionSourceCaptureOptions.EnabledDomains at startup.
  evidence: ServiceCollectionExtensions.cs:126-128 calls ValidateOnStart() with no validator registered, and SharedProjectionSourceWriteFence.cs:15-16 matches EnabledDomains with StringComparer.Ordinal, so a blank, padded or differently cased entry silently disables the mandatory source write fence for that domain. Introduced by cf43d21a shared-projection work, outside Story 6.2.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Add actor-level tests for the command-path shared-projection source write fence.
  evidence: AggregateActor.cs:1511-1543 brackets PersistEventsAsync with BeginWriteAsync/CompleteWriteAsync for enabled domains, but the only fence test (TrustedEffectJointOffboardingTests.FencedErasureRetainsAuthoritativeGlobalTombstonePosition) drives erasure; deleting either command-path call or the fence-failure cleanup keeps every test green. Introduced by cf43d21a shared-projection work, outside Story 6.2.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Confirm whether a 503 safe denial should be a terminal idempotent rejection (unverified; medium if true).
  evidence: DaprDomainServiceInvoker.cs:116-127 maps 401/403/404/503 with the denial header to DomainServiceSafeDenialException, and the actor completes it terminally with an idempotency record, so a transient domain outage marked as a denial permanently rejects that message ID. Settle by confirming whether the signed-authority design intends 503 as a uniform terminal denial. Introduced by 8eec9712, outside Story 6.2.

## Deferred from: code review of spec-6-2-folded-snapshot-implementation.md (2026-10-13, maintainer acceptance chunk 2)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation.md`
  summary: Document the shared-projection source capture settings, the projection-workers switch and the rebuild-part endpoint.
  evidence: ServiceCollectionExtensions.cs:127 binds `EventStore:SharedProjectionSourceCapture` (which enables the mandatory source write fence), ServiceCollectionExtensions.cs:204 reads `EventStore:Projections:WorkersEnabled`, and EventStoreDomainServiceRoutes.cs:27 maps `/project/rebuild/part/v1`. None of these appears under `docs/`, so operators cannot discover them. Introduced by cf43d21a/0c748708, outside Story 6.2.

## Deferred from: code review of spec-6-2-folded-snapshot-implementation-2.md (2026-10-14)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation-2.md`
  summary: Add actor-level tests for the source write fence in `ProcessCommandCoreAsync` and for the `DomainServiceSafeDenialException` catch.
  evidence: no test in tests/ calls `BeginWriteAsync`/`CompleteWriteAsync` through `ProcessCommandAsync`, and `rg DomainServiceSafeDenial tests` is empty; deleting either block keeps the suite green.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation-2.md`
  summary: Unverified medium: fence intent may stay open when persist/save throws after Begin; pruning removal in `RearmOutstandingPublicationsAsync` may let dead entries consume the probe budget.
  evidence: AggregateActor.cs:1537-1572, 2308-2443, 4135-4220; settle by tracing the throw path and the activation budget.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-2-folded-snapshot-implementation-2.md`
  summary: `MaximumProtectedEnvelopeBytes` default lowered to 1 MiB + 4096 (commit 1738fff4); protected near-limit states silently skip automatic snapshots. Also: manual `RetainedFloor == currentSequence + 1` is admitted (AggregateActor.cs:2523), unverified.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-projection-cost-and-sequence-guard-implementation.md`
  summary: Unverified potential high: determine whether an owning actor serializer/provider can retain uncounted raw metadata padding or unknown properties.
  evidence: The typed IActorStateManager seam does not expose the cited raw storage body. A permitted serializer/provider reproducer is needed to establish whether those bytes exist and count under the approved logical-body budget; no direct-provider bypass is authorized.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-projection-cost-and-sequence-guard-implementation.md`
  summary: Repair the external process renewal fixture continuation race.
  evidence: The same-DLL complete Domain cohort failed Fired before the queued source-release continuation set it; the narrow unchanged test and later complete runs passed. Preserve the failed and passing frames and coordinate the assertion with actual continuation completion without weakening persisted-state assertions.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-projection-cost-and-sequence-guard-implementation.md`
  summary: Keep ProcessReadDeadline callers bounded when provider cancellation callbacks block.
  evidence: The deadline catch synchronously invokes work.Cancel; a noncooperative provider callback can block the waiting continuation indefinitely. External recovery code is unchanged by Story 6.4; R2-B1/R2-E2 and later repeats share this root cause. Directly linking the provider token also lets a provider callback block caller.Cancel and host shutdown; isolate both cancellation paths.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-projection-cost-and-sequence-guard-implementation.md`
  summary: Bind all translator-visible envelope evidence in the external retained process digest.
  evidence: CheckpointedProcessRunner retains a digest omitting timestamp/global position/correlation/causation/user/protection metadata although translators receive the full envelope. Same identity and payload with changed omitted metadata can reuse retained effects without conflict.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-projection-cost-and-sequence-guard-implementation.md`
  summary: Enforce persisted shared projection control-index capacity before discovery fanout.
  evidence: ReadAvailableTenantsAsync uses structural ValidateState without MaxTenants, MaxReceipts or serialized-state limits, then schedules tombstone reads for every persisted tenant. Corrupt oversized registries bypass writer-only limits.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-projection-cost-and-sequence-guard-implementation.md`
  summary: Add abandoned-provider and reconstructed-coordinator tests for discovery admission lifetime.
  evidence: Pre-verified gap: immediate in-memory tests never retain provider work after timeout or reconstruct the coordinator; prematurely releasing the lifetime reservation would evade the assertions.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-projection-cost-and-sequence-guard-implementation.md`
  summary: Independently fail each required release proof in the release workflow tests.
  evidence: The fake gh result is uniform for CI, P1R and Commitlint. A reproduced break after successful CI passes current tests while skipping the two additional proofs; tests must distinguish and deny each missing workflow proof.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-projection-cost-and-sequence-guard-implementation.md`
  summary: Retain reminder catalog scope until timed-out provider work actually finishes.
  evidence: ReminderReconciler uses a pass-owned using scope while ProcessReadDeadline may return before a noncooperative catalog ListAsync completes, disposing dependencies still used by the abandoned work.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-projection-cost-and-sequence-guard-implementation.md`
  summary: Validate reminder indexed-continuation components before persisting a failed candidate cursor.
  evidence: After actor identity mismatch the code still writes the original candidate.ActorId into indexedAfter. Empty/separator-bearing corrupt values can persist a cursor rejected on every later pass and starve healthy candidates.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-projection-cost-and-sequence-guard-implementation.md`
  summary: Contain reminder catalog scope and DI-resolution failures inside the hosted discovery boundary.
  evidence: CreateScope/GetService execute outside the discovery try block. Constructor or scope-factory exceptions escape RunPass; ExecuteAsync catches only shutdown cancellation and can fault the host.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-projection-cost-and-sequence-guard-implementation.md`
  summary: Audit malformed trusted-effect identity denials before the identity codec can throw.
  evidence: An authenticated scoped request with invalid sequence, ordinal or kind reaches ComputeMessageId inside the denial predicate. Its exception occurs before RecordDenialAsync and before the router adapter-denial catch, so rejection lacks the required audit.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-projection-cost-and-sequence-guard-implementation.md`
  summary: Test bounded partial tenant discovery when a tombstone provider stalls.
  evidence: Pre-verified gap: existing partial-membership tests return immediately. Replacing the bounded tombstone call with direct await evades them; a controlled stalled provider should produce a bounded incomplete result while retaining healthy tenants. This differs from D4 lifetime-reservation coverage.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-projection-cost-and-sequence-guard-implementation.md`
  summary: Retain process catalog/runner scope until abandoned provider and translator work terminates.
  evidence: ProcessReconciler disposes its await-using scope when a pass exits although catalog and runner operations can outlive ProcessReadDeadline. This is the process caller boundary, separate from the reminder scope in D6.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-projection-cost-and-sequence-guard-implementation.md`
  summary: Make indexed reminder sweeps progress past a bounded slice of null candidate entries.
  evidence: ListCandidatesAsync passes null elements through; nulls sort first and consume the slice without advancing indexedAfter. Repeated passes starve healthy candidates after a full malformed slice.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-projection-cost-and-sequence-guard-implementation.md`
  summary: Resolve equal-schedule distinct reminder roles without scheduler-name collisions.
  evidence: Ordinal distinguishes effect identity while the frozen schedule tuple/name ignores it. Different roles with the same kind/due/revision collide and cannot arm independently; the multiple-role test changes due and revision too. The external owner must choose a compatible protocol or explicit validated restriction.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-projection-cost-and-sequence-guard-implementation.md`
  summary: Give concurrent reminder discovery replicas bounded ownership or another durable progress mechanism.
  evidence: ClaimDiscoveryAsync immediately replaces owner/generation even for an unfinished sweep, while cursor CAS rejects old owners. Interleaved healthy replicas can repeatedly invalidate cursor advancement during slow convergence.


## Deferred from: code review of spec-9-1-corrective-work-authorization-record-and-validator.md (2026-10-18)

- source_spec: `_bmad-output/implementation-artifacts/spec-9-1-corrective-work-authorization-record-and-validator.md`
  summary: Assign ownership for minting the first live corrective-work owner-role registry and its authority/approvals GitHub issues.
  evidence: `validate-corrective-work-authorization.py` requires a baseline-committed `_bmad-output/implementation-artifacts/evidence/corrective-work-authorizations/owner-role-registry.json` with `authority_issue`/`approvals_issue` numbers; Story 9.1 forbids minting it and no Story 9.2–9.5 entry owns it, yet Story 9.3 (`epics.md:7686`) depends on a 9.1 authorization record for G-BASELINE. Live evaluation stays `FAIL / missing-authority` until an owner action or correct-course assigns it.

- source_spec: `_bmad-output/implementation-artifacts/spec-ext-protection-1-oq-5-4-1.md`
  summary: Quiesce a command turn that enters the state-cache barrier while payload-protection I/O is still running.
  evidence: The reminder recovery test throws inside PayloadProtectionIoAsync before EnsureStateCacheBarrierAsync, so deleting CheckPayloadProtectionIoReady from the barrier would still leave that test green. This tracker predates the published-trust authority.

- source_spec: `_bmad-output/implementation-artifacts/spec-ext-protection-1-oq-5-4-1.md`
  summary: Track CompletePayloadProtectionAsync in the unfinished payload-protection I/O set.
  evidence: Recovery waits on the writer proof with WaitAsync and does not store that task, so failure cleanup can return while the proof is still running. The surrounding reminder and state calls already use the tracker. This loop predates the published-trust authority.

- source_spec: `_bmad-output/implementation-artifacts/spec-ext-protection-1-oq-5-4-1.md`
  summary: Reject a Python tenant whose Unicode lowercase matches the ASCII aggregate pattern.
  evidence: aggregate_identity can accept U+212A while AggregateIdentity rejects every code point at or above U+007F before lowercasing. The interop cases cover tenant-é and not that character. The helper predates the published-trust authority.

- source_spec: `_bmad-output/implementation-artifacts/spec-ext-protection-1-oq-5-4-1.md`
  summary: Verify the retained coverage Original signature and tie exact-results to the activation original.
  evidence: retained_owner_batches validates Original through capture and skips validate_consumption_request. exact-results only checks that listed objects are canonical copies of each other. Both checks predate the new hold, pin, coverage, activation, and restore binders.

- source_spec: `_bmad-output/implementation-artifacts/spec-ext-protection-1-oq-5-4-1.md`
  summary: Apply one verification budget to role pin reads, canonicalization, and unreferenced guard-receipt operation ids.
  evidence: Role.request starts a fresh budget, canonicalization precedes the deadline check, and operation-id uniqueness indexes referenced receipts. These paths predate the new original binders. Whether a committed dispatch receipt can exist without a separate authorization entry remains unverified.

- source_spec: `_bmad-output/implementation-artifacts/spec-2-13-dapr-notification-distribution-qualification.md`
  summary: Verify atomic fixture runtime launch identity against an executable replacement race (unverified medium risk).
  evidence: Story 2.13 local runtime review found that before/after executable hashes do not exclude change-and-restore between hashing and process startup; no such mutation was observed. A controlled concurrent mutation experiment or atomic verified-image launch would settle the risk.

- source_spec: `_bmad-output/implementation-artifacts/spec-2-13-dapr-notification-distribution-qualification.md`
  summary: Capture complete per-lane application fixture and configuration provenance before future projection qualification.
  evidence: Shared-channel review B4 found old recorder snapshots omit AspireContractTestFixture/configuration inputs; current DLLs are hash-bound, both projection regressions fail, and retrospective observation cannot supply pre-run source capture.

## Deferred from: code review of spec-3-22-bounded-qualification-evidence-production-and-admission.md (2026-10-21, chunk A)

- source_spec: `_bmad-output/implementation-artifacts/spec-3-22-bounded-qualification-evidence-production-and-admission.md`
  summary: Verify that external P1R evidence validation does not depend on the live validator host (unverified medium risk).
  evidence: `validate_external_root` (`tools/p1r_isolation.py:389`) and `storage.materialize` re-check current `/proc/self/mountinfo`, outer-socket identity, directory ownership by the reading user and availability of the prior attempt root when `create_packet`/`validate_packet` run. Running both on a new-format receipt inside a fresh isolated runner and as a different user would settle whether valid evidence is refused.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-inherited-owner-duplicate.md`
  summary: Correct buffered StageAsync copy-on-write staging so later sparse generations preserve untouched direct-generation rows.
  evidence: Independent inherited-owner review observed that StageAsync uses direct-generation BuildBatch, while streamed staging installs copy-on-write pointers. A later sparse streamed promotion can omit a previously direct-staged row despite its retained checkpoint. This preexisting materialization defect is separate from the qualified Folders streamed-output replay path; retained identity evidence has no output-key or staging-mode inventory.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-inherited-owner-duplicate.md`
  summary: Define authoritative source-continuity recovery when an inherited owner's entire checkpoint is physically lost.
  evidence: Independent replay review traced JournalAsync's preexisting unknown-owner sequence-one admission after checkpoint deletion when the current capture omits that owner. Without the checkpoint/reference or another authoritative source inventory, the store cannot distinguish corruption from lawful first delivery. Referenced missing/corrupt identity proof is refused by this correction; arbitrary whole-checkpoint loss needs a separate inventory/recovery design.

## Deferred from: code review of spec-3-22-bounded-qualification-evidence-production-and-admission.md (2026-10-22, chunks B+C)

- source_spec: `_bmad-output/implementation-artifacts/spec-3-22-bounded-qualification-evidence-production-and-admission.md`
  summary: Scan JSON credential keys that contain `/`, spaces or `@` (pre-existing scanner gap).
  evidence: `{"db/password": "<literal>"}`, `{"db password": …}` and `{"@token": …}` produce no violation from either `FindViolations` or the pre-change `FindViolationsCore` (reflection probe on the Release Server.Tests DLL, 2026-10-22). The decoded JSON walker (`SecretsProtectionTests.SourceContexts.cs:77`) requires `\A[A-Za-z_][A-Za-z0-9_.:-]*\z`, and the raw assignment grammar skips these keys. A fix could test the final key segment with `IsCredentialName`.

- source_spec: `_bmad-output/implementation-artifacts/spec-3-22-bounded-qualification-evidence-production-and-admission.md`
  summary: Scan literal strings nested under credential-named JSON arrays or objects (pre-existing scanner gap).
  evidence: `{"password": ["<literal>"]}` and the ARM-parameter shape `{"adminPassword": {"value": "<literal>"}}` produce no violation either way (same probe). The walker (`SecretsProtectionTests.SourceContexts.cs:74`) checks scalar values only. A fix could carry the credential name down to descendant strings.

## Deferred from: code review of spec-5-2-admin-endpoint-authorization-and-tenant-filters.md (2026-10-22)

- source_spec: `_bmad-output/implementation-artifacts/spec-5-2-admin-endpoint-authorization-and-tenant-filters.md`
  summary: Clear the previous consistency check detail when an Admin selects a different row, so the detail card does not show the earlier check while the new lookup is pending (pre-existing).
  evidence: `OnRowClick` in `src/Hexalith.EventStore.Admin.UI/Pages/Consistency.razor` sets `_expandedCheck = check` but leaves `_expandedCheckResult` holding the earlier check's result until the new `GetCheckResultAsync` returns. The card renders whenever both fields are set, so it briefly shows check A's ID, tenant and anomalies under row B. The baseline code before Story 5.2 behaved the same way. A one-line fix is `_expandedCheckResult = null;` next to the `_expandedCheck` assignment.

- source_spec: `_bmad-output/implementation-artifacts/spec-ext-protection-1-owner-delivery.md`
  summary: Complete installed guard outcome mirroring, next-successor reattestation and independent persisted observation for EXT-PROTECTION-1; this remains a blocking G2/G5/G6 owner fixture gap.
  evidence: 2026-10-22 blind-7 review observed hand-built guard snapshots and synthetic bootstrap in component tests. Missing custody-lifecycle-v1 physical provider and independent current-state installation prevent installed composition; deliver next-owner-delivery-prompt.md in $HOME/hexalith-protection-evidence/ext-protection-1/delivery-20261022T153216Z-595b9f24 before qualification.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-remaining-gates.md`
  summary: Preserve and scan diff hunk-header text in the Server guard without changing the user-selected qualification snapshot.
  evidence: Selected SHA-bound SecretsProtectionTests.SourceContexts.cs:120-130 scans reconstructed views and :149-153 masks original tool output; SourceDiffView :186-190 opens a fence and drops the original header. Existing tests :192-204 inject only body material. This pre-existing false-negative gap remains open after the user's explicit current/latest source selection; restoring transient edits was not authorized by that selection. A narrow header-preservation repair needs generated header-only controls, a new build/test binding and a successor seal.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-remaining-gates.md`
  summary: Resolve the preserved Domain sweep-renewal observation race without relaxing deadlines or assertions.
  evidence: Sealed folders-12-2-gates-20261022T151209Z/domain-full.xml first execution failed SweepRenewalFaultPreservesCompletedSourceObservation at faulting.Fired=false after18ms. The RunContinuationsAsynchronously source-release continuation can race the runner cancellation and underlying held write; focused and repeat passes do not erase that failure.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-remaining-gates.md`
  summary: Determine why the unchanged retained-identity mutation test's initial baseline commit returned Indeterminate.
  evidence: The same sealed initial Domain execution failed DispatcherRejectsChangedRetainedEarlyMiddleAndFinalIdentitiesBeforePromotion for changed129/payload/false before constructing the mutation. The dispatcher catch-all concealed the underlying exception. Focused18-case and separate full passes are retained diagnostics, not proof of a cause or repair.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-remaining-gates.md`
  summary: Resolve Domain historical-candidate setup timing sensitivity under the existing100ms control-read deadline.
  evidence: Latest isolated-snapshot domain-full.xml failed RegistrationCostDoesNotGrowWithHistoricalPages during pre-registration of520 historical candidates at ProcessPublicationTests.cs:741, via ProcessCheckpointStore ReadPageAsync and ProcessReadDeadline.cs:58. The measured read-cost assertion was never reached; unchanged focused execution passed. Scheduling delay versus slow read execution remains unproven and no limit or assertion was changed.

- source_spec: `spec-8-5-policy-and-key-lifecycle-mechanics.md`
  summary: Preserve warning-free source compatibility for the concurrent query failure-reason aliases or obtain explicit compatibility-change authorization.
  evidence: Review pass 2 P2-B9; QueryAdapterFailureReason adds Obsolete to the historical constants, so existing callers with warnings as errors fail with CS0618. The source last changed in external commit f26ecc6d215da0d86325343371cf76a5c74483e2 and is outside the payload-protection implementation.

## Deferred from: owner disposition of spec-2-13-dapr-notification-distribution-qualification.md (2026-10-25)

- source_spec: `_bmad-output/implementation-artifacts/spec-2-13-dapr-notification-distribution-qualification.md`
  summary: Make the shipped projection-changed subscription deliver tenant topics on Redis Streams, or document that the `PubSub` transport needs exact per-tenant subscriptions.
  evidence: `deploy/dapr/subscription-projection-changed.yaml` subscribes to `*.*.projection-changed`, but `pubsub.redis` treats it as one literal stream. Story 2.13 runs delivered no concrete `{tenantId}.{projectionType}.projection-changed` topic through it, so a `PubSub`-transport deployment with this asset receives no projection notifications. `Direct` remains the default and only production-eligible transport (architecture, freshness signals).

- source_spec: `_bmad-output/implementation-artifacts/spec-2-13-dapr-notification-distribution-qualification.md`
  summary: Report upstream, then track, the stock daprd 1.18.x failure of remote actor calls after a peer restarts on the same internal endpoint.
  evidence: In Story 2.13's reused-endpoint restart case, the surviving host's remote ETag actor invocation failed with stock daprd. Only a disposable daprd with pooled-channel retirement passed (SHA-256 `a2721c252fffee9ba529826cca4ab7050c4367d994f8c4916730046a7a276df6`; patch at `6a0b6441f~1:_bmad-output/implementation-artifacts/evidence/story-2-13/runs-2026-10-21-concurrency-retirement/candidate-from-upstream.patch`). The patch retires a pooled actor gRPC channel after a call on it fails with gRPC status Unavailable, excludes it from new leases and closes it after its last active lease is released, so the surviving host reconnects instead of reusing the broken channel. This affects any cross-host actor call, not only notifications, so architecture AD-26 and its open-issues table should record it as a multi-replica risk. It is also a removal-trigger input for the `signalr-replica-distribution` exception. The planned `main` history rewrite would erase the patch file, so file the upstream report before it.

- source_spec: `_bmad-output/implementation-artifacts/spec-2-13-dapr-notification-distribution-qualification.md`
  summary: Own the gaps that remained when Story 2.13 closed by exception: canonical UI freshness states under notification faults, conflicting tenant claims and in-place revocation for hub joins, and the Tier-3 harness flakes.
  evidence: The story's acceptance table marks AC4 partly met (canonical `Stale`/`Degraded`/`Unavailable`/`Unknown` states were not exercised) and AC5 without conflicting-claim or revocation cases. The final run's full distribution class failed once when a sidecar did not become ready within 60 seconds, and the auxiliary topology's EventStore resource finished with exit 134. Story 2.14 (canonical tenant boundary) and the UX freshness owner are candidate owners.

- source_spec: `_bmad-output/implementation-artifacts/spec-2-13-dapr-notification-distribution-qualification.md`
  summary: Align the operator guides with AD-26 and the accepted exception, which grant the SignalR Redis backplane no production eligibility.
  evidence: `docs/guides/configuration-reference.md`, `docs/guides/deployment-docker-compose.md` and `docs/operations/redis-signalr-channel-isolation.md` (2026-05-03 decision) present the backplane for staging and production multi-instance use. Architecture AD-26 already said Redis is Development/test only, so the contradiction predates Story 2.13's disposition.

- source_spec: `_bmad-output/implementation-artifacts/spec-route-catalog-construction-tooling.md`
  summary: Preserve producer paging metadata when an otherwise conditional query response would return 304.
  evidence: Concurrent QueriesController changes gate 304 on request policy inputs, projection version, and warnings, but not normalized producer Metadata.Paging; a producer may apply default paging with an opaque ETag while the request has no policy inputs. EventStoreGatewayClient constructs 304 metadata without Paging, losing cursor/count data. This is outside the catalog tooling's explicit no-runtime-change intent; add a default-producer-paging conditional-response test and retain a 200 body or a complete carrier.

- source_spec: `spec-5-12-route-and-idempotency-catalog-schema-codec-and-envelope.md`
  summary: Make independently committed owner-deadline tests deterministic under loaded CI.
  evidence: DomainService.Tests/QueryAuthorityCorrectionTests.OwnerDeadlines.cs starts a two-second caller timer before RSA generation and client setup, then requires it to remain uncancelled; setup/scheduler delay can violate that assumption independently of the owner deadline.

## Deferred from: final package-delivery review of Story 5.12 (2026-10-28)

- source_spec: `spec-5-12-route-and-idempotency-catalog-schema-codec-and-envelope.md`
  summary: Reject overlap between certified abort-repair Values and SourceGuards before reserving the epoch.
  evidence: Final review R6B1/R6E3: SharedProjectionEpochCoordinator.AbortRepair.cs validates uniqueness only within each list; a present guarded value can be deleted, then every later source check fails. Independently authored c613e55ae is outside the catalog/bounded-replay intent; test rejection without epoch mutation.

- source_spec: `spec-5-12-route-and-idempotency-catalog-schema-codec-and-envelope.md`
  summary: Require successful immutable abort-repair certificate retention before deleting certified metadata.
  evidence: Final review R6B2: a false TrySaveAsync followed by an absent evidence-key re-read still reaches deletion. The epoch receipt does not establish separate certificate retention across later epoch advancement. This is independent certified-abort recovery work; add the absent-after-failed-write fault control.

- source_spec: `spec-5-12-route-and-idempotency-catalog-schema-codec-and-envelope.md`
  summary: Apply certified abort-repair request bounds before cloning or serializing the whole request.
  evidence: Final review R6B3: RepairAbortMetadataAsync serializes/deserializes before IsValidAbortRepairRequest enforces 256 KiB, so oversized OriginalJson/guard collections allocate an unbounded duplicate first. Independent recovery API; use early shape/size checks and bounded serialization.

- source_spec: `spec-5-12-route-and-idempotency-catalog-schema-codec-and-envelope.md`
  summary: Validate persisted content task seals and quiesced fences before accepting a loaded ledger.
  evidence: Final review R6B9: DaprAuthoritativeContentStore.ReadLedgerAsync checks only null/count for SealedTasks and QuiescedTaskFences; invalid task IDs/nonpositive fences survive, and a malformed released fence can permit an older positive preparation. Independent content storage owner should add malformed-ledger no-write controls.

- source_spec: `spec-5-12-route-and-idempotency-catalog-schema-codec-and-envelope.md`
  summary: Move independently committed reserved-manifest raw test dumps to scratch and retain concise test/CI provenance.
  evidence: Final review R6B11: 59 files under _bmad-output/implementation-artifacts/tests/reserved-manifest-original-2026-10-27 contain command/result/XML evidence committed by 39a3d4dc. Repository proof policy says tests plus CI and local scratch; the path-pattern guard misses this directory. Preserve owner files until their owner performs relocation; no 5.12 delivery-generated evidence is added.

- source_spec: `spec-5-12-route-and-idempotency-catalog-schema-codec-and-envelope.md`
  summary: Make the independent 6.1 PublishedCompatibility CI pipeline propagate the test exit and resolve its actual failed qualification.
  evidence: Final review R6E1: integration.yml lines62-68 use dotnet piped to tee under default bash -e without pipefail; failed run40653940590 actually has49 pass/1 fail and239 observations with74 failures. Shell control maps producer exit41 to0 without pipefail and preserves41 with it. Effective main policy requires live-sidecar but not this separately owned lane; do not treat its green badge as acceptance or weaken historical compatibility assertions.

- source_spec: `spec-5-12-route-and-idempotency-catalog-schema-codec-and-envelope.md`
  summary: Add a no-write regression for content preparation at a successfully quiesced lease fence.
  evidence: Pre-verified final review R6G1: AuthoritativeContentStoreTests.CleanLeaseReleaseAllowsOnlyAHigherFenceAndCompletionRemainsTerminal covers stale Upload and higher-fence Prepare, but no new Prepare at released fence1. Removing the QuiescedTaskFences guard in PrepareAsync leaves existing tests green. Independent content-lease owner should assert ContentConflictException, unchanged persisted state, and higher-fence success.

- source_spec: `_bmad-output/implementation-artifacts/spec-5-13-route-catalog-activation-and-topology-binding.md`
  summary: Confirm whether the pinned Dapr sidecar treats a differently cased invoke path as an invocation that can pass the catalog guard.
  evidence: R5-B03 is unverified high. RouteCatalogInvocationHandler matches `/v1.0/invoke/` ordinally and `/v1.0/actors/` without case. A mixed-case invoke redirect is ordinary traffic. This is settled only by showing whether daprd 1.18.7 accepts that path and performs an effect.

- source_spec: `_bmad-output/implementation-artifacts/spec-5-13-route-catalog-activation-and-topology-binding.md`
  summary: Confirm whether a relative dapr-app-id request can reach the catalog guard before HttpClient makes the URI absolute.
  evidence: R5-E03 is unverified medium. AbsolutePath on a relative URI throws InvalidOperationException before catalog refusal. HttpClient normally resolves BaseAddress first. A handler-level relative request with dapr-app-id would settle it.

- source_spec: `_bmad-output/implementation-artifacts/spec-5-13-route-catalog-activation-and-topology-binding.md`
  summary: Align exact message-id status lookup with cross-tenant correlation replay conflicts.
  evidence: R5-B08 is outside catalog activation. The status commit after the planning baseline returns one exact messageId across authorized tenants without reading correlation indexes, while replay can still return 409 for an exact message in one tenant plus an indexed correlation hit in another. No catalog test covers that split.

## Deferred from: code review of spec-5-13-route-catalog-activation-and-topology-binding.md, chunk 1 (2026-10-29)

- Lost CAS response can orphan a durable lease (unverified high). Settle: read `RouteCatalogAuthority.AcquireAsync` final-write exception path; check lease reconciliation.
- HTTP 500 treated as CAS conflict in `DaprRouteCatalogStateStore.CompareExchangeAsync` (unverified medium). Settle: show an applied-write 500 followed by a concurrent advance and check retry idempotence.
- Raw `/v1.0/actors/` refused unconditionally; spec says refuse unless exact catalog scope is provable (unverified high). Settle: confirm whether typed actor proxies traverse `RouteCatalogInvocationHandler`.
- Ordinary redirect traffic uses a reflected transport copy and private `HttpRequestMessage.DisableAuth` (unverified medium). Settle: transport-parity test and runtime member check.
- Dispatch lease released at response headers, before streamed body completes (unverified medium). Settle: check whether any invoked method streams after headers.
- Single-cell CAS on every dispatch; 32-attempt budget, 4096 lease cap, unbounded token-less `ReleaseAsync` (unverified medium). Settle: concurrency run against the Dapr state component.
- AppHost `RefuseUnqualifiedActivation` keys only on `ActivationFile`, which nothing else reads (unverified medium). Settle: enumerate AppHost activation configuration keys.
- Receiver projection-capability match ignores `ContractVersion` (unverified medium). Settle: can one app commit capabilities for two versions of a domain?
- Shared rebuild refuses a declared non-callable output (unverified medium). Settle against the Server rebuild chunk.
- Sample `Routes` sources cross-checked only by the live-sidecar suite (low). Add a plain unit test over both sample assemblies.

- source_spec: `_bmad-output/implementation-artifacts/spec-bump-dotnet-10-0-400-builds-and-packages.md`
  summary: IntegrationTests cannot compile because its concurrency-conflict helper calls an inaccessible SubmitCommandHandler constructor.
  evidence: Root baseline 530e34d61a0b2a1e61391b1d5d9d0b0630eabe83 has unchanged caller/handler bytes; exact SDK 10.0.402 and 10.0.403 Release package-mode builds both report CS7036 at ConcurrencyConflictIntegrationTests.cs:286. Scoped SDK 10.0.403 AppHost and Tenants builds pass; this existing route-catalog consumer migration blocks the full solution gate.

- source_spec: `_bmad-output/implementation-artifacts/spec-bump-dotnet-10-0-400-builds-and-packages.md`
  summary: EventStore route-catalog availability blocks administrator bootstrap despite green resource health checks.
  evidence: SDK 10.0.403 package-mode AppHost reports 30/30 Running+Healthy, but a 20.297230-second telemetry interval changes Error count from zero to five. Diagnostic repetition identifies four BootstrapGlobalAdmin RouteCatalogUnavailableException failures and one Tenants 503 retry. Sessions were cleaned up; zero-error runtime acceptance remains unproven and no catalog authority was bypassed.

## Deferred from: code review of spec-5-13-route-catalog-activation-and-topology-binding (2026-10-29)

- Stale-primary recovery bundled in 5.13 fix commit `71829366d` (`DeletionConsumptionActor`, `InteractionOccurrenceRegistryActor`, `PublishedTrustDeletionConsumptionAuthority.ReadCurrentOriginalAsync`, public default members `IAnchoredStateTransitionAuthority.ReadCurrentOriginalAsync` and `IInteractionProtectionBindingProvider.ResolveErasedStoredAsync`, `tools/ext_protection_1.py` mixed-snapshot validation) is not 5.13 scope. Owner chose to move it to the ext-protection story; the public Contracts members need that story's owner approval.
- No test exercises `ReadCurrentOriginalAsync` recovery (digest, scope, tenant/epoch, revision, post-persist revalidation guards; zero/one/many owner selection). Add actor tests with the relocated code.

## Deferred from: code review of spec-5-14-authenticated-fallback-and-dapr-framework-route-protection.md, chunk A (2026-10-29)

- `DaprSidecarChannelAuthenticationHandler` fails any request carrying an `Authorization` header with `CredentialConflict` (`src/Hexalith.EventStore.ServiceDefaults/Authentication/DaprSidecarChannelAuthenticationHandler.cs:38`). Severity unverified (would be medium): Dapr service invocation forwards caller headers, so a channel-only route reached by a caller that also sends a bearer would be denied. Settle by confirming in chunks B/C that `ProjectionNotificationController` callers and the Operations relay never combine the channel scheme with a bearer.

## Deferred from: code review of spec-5-14-authenticated-fallback-and-dapr-framework-route-protection (2026-10-29)

- `ReminderCallbackTokenFilter` (`src/Hexalith.EventStore.DomainService/ReminderCallbackTokenFilter.cs:35,90`) still admits tokenless Development callbacks. Unverified medium; settle by confirming the reminder callback route also requires the channel policy.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Reject changed accepted ordinary-tail identities during a later shared rebuild.
  evidence: Local executable /tmp/bounded-owner-review-repro captures 65 events, accepts ordinary event 66, then successfully promotes a changed event-66 payload. Both baseline ae917d3e4dbab20b8982c5222a13611c3e3faf35 and current code compare only the previous captured prefix and checkpoint position, leaving ordinary receipt identities unchecked. Same root cause (feature-scoped review 2026-10-30): an exact at-least-once replay of accepted event 66 after a later generation records a durable IdentityConflict, asserted for paged and inline proof by RepeatedOmissionPreservesPagedAndInlineOwnerProofAfterOrdinaryGrowth.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Align streamed-owner retirement validation with the admitted contribution chunk bound.
  evidence: Baseline and current DomainSharedProjectionRebuildDispatcher admit up to 3 * MaxRebuildEventCount + 8 streamed chunks, while ReconcileRetiredPartitionOwnersAsync rejects ChunkCount above MaxRebuildEventCount, so legal multi-chunk terminal cleanup retries can fail.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Bound buffered-owner contribution-hash metadata independently of event count.
  evidence: The unchanged buffered AccumulatePartitionAsync persists every ChunkHashes entry in one manifest; sufficiently many legal contributions exceed the existing one-MiB canonical batch limit. This representation already failed within the old history boundary when combined with inline captured identities; buffered output-metadata paging needs its own compatibility and recovery tests.

## Deferred from: code review of spec-5-14 (2026-10-30)

- `IsCustodyPermanentlyLostAsync` remote call per snapshot entry / on event read path may turn a bindings outage into `Unreadable` (unverified, would be medium) — InteractionSnapshotEntriesProtector.cs:75.
- Legacy retained seal (null skeleton) retry may compare unequal in `InteractionOccurrenceProtector.Equal` (unverified, would be medium).
- `UseEventStoreDomainServiceEndpointSecurity` uses `GetRequiredService<EventStoreHttpEndpointSource>`; confirm all callers register security services (unverified, would be medium).
- Sample API host never registers `AddEventStoreRouteCatalog` (`samples/Hexalith.EventStore.Sample.Api/Program.cs`), so `GeneratedRouteCatalogFilter` never installs `RouteCatalogGeneratedAction.ValidatorKey` and every generated action refuses dispatch (503) in the real host and AppHost `sample-api`. The 5.14 Sample tests inject `SampleApiCatalogTestStartupFilter`, which hides it. Pre-existing since 5.13 `00ace9281` (medium). Settle by deciding whether Sample.Api registers the route catalog (5.13 consumer migration), then add one real-host Sample test without the stub.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Make completed certified abort metadata repair retries recognize their receipt after abort closeout.
  evidence: Parent reran /tmp/bounded-review-api-repros/bin/Debug/net10.0/repro.dll: RepairAbortMetadataAsync succeeds, AbortAsync reopens the epoch, and an identical retry throws because RequireOperation(Aborting) precedes the AbortRepairCompleted receipt check. SharedProjectionEpochCoordinator.AbortRepair.cs is unchanged from invocation HEAD 52fae16c7463621c82cb7ea266823852640b4738 and is not called by bounded identity.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Bound the streamed contribution-hash working set and manifest root independently of event admission.
  evidence: Baseline ae917d3e4dbab20b8982c5222a13611c3e3faf35 and current AccumulateStreamedOwnerAsync both retain every output chunk hash in memory and every hash-page digest in one manifest. Raising the configured admission far enough exceeds the existing one-MiB canonical batch limit even though identity pages stay bounded; this unchanged output-metadata representation needs its own paging/recovery design.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Classify cross-host ordinary redirect hops before allowing a Dapr invocation to reach the transport.
  evidence: RouteCatalogInvocationHandler.SendOrdinaryAsync calls RequiresCatalogFence only when IsSameHost is true, so localhost to 127.0.0.1/v1.0/invoke/... bypasses the client catalog guard. The file is unchanged from invocation HEAD 52fae16c7463621c82cb7ea266823852640b4738; receiver authorization behavior is not established by this client-side finding.


- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Preserve native Authorization clearing on same-host ordinary redirects in the route catalog HTTP guard.
  evidence: Parent reran the source harness /tmp/catalog-review-harness-k848cut_/bin/Debug/net10.0/harness.dll; native HttpClient removed the bearer on /same to /landing, while RouteCatalogInvocationHandler forwarded it. This separate routing implementation is unchanged from invocation HEAD 7b1df62102efb19da03553a890c62eb5ad6aeafe.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Preserve streaming or bounded replay admission for ordinary HTTP bodies wrapped by the route catalog filter.
  evidence: RouteCatalogStateHttpClientFilter wraps factory primary handlers and SendOrdinaryAsync calls CaptureReplayableContentAsync before the first send with automatic redirects enabled. That method reads the complete content into a byte array without a size budget, including unrelated streaming uploads; the code is independent of bounded captured identity.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Resolve human-policy handling of a valid bearer accompanied by a Dapr channel credential header.
  evidence: The actual EventStoreHumanCredentialRequirement source harness succeeds for bearer plus dapr-api-token because it checks the assertion header only. The bearer policy and endpoint inventory add no channel-header rejection. This is a separate authentication consistency issue; it does not show invalid-bearer authorization.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Bound catalog lease release under sustained CAS contention while preserving recoverable durable fences.
  evidence: RouteCatalogDispatchLease.DisposeAsync awaits RouteCatalogAuthority.ReleaseAsync, which retries forever using CancellationToken.None and a backoff capped at 25 ms. Sustained other writers can hold a completed request beyond cancellation; backend exceptions do propagate. The unchanged routing authority is outside captured-identity replacement.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Support multiple declared endpoint clients for one resource in AspireTopologyFixtureBase.
  evidence: Parent reran /tmp/descriptor-review-harness-elkm8044/bin/Debug/net10.0/harness.dll: the real descriptor reader accepts http/admin endpoints, but initialization throws duplicate-key ArgumentException because client storage keys only ResourceId. The bounded Dapr lane uses a different fixture; this belongs to the separate topology handoff migration.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Verify browser execution policy for active media returned by AuthoritativeContentHttpTransport (unverified medium).
  evidence: ReadAsync copies the stored media type without attachment/CSP headers, but repository search finds no consuming route and the domain authority owns upload policy. Settle with a concrete authenticated browser consumer permitting HTML/SVG without an outer execution restriction; no deployed exploit is established. This separate content feature is unchanged.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Align authoritative-content ledger byte admission with the configured Dapr transport envelope.
  evidence: Canonicalization accepts 1024 changes with 16 metadata values of 2048 characters; a dimension-valid illustrative pending ledger is 33823805 serialized bytes, beyond the documented 16-MiB fixture transport. MutateAsync checks entry counts but no serialized byte budget. This is a separate content admission mismatch, not proof that rejected oversized writes corrupt durable state.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Bound retained route catalog activation attempts and completed rollback transitions without losing replay and recovery fences.
  evidence: RouteCatalogAuthority.PrepareAsync and RollbackAsync append to Attempts and CompletedTransitions without a cap, segmentation or pruning; every dispatch acquisition/release reads or rewrites the same state value. Repeated valid lifecycle operations can exceed its storage/transport envelope. The separate catalog feature is independent of captured owner identity.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Preserve the published-compatibility test process failure across the tee pipeline.
  evidence: The separate integration.yml published-compatibility command has no explicit shell or pipefail; a default-style bash -e pipeline with a failing producer exits 0. This intervening job is independent of bounded identity.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Reject intersecting abort-repair target keys and source guards before reserving an epoch.
  evidence: SharedProjectionEpochCoordinator.AbortRepair.cs validates uniqueness within each collection but not their intersection; deleting a guarded target makes the next source verification fail and prevents completion of the immutable reservation. The separate repair API is not used by bounded identity.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Establish whether an abort-repair certificate can be absent after a conforming CAS conflict (medium, unverified).
  evidence: RepairAbortMetadataAsync proceeds after TrySaveAsync returns false and its certificate reread is null, but the store contract defines false as ETag conflict and no supported certificate deletion was traced. Prove a conforming conflict/absence sequence or a concurrent certificate-erasure caller before claiming permanent receipt loss.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Admit abort-repair request dimensions before cloning all caller input.
  evidence: RepairAbortMetadataAsync serializes and deserializes the complete request before IsValidAbortRepairRequest enforces counts and its 256-KiB bound, duplicating oversized input before rejection. This separate repair API is unchanged by bounded identity.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Reject malformed persisted content task identifiers and quiesced fence values.
  evidence: DaprAuthoritativeContentStore.ReadLedgerAsync validates only collection existence/count for SealedTasks and QuiescedTaskFences. A negative restored quiesced fence is accepted and weakens the subsequent positive-fence comparison; this is a separate content-state validation issue, without an authorization-bypass claim.

## Deferred from: code review of spec-folders-12-2-bounded-owner-identity.md (2026-10-30)

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Lift or derive the fixed 10,000-event owner cap on the server's mapped-only streamed ordinary-delivery path (medium, pre-existing).
  evidence: ProjectionSourceGuardDelivery.cs:290 (`HeadSequence > 10_000` -> delivery_owner_limit_exceeded), ProjectionDeliveryFingerprint.cs:218, ProjectionDeliveryIdempotencyCoordinator.SourceGuard.cs:119, ProjectionSourceGuardHistoryReader.cs:89 and NamedProjectionDispatchCoordinator.cs:639/648/1133 all existed at baseline ae917d3e4. NamedProjectionDispatchCoordinator routes shared-epoch types through this path only under mapped-only streamed delivery, so ordinary growth past 10,000 events cannot reach a shared projection in that configuration. Bounded tests and live workers call DomainProjectionDispatcher directly and never exercise it. These files were outside the 12.2 Code Map.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Prevent discarded POST content from reappearing on a later GET redirect.
  evidence: Resumption B3, medium: RouteCatalogInvocationHandler clears request.Content on forceGet but retains replayable; a later 307 recreates the original POST bytes on GET. This routing implementation is independent of bounded captured identity.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Qualify whether response-header completion releases catalog fences before remote work ends (unverified medium).
  evidence: Resumption B5: the HTTP handler disposes its lease when its transport returns HttpResponseMessage. Establish a supported Dapr receiver that streams headers before finishing catalog-sensitive work, then probe concurrent activation/quiescence; no live fence bypass has been demonstrated.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Bound role stdout and stderr while the qualification subprocess is running.
  evidence: Resumption B7, medium: Role.request uses capture_output=True and checks the 16-MiB stdout limit after exit; stderr has no bound. A verbose/broken role can exhaust verifier memory before refusal. Separate EXT-PROTECTION tooling owns this change.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Remove role credentials and loader controls from the OpenSSL verification helper environment.
  evidence: Resumption B8, medium: validate_profile requires all three role values in the parent environment and verify_statement launches openssl without env isolation. The helper inherits those values; no exploited loader or executable substitution is claimed.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Bind role launch to the installation bytes validated immediately before it.
  evidence: Resumption B9, medium: validate_role_installation accepts writable installation paths and hashes pathname contents, while Role.request launches by pathname afterward. No held identity or immutable-installation lock spans those operations, so concurrent replacement can invalidate the checked identity. This is a separate installation-consistency issue, not demonstrated credential theft.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Qualify refusal of unresolved required current-RID native assets (unverified medium).
  evidence: Resumption B10: runtime-closure/Program.cs skips unresolved runtimeTargets. Settle whether a required current-RID native asset can disappear from the manifest while a real role subsequently loads it unpinned, using actual shipped native dependency and omission/load controls; resolver semantics were not demonstrated by this review.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Recheck the epoch fence before acknowledging a current-capture historical duplicate.
  evidence: Resumption E1, medium: JournalAsync caches state, awaits checkpoint/identity reads, then can return AlreadyCaptured after another epoch invalidates the lease. Baseline ae917d3e4dbab20b8982c5222a13611c3e3faf35 already had this awaited inline-proof path without a final epoch reread, so bounded retention did not introduce it.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Establish an independent expected dependency inventory for shipped-role closure tests.
  evidence: Resumption VG1, medium, pre-verified: ShippedRoleClosureTests builds its manifest using resolved_application_assets, then mutates only that inventory. A reviewer omitted Hexalith.Commons.UniqueIds.dll from the resolver result and all seven tests still passed. Independent expected-asset and omission controls are needed in the separate installation test suite.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Supply the pinned commitlint CLI before payload-protection CI discovers paired-checkout tests.
  evidence: Resumption VG2, medium: test_ext_protection_1_loop7_installation.py reads node_modules/@commitlint/cli/package.json by default. payload-protection.yml discovers it after checkout/submodule/.NET setup without npm install or an alternate CLI path, so a clean runner fails at setup.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Make shipped-role installation test setup use a supported Platform source location.
  evidence: Resumption VG3, medium: ShippedRoleClosureTests unconditionally assumes ROOT.parent/platform, while payload-protection CI initializes only root-declared references/ submodules and creates no sibling checkout.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Provide the native recovery vector producer required by the offline qualification fixture.
  evidence: Resumption VG4, medium: ActualNativeRecoveryEvidenceTests can fall back to references/Hexalith.Platform, but that current reference lacks ProtectionQualificationLoop7RecoveryTests and cannot emit the five vector files the fixture immediately reads. This is separate recovery-tooling setup work.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Design reclamation for captured identity evidence of selected and superseded rebuild generations (medium).
  evidence: Each rebuild writes one message-index key per event, two records per 64-event leaf plus index nodes, and one terminal batch marker per identity batch under a fresh namespace (SharedProjectionCapturedIdentityStore.cs). RetireAsync (:272) runs only on abort, and even then reconciles batch markers rather than reclaiming them. Nothing reads message-index keys after SealAsync. Superseded generations have no reclamation path. That is roughly 12 MB of leaf/node records plus the message keys per 32,769-event owner per rebuild, growing with every rebuild. Selected evidence must survive for inheritance, so this needs a reachability-based design. Patch-delta review 2026-10-30 (dd02dd054): the guide gives operators no way to tell superseded namespaces from selected or inherited ones, and it says deleting proof is not a rollback procedure, so the retention policy currently has no safe reclamation procedure to follow.
  reason: Owner decision 2026-10-30: rebuilds are rare, and the guide already places this evidence under the operator's retention policy.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Reject null event elements in shared rebuild multipart validation before dereferencing their sequence.
  evidence: Current patch completion review B3; RequireLegacyEvents skips null, then ValidateRequest's AccumulatePart predicate dereferences item.SequenceNumber before the DispatchAsync exception boundary. The original ae917d3e4dbab20b8982c5222a13611c3e3faf35 baseline has the same predicate and ordering; malformed public input can raise NullReferenceException instead of ProjectionDispatchValidationException.

- source_spec: `_bmad-output/implementation-artifacts/spec-folders-12-2-bounded-owner-identity.md`
  summary: Bound cumulative persisted multipart-owner event intake before complete-owner validation.
  evidence: Current patch completion review B4; every accepted transport part may contain 256 events and the aggregate event count is checked only by AccumulateComplete. The original multipart design likewise stores parts before this aggregate check, permitting scratch-write amplification up to the part/event ratio while still refusing an oversized completed owner. Preserve configured complete-history admission and deterministic retry/cleanup behavior when designing ingress accounting.

- source_spec: `spec-folders-12-2-bounded-owner-identity.md`
  summary: Refuse or observe ordinary redirects when the catalog handler cannot create an isolated redirect transport.
  evidence: A copied-current-source HTTP probe using a derived HttpClientHandler makes RouteCatalogInvocationTransport.Create return null; RouteCatalogInvocationHandler.SendOrdinaryAsync then delegates to native redirects, and a same-host unlisted Dapr invocation returns 200 with zero catalog acquisitions. This unchanged routing path is independent of bounded identity; the finding establishes a client-side fence bypass, not receiver authorization bypass.

## Deferred from: code review of spec-8-5-policy-and-key-lifecycle-mechanics.md, Group B (2026-10-30)

- source_spec: `_bmad-output/implementation-artifacts/spec-8-5-policy-and-key-lifecycle-mechanics.md`
  summary: Verify reservation collision regeneration against the real Dapr state store.
  evidence: Review pass 3 VG6/BH21. `ReserveAsync` regenerates only on `PayloadStateCommitResult.Conflict` (`KeyReservationCoordinator.cs:318`). `ReservationCollisionTests` uses the memory store, which returns Conflict for any create-only mismatch. The live lane records Unknown for stale conditional transactions, and no live test forces a key-reference collision. On Dapr a collision may become an ambiguous failure rather than a regeneration. Practically unreachable with ULID references.
- source_spec: `_bmad-output/implementation-artifacts/spec-8-5-policy-and-key-lifecycle-mechanics.md`
  summary: Define unwrap operation-ID semantics before restore reuses one ID for every unwrap (unverified, would be medium).
  evidence: Review pass 3 BH8. `PayloadRestoreAdmission` passes `request.AdmissionId` to every `UnwrapAsync` and uses it as the read-lease operation ID (`:54`, `:91`). Rotation deliberately uses a fresh ID per unwrap. The backend SPI does not define unwrap ID semantics. Settle by specifying them; if a backend correlates or de-duplicates by ID, use fresh IDs.
- source_spec: `_bmad-output/implementation-artifacts/spec-8-5-policy-and-key-lifecycle-mechanics.md`
  summary: Decide how rotation verifies environment-wide inventory entries owned by roots this process does not enroll (unverified, would be medium).
  evidence: Review pass 3 EC19. `VerifyInventoryAsync` calls `Admit` (root enrollment plus audit-scope permission) for the owner of every inventory entry (`PayloadKeyRotationCoordinator.cs:27`). If processes sharing the state store enroll different root sets, every rewrap under that KEK version fails. Settle with Story 8.7's multi-host enrollment model.
- source_spec: `_bmad-output/implementation-artifacts/spec-8-5-policy-and-key-lifecycle-mechanics.md`
  summary: Make restore decision confirmation tolerate the existing workflow's idempotent replay (unverified, would be medium).
  evidence: Review pass 3 EC26. `PayloadRestoreAdmission.AdmitAsync` requires `recorded == result` (`:113-114`), and `result` carries a fresh `DecidedAtUtc` with `IdempotentReplay: false`. If the workflow returns the stored decision on replay, a retry for an already-recorded `AdmissionId` always fails ConsistencyMismatch. Settle with the restore workflow's replay contract when Story 8.7 wires it; compare decision identity, state and reason instead.
- source_spec: `_bmad-output/implementation-artifacts/spec-8-5-policy-and-key-lifecycle-mechanics.md`
  summary: Redesign payload-protection index maintenance so its cost is per touched entry, not per environment-wide inventory (high).
  evidence: Review pass 3 decision D2. `SetInventoryEntry`/`SetScopeEntry` rewrite the head and every page on each membership change (`PayloadKeyIndexes.cs:100-141`), and every protected event reserves a fresh DEK, so reservations exceed the 2 MiB transaction profile after roughly 18k keys per backend/KEK version. Barrier, restore and fence paths compare every page. `VerifyInventoryAsync` reads the whole inventory two or three times per rewrap (rotation fails beyond roughly 1,300 keys). Invalidation re-reads it per key and verifies every scope key in one 4,096-read phase (aggregates over roughly 4,000 keys never finish). Thresholds are review estimates. Story 8.5 adds only typed bounded admission failures and documents the ceiling.
  reason: Owner decision 2026-10-30: typed limit now; the redesign needs approved authority bytes and belongs in a capacity story before Story 8.7 host wiring.
  resolution: Implemented 2026-11-10 by `spec-payload-protection-capacity-fixes.md` (Story 8.7 gate 1). Owner decision D1 keeps authority `eb4565…`, every record shape, member order, key and per-page order unchanged, and records three implementation rules in the `PayloadKeyIndexes` header. (1) Hash-bucket placement by linear hashing over the head's `pageCount` (`PayloadIndexPlacement`: big-endian u64 prefix of SHA-256 over the codec entry identity; page 0 is created at P = 0, otherwise bucket s = P - 2^floor(log2 P) splits into the conditionally created page P when n + 1 > 64 P). (2) Each page keeps the generation of the head transaction that last wrote it, never above the head's, and every change still writes the head under its ETag. (3) Per-key work, including each rewrap, verifies only its own bucket-page membership; `VerifyInventoryAsync` stays for rotation start and old-version retirement. A change now writes the head plus the touched pages (one page, or the split, new and target pages on growth), and a single-key check reads the head, one bucket page and the head again. Reservation, resolution, activation, rewrap, reconciliation, invalidation and restore therefore no longer scale with the environment-wide inventory (`IndexPlacementTests` with golden vectors, `IndexCapacityTests` at 20,000 entries). Still open and out of scope: the 4,096-read phase limit for scope-wide work on aggregates over about 4,000 keys, and whole-inventory `VerifyInventoryAsync`, which remains bounded by its per-entry key and scope reads.
  status: done 2026-11-10
- source_spec: `_bmad-output/implementation-artifacts/spec-8-5-policy-and-key-lifecycle-mechanics.md`
  summary: Recover an incarnation whose capability lapsed after a renewal gap over 60 s (medium).
  evidence: Review pass 3 decision D4 (BH14, EC14). `RenewAsync` rejects the expired/TTL-deleted capability (`PayloadProtectionLeaseCoordinator.cs:77-78`) and `RegisterAsync` rejects the existing member (`:50`), so the process can never serve that root again.
  reason: Owner decision 2026-10-30: the Story 8.7 host owns incarnations and must retire and start a fresh incarnation after a lapse.
- source_spec: `_bmad-output/implementation-artifacts/spec-8-5-policy-and-key-lifecycle-mechanics.md`
  summary: Make pending payload-protection lifecycle work observable (low).
  evidence: Review pass 3 decision D5 (BH11). `PayloadProtectionDiagnosticScope` defaults to `Unavailable`, so drain-waiting, pending-persistence and batch-cap returns record Unavailable metrics. The closed result enum has no pending value, and no coordinator logs which member, acknowledgement or operation blocks a drain.
  reason: Owner decision 2026-10-30: belongs to Story 8.7/8.11 operability work.

## Deferred from: code review of spec-8-5-policy-and-key-lifecycle-mechanics.md, Group A (2026-10-30)

- source_spec: `_bmad-output/implementation-artifacts/spec-8-5-policy-and-key-lifecycle-mechanics.md`
  summary: Pin the PF-02-qualified Dapr state-store profile before granting payload-protection readiness (unverified, would be medium).
  evidence: Review pass 5 AA1. `InspectCapabilitiesAsync` checks only the ETAG/TRANSACTIONAL/TTL metadata flags, and `ProbeAsync` calls `ConfirmQualification` (`PayloadProtectionCapabilityProbe.cs:51`) before returning the component `type:version`. A single-client functional probe cannot detect weak reads, and the 2 MiB/512-operation operational limits are qualified only for the live-lane PostgreSQL v2 profile. Settle with Story 8.7 host wiring, which selects the component.
- source_spec: `_bmad-output/implementation-artifacts/spec-8-5-policy-and-key-lifecycle-mechanics.md`
  summary: Derive successor-registry root-removal evidence from durable state (unverified, would be medium).
  evidence: Review pass 5 AA3. `PayloadProtectionScopeRegistry.ValidateSuccessor` (`:55`) trusts a caller-supplied `provenClearedRoots` set and never checks unfinished work; only `KeyStateProtocolTests` calls it. Amendment §1 forbids removing a root with unfinished work or members not proven cleared. Story 8.7 host integration must derive the set from an empty work catalog plus all-`Cleared` members.
- source_spec: `_bmad-output/implementation-artifacts/spec-8-5-policy-and-key-lifecycle-mechanics.md`
  summary: Require a shared Dapr key namespace for the payload-protection state store (unverified, would be medium).
  evidence: Review pass 5 BH15. The KEK inventory (`PayloadKeyIndexes.cs:52-90`) and member catalogs are environment-wide and assume every engine host shares one keyspace. Dapr's default `keyPrefix=appid` gives each app ID a private namespace, so per-app inventories would each look complete, and rotation could treat a KEK version as unused while another app's keys still use it. Nothing detects or documents the required setting. Story 8.7 host wiring must require `keyPrefix: none` or one fixed name for this store.
- source_spec: `_bmad-output/implementation-artifacts/spec-8-5-policy-and-key-lifecycle-mechanics.md`
  summary: Let a successor build read fence/deployment/capability records written under a previous effective authority digest (medium).
  evidence: Review pass 5 AA2. `PayloadProtectionStateCodec.ValidateSemantics` rejects any `FenceV1`/`DeploymentGenerationV1` `approvedSpecDigest`, and any `CapabilityLeaseV1` `specDigest`, different from the compiled `AuthorityDigest` (`:271,275,279`), as corruption. The first build with an amended authority therefore cannot decode the predecessor records to close the old generation, open a successor (§13.1) or observe the irreversible watermark (§13.3), and the coordinators' explicit digest checks never fire. Nothing breaks while only one authority exists. A fix decodes the sha format only and keeps strict digest comparison in every admission path.
  reason: Owner decision 2026-10-31: generation succession across authority amendments belongs to Story 8.7 rollout/host wiring.

## Deferred from: release refresh (2026-11-01)

- **[OPEN]** source_spec: `_bmad-output/implementation-artifacts/spec-release-refresh-2026-11-01.md`; owner: EventStore tooling maintainers; next-review-date: 2026-11-15; grouping: release-tooling.
  summary: Exercise the manifest-installed Admin CLI in routine CI after dotnet tool restore.
  evidence: VersionFlagTests executes the locally built CLI, while .config/dotnet-tools.json selects a separately published tool. The 3.130.1 package passed explicit restore and installed-executable version smoke in this refresh; future manifest updates lack permanent CI installation coverage.


## Deferred from: SDK startup repair review (2026-11-01)

- **[OPEN] Make interrupted owner-receipt publication retryable** — owner: EventStore Aspire maintainers; next-review-date: 2026-11-15; grouping: sdk-startup; source_spec: `_bmad-output/implementation-artifacts/spec-release-refresh-2026-11-01.md`.
  evidence: Pre-existing medium finding: DevelopmentRouteCatalogOwnerReadObserver.PublishAsync opens a CreateNew receipt before its cancellable write, while _publications retains the resulting task. Cancellation during publication can leave an incomplete file and a failed cached task for subsequent attempts in the same run. This refresh changes dependency and credential observation timing; the existing publication writer/cache are unchanged, and dependency-wait cancellation is separately covered.

- **[OPEN] Defer dependency-backed global component argument evaluation** — owner: EventStore Aspire maintainers; next-review-date: 2026-11-15; grouping: sdk-startup; source_spec: `_bmad-output/implementation-artifacts/spec-release-refresh-2026-11-01.md`.
  evidence: Pre-existing medium finding: DevelopmentRouteCatalogComponentObserver.ObserveAsync(BeforeStartEvent) executes the selected CLI argument callbacks to locate toolkit-owned component paths. A customization that reads a dependency-generated file in one of those callbacks can fail before orchestration starts. The observed Sentry defect involved environment evaluation and is repaired separately; global argument discovery is unchanged and requires its own lifecycle design and regression before broader custom callbacks are supported.

## Deferred from: SDK 3.130.2 maintenance review (2026-11-01)

- source_spec: `_bmad-output/implementation-artifacts/spec-sdk-31302-technical-verb-maintenance.md`
  summary: Assess the preexisting technical HTTP witness verb predicate separately.
  evidence: Reviewer reran identical case against0a635,1de,current: allaccept. The witness verbs.Any predicate is unchanged; record preexisting defect without attributing it to this maintenance change.

- source_spec: `_bmad-output/implementation-artifacts/spec-sdk-31302-technical-verb-maintenance.md`
  summary: Extend the preexisting SDK-specific real running-host split-verb matrix separately.
  evidence: New focused class doesnot starta host, but running finite receiver/callback/enrollment tests alreadyexist and changedbehavior is pure topology predicate. Real captured8host replay and completeRouting518 cover modifiedcallee; fullSDKIntegration and actualRoot persisted/live gate remain mandatory. Additional specific split-verb realhost matrix is a preexisting coverage improvement, not a demonstrated regression or reason to duplicate harnesses.

### DW-545: Keep one EventStore assembly identity through the PostgreSQL qualifier and support source builds.

origin: Projects DW-76; Projects main CI run 41298330907 at ded1e704a072e35a6c8a8c0e50fa3cd4316953f1
location: Directory.Build.targets source-reference metadata; tests/Hexalith.EventStore.Server.Tests and tests/Hexalith.EventStore.Server.LiveSidecar.Tests; sibling Tenants source edges
owner: Hexalith.EventStore with Hexalith.Tenants
severity: high
status: done 2026-11-24
resolution: Both requested serial Debug source-mode builds passed with zero warnings and errors. The current-source PostgreSQL qualifier passed 1/1 with private placement, scheduler and Redis, Dapr 1.19.1, and the pinned PostgreSQL digest. This completes the acceptance check for the previously landed source-identity and package-path fixes.
reason: At EventStore ba4c5548ad260b049bda5a1c7def2e8af3484733, Builds d3fb9d3d62c32953a1769a6b4cdb63ad3c983a3f selects EventStore 3.130.1 while sibling Tenants 9ed8737dedfbba660b9935b09696a74685201634 retains 3.129.0. Building the live project followed by the support project with UseHexalithProjectReferences=true re-evaluates shared EventStore projects at both identities into the same bin/Debug/net10.0 paths. After the support build, the host AssemblyInfo records 3.130.1.0 while Contracts records 3.129.0.0. The support build fails MSB3030 for /tmp/dw76/nugethexalith.eventstore.contracts/3.129.0/lib/net10.0/Hexalith.EventStore.Contracts.dll and the corresponding ServiceDefaults path (the package-root separator is also absent). The single PostgreSQL case then fails during fixture initialization: eventstore-1 cannot load Hexalith.EventStore.Contracts, Version=3.130.1.0. No stop/restart assertions execute. These match the hosted failures; this is a source-build/fixture dependency identity defect rather than an observed PostgreSQL persistence defect.
reproduction: 2026-11-01; outside the sandbox, CI=true, NUGET_PACKAGES=/tmp/dw76/nuget. From EventStore run dotnet build tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Hexalith.EventStore.Server.LiveSidecar.Tests.csproj --configuration Debug --no-incremental -m:1 -p:UseHexalithProjectReferences=true --disable-build-servers (exit 0), then the same command for tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj (exit 1, two MSB3030 errors). With the complete six-variable HEXALITH_OQ8 override group selecting Debug, isolated placement/scheduler/Redis and Dapr 1.18.2, run dotnet tests/Hexalith.EventStore.Server.LiveSidecar.Tests/bin/Debug/net10.0/Hexalith.EventStore.Server.LiveSidecar.Tests.dll -method Hexalith.EventStore.Server.LiveSidecar.Tests.Actors.IdempotencyAdmissionOq8PostgresqlTests.ProductionMatrix_IndependentProcessesPreserveAuthorityReplayExpiryAndLeakageInvariants -noColor -result-xml /tmp/dw76/live-repro.xml. Result: 1 test, 1 failed, 0 skipped, 6.033 seconds; same Contracts load error as CI. Used PostgreSQL digest a02db8cac496f15b094798a38254f14d6e00741f709360e5e00bb6668ea31636 and Dapr control-plane digest 1146cf75f6a900f098489f995bcb2145bf9b040f87ab70eb0de2db21000d01bb. Removed all three owned control-plane containers after the run.
reproduction_setup: Use a unique prefix such as g6-oq8-dw76-<12 random hexadecimal characters>; set PLACEMENT=<prefix>-placement, SCHEDULER=<prefix>-scheduler and REDIS=<prefix>-redis. Start placement with docker run --rm -d --name "$PLACEMENT" -p 127.0.0.1::50005 daprio/dapr@sha256:1146cf75f6a900f098489f995bcb2145bf9b040f87ab70eb0de2db21000d01bb ./placement --port 50005. Reserve a free loopback port SCHEDULER_PORT, then start the same image with --name "$SCHEDULER" -p "127.0.0.1:$SCHEDULER_PORT:50006" and arguments ./scheduler --port 50006 --etcd-data-dir /tmp/dw76-scheduler --etcd-client-listen-address 0.0.0.0 --override-broadcast-host-port "127.0.0.1:$SCHEDULER_PORT". Start Redis with docker run --rm -d --name "$REDIS" -p 127.0.0.1::6379 redis:7.4. Read its loopback endpoint from docker port "$REDIS" 6379/tcp. With the downloaded Dapr 1.18.2 binary at /tmp/dw76/dapr/daprd, set all six variables for the single built-assembly invocation:

```bash
export HEXALITH_OQ8_DAPRD_PATH=/tmp/dw76/dapr/daprd
export HEXALITH_OQ8_CONFIGURATION=Debug
export HEXALITH_OQ8_PLACEMENT_CONTAINER="$PLACEMENT"
export HEXALITH_OQ8_SCHEDULER_CONTAINER="$SCHEDULER"
export HEXALITH_OQ8_REDIS_ENDPOINT="$(docker port "$REDIS" 6379/tcp | head -1)"
export HEXALITH_OQ8_NAMESPACE="$PREFIX"
```

Use PREFIX as the actual unique prefix selected above. Keep CI=true and NUGET_PACKAGES=/tmp/dw76/nuget for both builds and the test. Download daprd_linux_amd64.tar.gz from the official Dapr v1.18.2 release if that binary is absent; pull both pinned images above before running. Finally remove only these three uniquely named containers; the fixture owns and cleans its PostgreSQL container and application/sidecar processes.

launcher_limit: The initial dotnet test --project tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Hexalith.EventStore.Server.LiveSidecar.Tests.csproj --configuration Release -m:1 invocation was rejected by the .NET 10 MTP argument parser; /m:1 reached the launcher but failed its handshake (exit 5, zero tests). The documented built-assembly fallback above ran the only live case once; no extra run or successful runtime qualification is claimed.
acceptance: In the owning source graph, keep one effective EventStore identity across direct and Tenants references, avoid output/restore collisions, repair the malformed package path, then require both serial builds and this existing single PostgreSQL qualifier to pass. Preserve the published Tenants compatibility pin unless its owner changes it. Projects contains only its package-manifest correction and a link to this defect. No new gate, Story 6.x re-verification or evidence receipt is required.

followup_2026_11_01: The release-maintenance task repairs both owner defects: source-only Tenants metadata is reapplied after IncludeTransitiveProjectReferences, and both immutable previous-peer binary paths normalize NuGetPackageRoot with EnsureTrailingSlash. Evaluated promoted Tenants.Server and Contracts edges select EventStore 3.130.2; an explicit separator-free package root resolves correctly. Serial Debug no-incremental LiveSidecar then Server.Tests builds with CI=true and NUGET_PACKAGES=/tmp/projects-release-maintenance/nuget passed with zero warnings/errors. The real current-source PostgreSQL qualifier remains required before this entry can be resolved.

## Deferred from: code review of spec-8-5-policy-and-key-lifecycle-mechanics.md, pass 7 (2026-11-01)

- source_spec: `_bmad-output/implementation-artifacts/spec-8-5-policy-and-key-lifecycle-mechanics.md`
  summary: Bound erasure-observation memory in `ErasureStateRegistry` (medium).
  evidence: Review pass 7 (BH1, EC1, AA2). P6-B3 capped `_observations` (`ErasureStateRegistry.cs:11`) at 65,536 lifetime scopes with no eviction, which made a process refuse every new aggregate after 65,536 distinct ones. The pass-7 patch removes that cap and leaves one entry, a few hundred bytes, per distinct aggregate for the life of the process. The resolver already requires the durable `LifecycleV1` epoch and state to match every observation (`PayloadKeyResolver.cs:110-121`), so a bounded design can evict observations without losing the durable regression check.
  reason: Owner decision 2026-11-01: fold into the capacity story planned before Story 8.7 host wiring, together with D2 (index redesign).
  resolution: Implemented 2026-11-10 by `spec-payload-protection-capacity-fixes.md` (Story 8.7 gate 1). `ErasureStateRegistry` retains at most `PayloadProtectionOperationalLimits.ErasureObservations` (65,536) scopes with least-recently-observed eviction, and a new aggregate is always admitted. An evicted scope whose provider regresses is still refused with `ConsistencyMismatch` by the resolver and the reservation through the durable `LifecycleV1` epoch and state check (`ErasureObservationTests`, `ReviewScopeMetadataTests`).
  status: done 2026-11-10

## Deferred from: code review of spec-5-5-internal-and-domain-service-trust-boundary.md, Group B (2026-11-01)

- source_spec: `_bmad-output/implementation-artifacts/spec-5-5-internal-and-domain-service-trust-boundary.md`
  summary: The Tier-3 projection-fault probe has sent an unauthenticated `POST /project` since Story 5.5 (medium).
  evidence: The post-build review of `c4d5455a3` (Group B, VG-1) found that `ProjectionMalformedResponseE2ETests.MalformedProjectResponse_DoesNotBreakCommandProcessing` (`tests/Hexalith.EventStore.IntegrationTests/ContractTests/ProjectionMalformedResponseE2ETests.cs:35`) sends `POST /project` straight to `sample` with no `dapr-api-token` and no workload assertion. Since Story 5.5, the sample's fault-injector override requires `.RequireEventStoreDomainServicePolicy("/project")`, so the probe gets 401 and the test fails at its first assertion whenever Tier-3 runs. The test is unchanged at HEAD `2ad9bfba0`. CI does not run this class (`ci.yml` omits IntegrationTests, and `integration.yml` runs only `AssemblyParallelizationTests`). The fix is to read the sample's `APP_API_TOKEN` from the Aspire resource and mint a symmetric `sample` / `domain-service:project` assertion, which keeps the proof that the fault injector is active.
  reason: Owner decision 2026-11-01: defer to the existing Aspire-in-CI follow-up (`sprint-change-proposal-2026-06-22-ci-release-retier.md`). The lane is not gated, so nothing breaks today.

## Deferred from: code review of spec-5-5-internal-and-domain-service-trust-boundary.md, Group D (2026-11-01)

- source_spec: `_bmad-output/implementation-artifacts/spec-5-5-internal-and-domain-service-trust-boundary.md`
  summary: Publish-mode and deployment topology give domain services no `APP_API_TOKEN` and no workload-client wiring (medium).
  evidence: The post-build review of `c4d5455a3` (Group D: BH-3, AA-8, EC-1, EC-3) found that `src/Hexalith.EventStore.AppHost/Program.cs:421-426` adds `WithGeneratedEventStoreAppChannelToken()` for `sample` and `tenants` only under `IsRunMode`, and the Dapr manifest never emits sidecar environment. As a result, `aspire publish` and the `deploy/README.md` runbook (around lines 162-177, where only EventStore gets `dapr.io/app-token-secret`) produce a `sample` domain service that fails startup outside `Development`. Since Story 5.5 that service needs `APP_API_TOKEN` plus the `Authentication:JwtBearer` contract. The only record of this handoff was a code comment ("Stories 5.6-5.8 own deployment topology parity"); this entry is the first ledger record.
  reason: Owned by Stories 5.6-5.8 (AppHost component loading, production Dapr component and ACL parity, runtime topology drift), all backlog. The Story 5.5 spec forbids claiming that topology parity.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-5-internal-and-domain-service-trust-boundary.md`
  summary: The deployment and troubleshooting guides do not cover the Story 5.5 trust-boundary requirements (medium).
  evidence: Group D (BH-1, BH-2). `docs/guides/deployment-kubernetes.md`, `deployment-docker-compose.md`, `deployment-azure-container-apps.md`, `deploy/README.md` and the `samples/deploy/kubernetes` annotations still provision `APP_API_TOKEN` for the gateway only. They do not cover the domain-service channel token and JWT contract, or EventStore's `Authentication:WorkloadIssuer` client. Under the default `Direct` transport, `deploy/dapr/subscription-projection-changed.yaml` is stale. `docs/guides/troubleshooting.md` has no entry for denial event 5501 reason codes, `403 operation-not-granted`, `503 administrator-verifier-unavailable`, events 5511/5541/5551, Tenants events 2005/2006, or domain-service route-inventory startup failures.
  reason: Owned by Story 5.9 (deployment and operator documentation alignment, backlog).
- source_spec: `_bmad-output/implementation-artifacts/spec-5-5-internal-and-domain-service-trust-boundary.md`
  summary: Two Story 5.5 paths have never been exercised live: the Keycloak workload-token exchange against the shipped realm, and the Development bootstrap token through the real gateway (medium, unverified live).
  evidence: Group D (VG-1, AA-5). No test requests a client-credentials token from the shipped `hexalith-realm.json`. `AppHostTrustBoundaryModelTests` parses the JSON, `JwtWorkloadAssertionIssuerTests` fakes the endpoint, and `KeycloakAuthenticationTests` (Tier 3, not run in CI) never requests a workload token. So a realm whose optional scopes Keycloak does not grant, or whose `aud` carries an extra value, would make EventStore discard every token (5511) and deny every Keycloak-mode domain-service call with no failing test. Separately, the Tenants Development bootstrap token is validated only against `TokenValidationParameters` the test writes itself (`TenantBootstrapHostedServiceTests`). It is never posted to the real `CommandsController`. The spec's "Not run / residual risk" note records only the Keycloak half.
  reason: Needs a Keycloak/Aspire lane that CI does not run. Fold into the Aspire-in-CI follow-up (`sprint-change-proposal-2026-06-22-ci-release-retier.md`). When it lands, add a workload-token claims test (`azp`, exact `aud`, exact `eventstore:operation`) and a gateway-hosted bootstrap acceptance test.
- source_spec: `_bmad-output/implementation-artifacts/spec-5-5-internal-and-domain-service-trust-boundary.md`
  summary: Widen D-3: more Tenants security tests from Story 5.5 run in no blocking CI lane (medium).
  evidence: Group D (VG-3). Besides the two classes D-3 names, three classes are the only checks of the following, and neither repository's CI runs them:
    - `TenantBootstrapHostedServiceTests`: the bootstrap `sub` equality check and Development-only signing.
    - `CommandApiRuntimeIntegrationTests` and `DomainServiceEndpointsTests`: the real Tenants host denying forged `/process` and `/project` calls and stripping unverified admin flags.

    Removing the `sub` check or the `IsDevelopment()` guard would ship unnoticed.
  reason: Same blocker and owner as D-3 (`ci.yml` is an OQ8 worktree-hashed gate input; Tenants CI is package-mode). This entry only widens D-3's scope.
- source_spec: `_bmad-output/implementation-artifacts/spec-8-5-policy-and-key-lifecycle-mechanics.md`
  summary: Define and prove same-type mutable getter correlation for ordinary personal-data policies before domain policy integration.
  evidence: `PersonalDataDiscovery` checks the post-serialization child's type but not its identity/value against the exact serialized JSON; an `IPersonalDataPolicy` using the typed `Owner` can decide on a different same-type object and omit protection. The approved exactly-once serialization contract does not define a safe way to compare or snapshot that owner. Review pass 8 EC1/EC3; resolve before Story 8.9 domain adoption and G5.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-5-policy-and-key-lifecycle-mechanics.md`
  summary: Before Story 8.7 host wiring, require restore admission to bind backup fence, lifecycle workflow, and Reserved-key creating-operation identities to live authority.
  evidence: Pass-10 blind review confirmed Accepted can be returned for differing fence approval ID/write mode/deployment generation, lifecycle operation ID, or Reserved key CreatingOperationId; this internal seam does not import records yet, so the workflow contract and regressions must settle exact backup/live identity before traffic.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-5-policy-and-key-lifecycle-mechanics.md`
  summary: Define how erasure completion detects a selectively missing scope index when wrapped keys may still exist.
  evidence: Pass-10 edge review found absent head plus absent page zero is treated as an empty index. Qualified writers are atomic, but selective provider loss or repair has no demonstrated history proof; establish a reachable failure model and durable evidence before production erasure claims.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-5-policy-and-key-lifecycle-mechanics.md`
  summary: Bound reconciliation scheduling latency when one work page has many ready full-duration lifecycle drains.
  evidence: Pass-10 edge review traced serial work-page processing into ResumeAsync, which can wait a fresh 60 seconds per ready drain and delay other roots for hours. Preserve the 60-second proof and claim fencing while qualifying fair scheduling before host integration.

## Deferred from: code review of spec-2-16-bounded-signalr-detail-metadata.md (2026-11-06)

- source_spec: `_bmad-output/implementation-artifacts/spec-2-16-bounded-signalr-detail-metadata.md`
  summary: ASP.NET Core SignalR server and backplane logs have never been captured over a real hub to check them for metadata values above Debug (medium if true, unverified).
  evidence: Acceptance Auditor. `SignalRDetailMetadataConformanceTests` mocks `IHubContext` and captures only the `SignalRProjectionChangedBroadcaster` and `EventStoreSignalRClient` logger categories. No leaking EventStore source path is known. Whether the SignalR stack logs invocation arguments above Debug is unverified.
  reason: maybe-false. To settle it, run a real hub (TestServer + `HubConnection`), capture every logger category above Debug, and send a marker metadata value. If NFR5's "framework logs" means EventStore's own logs, close this as satisfied.

## Carry-forward from: Story 8.7 EventStore contract/backend phase (2026-11-07)

- source_spec: `_bmad-output/implementation-artifacts/spec-8-7-server-persistence-and-snapshot-integration.md`
  summary: Keep generic Server activation gated on qualified Platform backend, capacity and retained host/restore/history obligations.
  evidence: First-phase neutral Contracts/Dapr transport and explicit authority profiles are implemented and unit-tested; Enabled registration refuses activation before hosted services. The checked-out Platform component has no `PayloadKeyBackend`, `payload-key-v1` or `rsa-3072` implementation under `infrastructure/Hexalith.Platform.Custody.Dapr`; real OpenBao/Dapr conformance and its component/profile/source identities remain unavailable. `PayloadKeyIndexes.SetScopeEntry`/`SetInventoryEntry` still rewrite every addressed page, and `ErasureStateRegistry._observations` remains an unbounded lifetime dictionary. The existing Story 8.5 capacity and erasure-memory entries therefore remain open. Carry their shared PF-02/key namespace (`keyPrefix: none` or one fixed shared prefix), environment-wide root enrollment/inventory, fresh host incarnation after capability lapse, durable root-removal proof, separately approved authority-generation transition, exact backup/live fence/lifecycle/Reserved-operation identities and fair reconciliation obligations into host integration. Retain Story 8.4's identity-history route, legacy JSON bounds and ordinary `$enc` field inventories before routing retained history. No stored-data scan or production qualification ran in this phase.
  reason: The approved on-premises supplement permits this EventStore phase independently and explicitly requires separately scoped Platform qualification and capacity completion before Server wiring. Existing ledger entries and their owner decisions are preserved. Story 8.6 remains incomplete/deferred; Story 8.8 must separately reconcile its on-premises release path before publication. Both future projects remain non-packable and the manifest remains 14.

## Deferred from: build review of spec-2-17-generated-code-and-generator-build-quality.md (2026-11-07)

- source_spec: `_bmad-output/implementation-artifacts/spec-2-17-generated-code-and-generator-build-quality.md`
  summary: No build enforces the repository naming rules (IDE1006) or formatting rules (IDE0055), so the Story 2.17 style gates cannot catch naming or formatting drift in generated or generator code.
  evidence: `.editorconfig` sets only `dotnet_naming_rule.*.severity`, which builds ignore. No `dotnet_diagnostic.IDE1006` or `IDE0055` severity exists anywhere. The rule as written (`_camelCase` for every private field) conflicts with practice: hand-written `src/` has 444 PascalCase private const and static readonly fields, and the emitter writes `JsonOptions` and `MaxHeaderValueLength`.
  reason: This predates the story and applies repo-wide; OR26 limits NFR13 to the existing build-quality contract. Two owner decisions are needed before enforcing: should the naming symbols exclude const and static readonly fields, and should IDE1006/IDE0055 become build severities repo-wide?

- source_spec: `_bmad-output/implementation-artifacts/spec-2-17-generated-code-and-generator-build-quality.md`
  summary: Sample.Api's emitted REST-generator file path (about 268 characters plus the clone root) may exceed Windows MAX_PATH now that `EmitCompilerGeneratedFiles=true` (medium if true, unverified).
  evidence: The path is `samples/Hexalith.EventStore.Sample.Api/obj/<cfg>/net10.0/generated/Hexalith.EventStore.RestApi.Generators/Hexalith.EventStore.RestApi.Generators.RestApiGenerator/Hexalith.EventStore.RestApi.Hexalith.EventStore.Sample.Api.Generated.CounterRestController.Controller.g.cs`. CI and the owner build on Linux. Code review on 2026-11-14 measured it under `net11.0` at 268 (Debug) or 270 (Release) characters relative to the repository root. It is past 260 before the clone root is added, so only the Windows toolchain behaviour remains unverified.
  reason: maybe-false. To settle it, build Sample.Api on Windows from a typical clone path with both VS MSBuild and `dotnet build`, long paths disabled. If it fails, shorten `CompilerGeneratedFilesOutputPath` or the generator hint names.

## Approved carry-forward: Dapr/Kubernetes payload successor (2026-11-08)

- source_spec: `_bmad-output/planning-artifacts/sprint-change-proposal-2026-11-08.md`
  summary: Gate Story 8.7 on the new 8.12 Dapr/Kubernetes crypto and wrapped-key profile, latest-runtime qualification and retained capacity/state/fleet/restore obligations.
  evidence: The owner approved P1–P7 with “continue and approve.” The custom OpenBao payload binding prerequisite is superseded for the selected on-premises successor; its implemented first phase and earlier records remain historical. Stock runtime 1.19.1 still returns 501 for subtle APIs; streaming DEK encryption produced a 689-byte local diagnostic wrapper, requiring approved independent key-record version/bounds/authority and real Kubernetes/gRPC qualification. Platform owns versioned key Secrets, provisioning/rotation/RBAC, custody/copy backup and recovery, and target rehearsal. Event V2 reader support alone cannot admit a reader without the new key-record capability.
  reason: Preserve the existing index-capacity and unbounded-erasure-observation entries, shared PF-02 namespace/enrollment, host-incarnation, restore-identity, authority-generation and retained-history obligations. None is closed or weakened by technology selection. Story 3.21/Builds own runtime/CLI 1.19.1 qualification/adoption; SDK stays 1.19.0. Ordinary OpenBao secrets and deferred Azure 8.6 remain separately owned. Story 8.8 alone owns the qualified 14-to-15 engine release transition; current inventory stays 14 and both future projects stay non-packable.

## Deferred from: owner closure of spec-3-21-latest-stable-dapr-runtime-refresh.md (2026-11-09)

- source_spec: `_bmad-output/implementation-artifacts/spec-3-21-latest-stable-dapr-runtime-refresh.md`
  summary: On Dapr 1.19.1, five durable-broker guarantees fail. They are RabbitMQ credential rotation, pressure and missing binding, and Kafka credential rotation and pressure. No broker can be selected until each is remediated or accepted as an owner exception.
  evidence: Hosted runs 42532773702 and 42532776864 on `0a6725d51` reproduce the same five failures (Kafka 10/12, RabbitMQ 9/12). RabbitMQ: a stale credential times out (599) instead of being denied. Under the measured reject-publish/max-length-4 policy, three acknowledged IDs are missing at the readback bound, because publishSync logs failed confirms and returns nil. A publish to a physically unbound queue returns 204, because the component uses `mandatory=false`. Kafka: an existing session keeps publishing after its deny-ACL is applied. Under pressure, two acknowledged IDs are missing at the bound.
  reason: Platform's `docs/implementation/story-4-17-local-broker-dispositions-2026-11-10.md` finds Kafka `connections.max.reauth.ms` and a RabbitMQ alternate exchange inapplicable to their vectors. Bounded reconnect/outbound-timeout and consume-retry/rebalance experiments remain unproven. RabbitMQ pressure separately requires a released runtime embedding the upstream negative-confirm fix; RabbitMQ missing binding separately requires upstream mandatory/return handling. All remedies need full requalification on accepted hosted workers; any exception needs owner authority. The owner closed the refresh slice instead of starting another pass. The parent Story 3.21 stays `in-progress` for Platform, Builds, AD-26 and Story 4.16.
  status: reopened 2026-11-11 by the owner's “yes” to Platform-owned remediation; the approved `spec-3-21-platform-broker-configuration-input.md` now supplies the separate explicit profile, bounded input and schema-3 verification seam. No infrastructure or CI has run in this enabling slice; Platform still supplies concrete configuration and requires accepted execution scope and runner support. Platform's `docs/implementation/story-4-17-local-broker-dispositions-2026-11-10.md` finds the historical reauthentication/alternate-exchange suggestions inapplicable to these vectors. All five failures remain unresolved; no exception, new qualification or Platform execution acceptance is inferred.
  update: 2026-11-13 — Platform candidate-02 run 43386723091 at Platform `4d66ff5584e4f62239551bb02311649334171a84` / EventStore `495dd24943031ec75e2822c6168ada3c8b9fdb82`, original configuration SHA-256 `b8601e3a6d4e8460d039573ca2f7e1728e52aa67e61fc0710d74cab5d072580b`, supplies the latest independently verified 20/24 result with credited cleanup. Technical qualification remains FAIL: RabbitMQ rotation, pressure and missing binding, plus Kafka pressure. Kafka rotation passed once; its historical failure remains unadjudicated, so all five historical guarantees remain REJECTED/open. The existing 19/24 evidence above is historical. See the dated reconciliation and immutable Platform assessment/intake links in `spec-3-21-production-dapr-runtime-pin-and-durable-broker-qualification.md`. EventStore must adjudicate Kafka pressure-fault feasibility and rotation evidence; RabbitMQ awaits supported NACK/retry/cancellation, credential-error and mandatory/return delivery, then Builds alignment and Platform full-matrix execution. Current 94-input profile admission passes; it is no broker guarantee. No successor diagnostic plan, execution, exception, inventory/profile acceptance, AD-26 ratification or broker selection is accepted by this factual reconciliation. Platform 4.17 and EventStore 3.21 stay in-progress; production eligibility FAIL and selection null.
  successor_assessment: 2026-11-13 — Proposed evidence/acceptance contract at `docs/implementation/story-3-21-broker-remediation-evidence-contract.md`. The supported Kafka Produce-pressure mechanism remains unidentified; current producer/verifier also require the literal byte-rate quota, so a future replacement needs an EventStore evidence-contract change preserving predicates. Rotation needs publisher/generation, effective principal, applied ACL and persisted readback joined per capture; missing historical observations remain unadjudicable rather than supplied by a later PASS. Official releases still lack the NACK backport and complete RabbitMQ retry/cancellation, credential-error and mandatory/return delivery. Platform must decide and complete separately authorized full-packet custody before 2026-12-13T07:40:43Z. This is an owner-decision proposal only: no implementation/execution, runtime pins, five REJECTED/open dispositions, 20/24 technical FAIL, null selection, production FAIL or in-progress parent status changes.
  custody_deadlines: Read-only APIs confirm historical packet expiries 2026-12-08T23:05:01Z (13638347236) and 2026-12-08T23:08:16Z (13638293057), before candidate-02 expiry 2026-12-13T07:40:43Z. Preserve each selected archive under its own digest, complete inventory, original manifest/schema and evidence-authority label; no transfer or custody acceptance is supplied.
  owner_approval: 2026-11-13 — The owner answered “approve” to the bounded offline feasibility/evidence work, rotation minimum criteria, RabbitMQ delivery requirements and per-archive custody criteria. No supported rejecting mechanism, exact instrumentation admission, upstream/Builds delivery, custody destination/roles or exact execution subject is supplied by that approval. The retained-packet recheck leaves historical causality unadjudicable on available evidence, with all five guarantees REJECTED/open and existing parent/qualification states unchanged.
  applied_recommendation: 2026-11-14 — docs/implementation/story-3-21-kafka-bounded-investigation.md applies the pressure stop rule and prepares supported rotation logging, with process/socket, message/request and audit/request joins unresolved. docs/implementation/story-3-21-rabbitmq-upstream-work-packages.md prepares two local drafts, following existing #4697 history; no issue posted or supported delivery. Platform staged four originals with independently checked inventories; hard-linked local names are not independent custody and off-site archive/access is still unidentified in inspected handoffs. All predicates, pins, 24 vectors, five REJECTED/open guarantees, technical FAIL20/24, null selection, production FAIL and in-progress parent statuses remain unchanged.
  completed_handoff: 2026-11-14 — The current reconciliation in docs/implementation/story-3-21-broker-remediation-evidence-contract.md consumes Platform bad341e575ffc936ab8d36705e9bbd142f74604d receipts. Off-site custody of four original ZIPs plus manifest completed before all original expiries with five accepted versions and separate automated readback; retain the shared-host accountability limit, original authority labels and Administrator hold. The manual review is due by December 13, 2026 (Europe/Paris), under the [existing Administrator checkpoint](https://github.com/Hexalith/Hexalith.Platform/blob/bad341e575ffc936ab8d36705e9bbd142f74604d/docs/implementation/story-4-17-custody/post-review-verification.md#administrator-checkpoint-and-deletion-review); completed transfer does not close this ongoing obligation. RabbitMQ packages are submitted as dapr/components-contrib issues 4764 and 4765; do not file again. Implementation, upstream acceptance and supported runtime delivery remain open. Kafka pressure remains stopped without a supported rejecting mechanism; subsequent rotation feasibility/controlled-association stop rules need a supported completion/discrimination witness or separately accepted alternative design, with principal/applied-ACL/cold-generation gaps separate. Earlier pending-custody/unposted statements are history. EventStore admission, Builds alignment and exact Platform full-matrix execution acceptance remain required; both parents in-progress, five guarantees REJECTED/open, technical FAIL20/24, selection null and production FAIL are unchanged.
  remediation_priority: 2026-11-14 — Owner “apply recommended” selects RabbitMQ Package A (#4764 publish-error/cancellation/reconnect propagation) first, then Package B (#4765 opt-in mandatory publishing with correlated returns), under the existing supported-delivery work. Kafka pressure remains stopped without a concrete supported Produce-rejection mechanism; rotation remains stopped without a supported completion/discrimination witness or accepted alternative correlation design, retaining principal/applied-ACL and cold-generation gaps. A strategic Kafka pressure-contract discussion is a separate decision, not a predicate change. Kafka re-entry stays independent. The EventStore 3.21 maintainer checks existing issues/official releases when this reopened item is discussed in normal sprint planning; record material changes here and in the owning evidence contract with date, URLs, exact release/source identities and remaining gates; retain the waiting disposition if unchanged. No new scheduler or retry. RabbitMQ needs an official supported Dapr release embedding the required fixes, then EventStore exact admission, Builds alignment and a separately accepted Platform full-matrix proposal. A future upstream contribution needs its own concrete scope; none starts here. Original work packages, submitted bodies, full 24-vector comparison, time bounds, custody/December 13 review obligation and qualification/parent states remain unchanged. This records local priority only, not implementation, supported delivery or publication.

  update: 2026-11-14 — Owner-approved RabbitMQ Package A code contribution submitted as [dapr/components-contrib PR #4767](https://github.com/dapr/components-contrib/pull/4767), OPEN at head `96c3259b7c12a476edd208848153d3cf72a8c4f0`, base `440b15349565bb15f7a88636477864e5a9f8cc72`, tree `055ab8a8a908eacb09828847232c94ed1c74b07f`. Exact title/body/head/tree/parent and DCO-signed commit readbacks match the approved Platform package. See the dated code-contribution section in docs/implementation/story-3-21-broker-remediation-evidence-contract.md and Platform's package-a-pr-2026-11-14/submission-receipt.json. This partially addresses #4764; Package B/#4765, real broker/Dapr mapping evidence and supported runtime delivery remain open. Require an official supported Dapr release embedding the required fixes, then EventStore exact admission, Builds alignment and a separate Platform full-matrix proposal. Both parents in-progress, five guarantees REJECTED/open, technical FAIL20/24, selection null and production FAIL remain unchanged; Kafka stop rules, custody and the December 13 review are retained. This is a submission record, not upstream acceptance or runtime adoption.

  package_b_submission: 2026-11-15 — Read-only reconciliation confirms owner-approved [dapr/components-contrib PR #4768](https://github.com/dapr/components-contrib/pull/4768), submitted November 14 and OPEN/unmerged/non-draft at head `c6ba13793f181461afb3c74c9300f5876879861f`, tree `50f8ef2d3d3a240595d6088917f9d51afe04ec3c`, sole parent Package A `96c3259b7c12a476edd208848153d3cf72a8c4f0`, base `440b15349565bb15f7a88636477864e5a9f8cc72`. A/#4767 remains OPEN/unmerged; B includes A+B and any rebase needs a newly checked exact diff and approval. The owning evidence contract links Platform `f6f85032598865b9123f16364448bfd02c0ff5b0` submission/readback receipts; all 17 proposal and 11 publication commitments pass. Official Dapr 1.19.1 still embeds components 1.19.0. Supported delivery, EventStore exact admission, Builds alignment and a separately accepted Platform full-matrix proposal remain open. Existing offline broker/Platform tests pass 25/32; no new broker or Dapr runtime execution. Both parents in-progress, five guarantees REJECTED/open, technical FAIL20/24, selection null, production FAIL, Kafka stop rules and custody/December 13 review remain unchanged.

## Deferred from: build of spec-8-12-dapr-kubernetes-cryptography.md (2026-11-10)

- source_spec: `_bmad-output/implementation-artifacts/spec-8-12-dapr-kubernetes-cryptography.md`
  summary: Restore distinct `Unavailable` and `Denied` outcomes for the Dapr Kubernetes crypto backend before Story 8.7 enables it. Today every provider failure is reported as `ConsistencyMismatch`.
  evidence: Dapr.Client 1.19.0 `EncryptAsync`/`DecryptAsync` run the gRPC duplex stream inside `Task.Run`. They catch failures and rethrow them from an `OnException` handler on that background task, then complete the output channel normally (decompiled `Dapr.Client.Crypto.EncryptionStreamProcessor` and `DaprClientGrpc`). On the real kind lane (12/12, daprd 1.19.1), a denied ServiceAccount, an RBAC-ungranted or missing Secret, a stopped sidecar and a tampered envelope all returned empty output. Under amendment §7 that empty output is `ConsistencyMismatch`. The rethrown exception becomes an unobserved task exception; no repository code subscribes to `TaskScheduler.UnobservedTaskException` today, so this leak channel is latent, not active.
  reason: The owner chose "Accept + track" on 2026-11-10. The behavior is fail-closed and within the PRD's conservative stock-error allowance. Distinct outcomes need one of two things: an amendment revision that calls the generated Dapr gRPC client (`EncryptAlpha1`/`DecryptAlpha1`, from transitive Dapr.Protos) with a sidecar endpoint/token setting, or an upstream SDK fix. Either one needs re-approval of new digests and a live re-run. Until then outages get no retry, the executor's circuit breaker rarely opens (it counts only `Unavailable`/`Ambiguous`, which here come only from budget expiry), so requests keep reaching a dead sidecar, audits read `consistency-mismatch`, and no host may log unobserved task exceptions without first scrubbing them.
  resolution: Implemented 2026-11-10 by `spec-dapr-crypto-error-outcomes.md` (Story 8.7 gate 2) under amendment revision 3 (normative `14eb081c…`, effective authority `29ec8546…`; owner Option A). `DaprCryptographyGrpcTransport` calls the generated `Dapr.Protos` 1.19.0 `EncryptAlpha1`/`DecryptAlpha1` client on the calling task with the request `Dapr.Client` 1.19.0 sends, resolving the endpoint and API token through `DaprDefaults`; each call's gRPC status reaches the unchanged §7 mapping, partial output is cleared, and no background task exists, so the unobserved-exception channel is closed. The unit lane covers every §7 status at write, at read, mid-stream and on a locally ended call; the kind lane proves `Denied` (missing or wrong API token), `Unavailable` with executor retry and an open breaker (zero transport attempts), and legacy-envelope compatibility in both directions. A denied ServiceAccount still maps to `ConsistencyMismatch` because daprd reports it as `Internal` (entry below).
  status: done 2026-11-10

- source_spec: `_bmad-output/implementation-artifacts/spec-8-12-dapr-kubernetes-cryptography.md`
  summary: Story 8.7 inherits four 8.12 obligations that have no code enforcement yet: the two-phase inventory rollout, retirement proof, wiring of the new options, and scrubbing of unobserved exceptions.
  evidence: Amendment §4 allows `RetainedKeys`/`CurrentWriteKey` changes only by a two-phase rollout (add to `RetainedKeys` everywhere, then switch the write key), and allows removing an address only after the KEK inventory proves no record is still bound to it. No startup or admission check enforces either today; a member can drop a retained address and turn its records unreadable (fail-closed). `DaprCryptographyPayloadProtectionOptions` is loaded and validated but not registered in DI, since Enabled registration still refuses to start. Any host that logs `TaskScheduler.UnobservedTaskException` would receive the SDK's rethrown `RpcException`.
  reason: Review pass 1 (finding B12) deferred this. Amendment §6 and the frozen Never list assign generation rollout, Server wiring and Enabled activation to Story 8.7. That story must add startup checks that compare the configured inventory with the persisted KEK inventory, apply the rollout order, register the backend, and keep unobserved-exception logging scrubbed or disabled.
  note: 2026-11-10, amendment revision 3 (`spec-dapr-crypto-error-outcomes.md`). The crypto path no longer has the SDK's background rethrow, so it needs no unobserved-exception scrubbing. Instead, 8.7 must create the transport once through `DaprCryptographyGrpcTransport.Create(IConfiguration)`, with the sidecar endpoint and `DAPR_API_TOKEN` supplied. It must share that one transport across backends as a singleton and dispose it at shutdown.

## Deferred from: code review pass 2 of spec-8-12-dapr-kubernetes-cryptography.md (2026-11-10)

- source_spec: `_bmad-output/implementation-artifacts/spec-8-12-dapr-kubernetes-cryptography.md`
  summary: The retained Azure Key Vault backend can leave reservations pending forever and keys `RewrapPending` forever, the same way the Dapr backend could before amendment revision 2.
  evidence: `AzureKeyVaultPayloadProtectionBackend.ReconcileAsync` always returns `Ambiguous`, which `V097_PostDispatchAmbiguityIsNeverReplayedOrReconciledAsMissing` pins. `PayloadProtectionReconciler.ReconcileReservationAsync` and `PayloadKeyRotationCoordinator` rewrap reconciliation resolve only on `Missing`. So an interrupted Azure wrap with no key record, or an interrupted rewrap, never resolves. Azure `wrapKey` keeps no provider-side state. Medium, unverified live, because Azure 8.6 is deferred and no Azure lane ran.
  reason: This predates 8.12, and the Azure profile has its own approved authority. Fixing it would mean an 8.6 amendment applying the revision 2 reasoning, or an operator quarantine path. Decide when Story 8.6 resumes.

- source_spec: `_bmad-output/implementation-artifacts/spec-8-12-dapr-kubernetes-cryptography.md`
  summary: Refresh the Story 8.12 "Current reconciliation" paragraph in `planning-artifacts/epics.md` with the qualified facts.
  evidence: It still says the local wrapper was "689 bytes" and that a "proposed 2,048-byte successor bound" needs acceptance. The approved amendment freezes 2,048 bytes; real SDK envelopes are a fixed 666 bytes with no embedded key name; and Reconcile returns `Missing` for this backend under revision 2. `epic-8-context.md` is compiled from that paragraph, so regenerating the context would restore the stale text.
  reason: `epics.md` is a planning artifact, normally changed at story closure or through correct-course. Update it at 8.12 closure.

## Deferred from: code review of spec-payload-protection-capacity-fixes.md (2026-11-10)

- source_spec: `_bmad-output/implementation-artifacts/spec-payload-protection-capacity-fixes.md`
  summary: Make Story 8.7's rotation driver call whole-inventory verification at rotation start and before old-version retirement, and give that verification a design that scales (medium).
  evidence: Review findings BH2 and BH5. Per owner decision D1, per-key rewrap now verifies only its own memberships, and `PayloadKeyRotationCoordinator.VerifyInventoryAsync` has no production caller. No 8.7 task records the obligation to call it. It is also bounded twice over. A non-empty inventory hits per-entry key and scope reads at about 1,300–2,000 entries. An emptied inventory hits the conservative whole-index preflight (64 KiB per declared page, owner-accepted 8.5 P4-B10) once its peak passed about 255 pages; at 64 entries per page that is about 16,000 entries, against about 65,000 under the old layout. The method also re-reads the full scope index for every inventory entry and scans pages linearly in its reverse check.
- source_spec: `_bmad-output/implementation-artifacts/spec-payload-protection-capacity-fixes.md`
  summary: Stop read-only point proofs from contending with every reservation on the environment-wide KEK inventory head (medium, unverified under load).
  evidence: Review finding BH3, a pre-existing issue. Every reservation for a backend and KEK version writes the same head under its ETag. `PayloadKeyResolver` re-reads that head to confirm each point read, and returns `ProviderUnavailable` after three restarts, so sustained reservation traffic can fail unrelated decryptions. The old full read had a wider window. A possible fix: for read-only proofs, a bucket page whose generation is at most the first head's generation already proves membership. Adopting it changes the frozen head–page–head matrix row of this spec. A load test on real Dapr with concurrent reservations and resolutions would settle the impact.
- source_spec: `_bmad-output/implementation-artifacts/spec-payload-protection-capacity-fixes.md`
  summary: Make multi-key restore admission robust to concurrent reservations and to its per-key transaction cost (medium).
  evidence: Review findings EC5 and BH6, both pre-existing; the old restore re-read and compared every inventory page per key. `PayloadRestoreAdmission` reads each backup key's inventory point view separately. A reservation on the same KEK version between two keys moves the head ETag, so `Add` throws Mismatch and the decision becomes `OperatorDecisionRequired`. Each key also adds a key compare and a bucket-page compare to one transaction, which caps an admitted aggregate at roughly 250 keys under 512 operations / 2 MiB. Collect the validated live keys first, read each inventory address once with `ReadInventoryEntriesAsync`, and compare only the heads; per D1 rule 2 the head binds the index. Settle this together with the restore workflow's replay contract when Story 8.7 wires restore.

## Deferred from: build of spec-dapr-crypto-error-outcomes.md (2026-11-10)

- source_spec: `_bmad-output/implementation-artifacts/spec-dapr-crypto-error-outcomes.md`
  summary: A denied Kubernetes ServiceAccount (or a Secret its Role does not grant) reaches the Dapr Kubernetes crypto backend as `ConsistencyMismatch`, not `Denied`.
  evidence: daprd 1.19.1 (`crypto.dapr.kubernetes.secrets`) returns gRPC `Internal` when the Kubernetes API refuses the Secret read with 403. Amendment §7 classifies by status only, never by message text, so `Internal` is `ConsistencyMismatch`: no executor retry, audit reason `consistency-mismatch`. The kind lane's `pp-denied` and ungranted-Secret cases assert exactly that. `Denied` is reachable from `PermissionDenied`/`Unauthenticated` statuses and is proven on the lane by a missing or wrong per-run API token.
  reason: The owner accepted this on 2026-11-10 (spec-dapr-crypto-error-outcomes.md user decisions). It is fail-closed. Distinguishing the 403 would need either message-text classification, which §7 forbids, or an upstream daprd/components-contrib change that maps Kubernetes 403 to `PermissionDenied`, followed by a runtime-lock bump and a live re-run. Revisit when Dapr ships that mapping.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-dapr-crypto-error-outcomes.md`
  summary: A long-lived `DaprCryptographyGrpcTransport` may keep failing calls as `Unavailable` after its sidecar restarts, until the gRPC channel's reconnect backoff (up to 120 s) allows a new connection. Severity if confirmed: medium. Unverified.
  evidence: Review pass 1 finding ECH4 (maybe-false). The Kubernetes lane disposes and recreates the transport whenever it restarts daprd, so it never shows how a transport created before the restart recovers. Dapr.Client 1.19.0 built the identical channel (`GrpcChannel.ForAddress`, `ThrowOperationCanceledOnCancellation = true`), so any delay predates this change. To settle it, add a live case that keeps the pre-stop transport across `StopSidecarAsync`/`StartSidecarAsync` and measures how long it takes to serve again. If recovery is slow, set `GrpcChannelOptions` reconnect backoff in `Create` or recreate the transport when Story 8.7 wires it.
  status: open

## Deferred from: .NET 11 major release (2026-11-12)

- source_spec: `_bmad-output/implementation-artifacts/spec-net11-major-release.md`
  summary: Restore the `platform-package` runner-owned package integration suite in push CI once Platform qualifies the current EventStore/Tenants package cohort (medium).
  evidence: The CI run for `bc19f9344` (43219418920) failed only at `Runner-owned package integration`, with HXP020 before any resource started. Platform `PlatformPackageCatalogQualification.Bind` admits only EventStore 4.0.4/Tenants 7.0.0, 4.1.0/7.0.2 and the private 4.1.0 or 4.2.0/Tenants 7.0.5 purpose, with pinned image digests and the module-manifest SHA-256. The Builds central catalog selects EventStore 4.2.0/Tenants 7.0.7. The suite composes those published packages, not the EventStore candidate. A local Platform draft adds the two measured Tenants 7.0.7 image digests (`ee3c503c` in `/tmp/eventstore-platform-net11-t707-20261112`, unpushed), but Platform `main` CI is red (tuple run 43228973565) and no Platform release qualifies the cohort.
  reason: Owner decision on 2026-11-12: drop the gate so the .NET 11 major release can ship. `domain-ci-v2.yml` requires a non-empty integration profile, so `ci.yml` calls `domain-ci.yml` at the same Builds pin `6ad5854a`, which keeps the same build, unit and consumer-validation steps. To restore, return to `domain-ci-v2.yml` with `integration-test-profiles: platform-package`, `integration-test-reference-owners: tenants` and the two pull-only registry secrets, and bump the Platform gitlink to the release that qualifies the cohort.
  status: open

## Follow-up to: .NET 11 major release (2026-11-13)

- source_spec: `_bmad-output/implementation-artifacts/spec-refresh-dependencies-and-release-2026-11-13.md`
  summary: Complete the existing owner-approved Platform integration deferral by omitting its leftover module preparation input from standalone producer CI.
  evidence: `module-manifest` in `ci.yml` still invoked shared `prepare-module-build` before compilation after the 2026-11-12 switch to `domain-ci.yml`. Its strict catalog/image identity check rejects the current EventStore 5.0.0/Tenants 7.0.7 cohort. The input is now omitted; the module tool remains pinned and the package integration suite remains declared in the module manifest.
  reason: This completes the 2026-11-12 owner decision recorded above. Standalone Release package build, restore prerequisites, all configured unit tests and consumer validation remain blocking. Shared identity checks are unchanged and no Platform tuple qualification is claimed. Restore `module-manifest` together with the `platform-package` profile, reference owners, pull-only registry secrets and a qualified Platform release when closing the original deferral.
  status: open — Platform qualification and restoration remain deferred.

## Deferred from: build of spec-dw-234-119-483-203-158-fail-closed-hardening.md (2026-11-14)

- source_spec: `_bmad-output/implementation-artifacts/spec-dw-234-119-483-203-158-fail-closed-hardening.md`
  summary: Move the remaining fixed-value `AddEventStoreDaprServiceInvocation(appId, apiToken)` callers to the per-send `AddEventStoreDaprServiceInvocation<TState>` overload so a rotated DAPR API token is picked up without a restart (follow-up to DW-161, low).
  evidence: The platform per-send overload exists (`b6c903d0d`), but these hosts still pass a token read once at startup: `src/Hexalith.EventStore.Admin.UI/AdminUIServiceExtensions.cs:122`, `samples/Hexalith.EventStore.Sample.Api/Program.cs:42`, `samples/Hexalith.EventStore.Sample.BlazorUI/Services/SampleUiGatewayServiceExtensions.cs:22`, `src/Hexalith.EventStore.Testing/OwnerSourceRead/OwnerSourceReadServiceCollectionExtensions.cs:47`, and in Hexalith.Tenants `src/Hexalith.Tenants.Api/Program.cs:145` and `:152` (also `src/Hexalith.Tenants.UI/Extensions/TenantsUiServiceCollectionExtensions.cs:157`).
  reason: Out of scope for the fail-closed hardening spec, which closed DW-161 on the platform capability only. The Tenants callers belong to Hexalith.Tenants and need a change in that repository.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-dw-234-119-483-203-158-fail-closed-hardening.md`
  summary: Decide whether the aggregate read paths (`GetEventsAsync`, `ReadEventsRangeAsync`, `GetStreamMetadataAsync`) should require `SourceProofCodec.IsQualifiedEmpty` before treating `CurrentSequence == 0` metadata as a touched-empty stream (medium).
  evidence: Review triage row 1 (blind hunter, edge-case hunter, verification-gap other findings). `EventStreamReader.cs:63` and `EventPersister.cs:116-118` reject zero metadata unless it is a qualified empty seed, and `EventStreamReaderTests.RehydrateAsync_InvalidMetadata_ZeroSequence_ThrowsException` pins that. The read paths accept any zero (P4-8P comment at `AggregateActor.cs:2570-2574`), and DW-483 aligned `GetEventsAsync` with them as the frozen spec required. For corrupt unqualified zero metadata, commands now fail with "Invalid aggregate metadata" while projection delivery reads `[]` and logs `NoEventsFound` (`ProjectionUpdateOrchestrator.cs:296-321`).
  reason: The frozen spec matrix orders `CurrentSequence == 0 → []`, so gating on seed proof needs an owner decision on the read-versus-write contract.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-dw-234-119-483-203-158-fail-closed-hardening.md`
  summary: `deploy/README.md:46` documents the event `cloudevent.id` as `{correlationId}:{sequenceNumber}`, but events publish the persisted `messageId` (low).
  evidence: Review triage row 17. `docs/concepts/event-envelope.md:253` and `:276` state that `cloudevent.id` is the persisted EventStore `messageId` and warn against deriving identity from correlation ID and sequence; `EventPublisher` keys `cloudevent.id` on `MessageId`. Pre-existing, not caused by this change.
  status: done 2026-11-23
  resolution: The deployment guide identifies the stable CloudEvent source and persisted event message ID. EventPublisherTests verify the published metadata.

## Deferred from: bmad-build intake of Story 9.2 (2026-11-15)

- source_spec: none
  summary: Build the Story 9.2 guarded-transition seal workflows (ACs 5, 7, 8) — six dedicated transition workflows whose validators retrieve a passing result from the GitHub Actions API for the exact head SHA, workflow-file digest and authenticated CI identity, plus predecessor re-validation from the pinned commit and its negative fixtures.
  evidence: Owner chose "Split" at the bmad-build multi-goal check on 2026-11-15. The gate matrix, owner-role registry, Assurance Control validator and fixture/live CI (ACs 1–4, 6) merge and are tested on their own; the seal workflows depend only on the matrix schema and are a separate PR. AC 9 (G-RUNTIME-PARITY evaluation) stays follow-on work per its own text.
  status: open

## Deferred from: code review of spec-9-2-phase-4-high-risk-gate-matrix-and-assurance-control.md (2026-11-15)

- source_spec: `_bmad-output/implementation-artifacts/spec-9-2-phase-4-high-risk-gate-matrix-and-assurance-control.md`
  summary: Inputs for the deferred Story 9.2 seal-workflow work: per-transition seal records, OR13 enforcement of the `high-risk-nfr-story-done` transition, and platform verification of attestation authenticity, timestamps and author identity.
  evidence: Review findings BH-05, BH-06, BH-09 and BH-13. The v1 matrix carries one `seal` per row, but OR10 binds a seal to one guarded transition. The offline validator trusts self-declared Git dates, `created_at` and the row's `author`. The high-risk NFR set is inconsistent in the PRD: `prd.md:711` lists NFR7, NFR12 and NFR16, while SM3 (`prd.md:546`) and §11.2 list NFR1–NFR4, NFR7, NFR10–NFR11 and NFR14–NFR17, so the transition cannot yet name its NFRs.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-9-2-phase-4-high-risk-gate-matrix-and-assurance-control.md`
  summary: Reconcile the remaining planning text that still makes the deleted Story 9.1 tooling a prerequisite: PRD OR28 (`prd.md:763`, "Until this exists, no gate-closing implementation handoff is authorized") and the Epic 9 implementation note (`epics.md:397`, "or the Story 9.1 workflow").
  evidence: Review finding BH-12. Approved clarifications now exempt Stories 9.3 (2026-11-09) and 9.2 (2026-11-15), but OR28 and the epic note still state the old rule, and Stories 9.4 and 9.5 have no clarification. The text predates this change.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-9-2-story-5-3-nfr-completion-adapter.md`
  summary: Add guarded concurrent business-source edit tests for both completion targets before claiming any genuine complete Story 5.3 completion.
  evidence: Review VG2 traced the final inventory check at the atomic write boundary; current genuine NFR4 evidence cannot reach a positive write. Do not replace this prerequisite with fabricated business PASS. Historical local progress on 2026-11-16 is recorded in spec-9-2-story-5-3-guarded-concurrent-write-proof.md: a new explicit driver uses real private Git identities, complete fresh Story 5.3 evidence and synthetic HTTP facts. Run-4 proves the spec positive write and final-preparation SOURCE_MISMATCH with preserved edit/destination and removed tempfile after three complete passing executions. Tracker evaluation then genuinely fails KeycloakAuthenticationTests.ConcurrentTenantCommands_EventsRemainIsolated at the unchanged 15-second HTTP timeout under high load; tracker positive/race paths and six-execution overall PASS remain unproven. Private head f21ddd9cc0a59019569b0582e872d486fae9ee30, tree 62151abf8c04f596b928e8b2111632d197e82951, inventory 224ea7c7a527e2ca42f0cbf571e34bdc987570282962fbd8147133b68b9bbf85 bind the observed partial proof; later concurrent production HEAD 0be0c922883d4ea61b18e843e24472162261d934 is preserved and needs a fresh capture. Earlier failures remain historical FAIL; no live assurance, NFR/readiness or parent closure is claimed. Resumption run-5 against shared d8171e6cc18cd4b67ea310822b36e49d007fa2ec captures current v2 code and refuses its first evaluation for the static unknown-field canary in ProductionProfileV2Tests.cs: 20/21 lanes PASS, 688/689 .NET cases, scripts 56/56, probes 7/7 and authentication 29/29. No writer is reached. Its private head/tree is 4f95a073a6ac6f06a4d741127c728f19f58000a6 / fa25ffb3f907f040c4483c0e7e3d5c9ed95ee2ea; inventory 0736497f0a569f41efeb7a3c28f17c7e8f924fb227889b47d02bcd4067380003 binds 19,318 source files and nine root gitlinks. The equivalent runtime-canary prerequisite repair retains non-echo coverage; fresh complete profile, publication-authority and scanner checks pass 235/235, 25/25 and 299/299. The failed isolated Aspire baseline and exact-owned recovery remain explicit limitations. Six fresh passing business executions and both target outcomes remain required; VG2 stays open. Subsequent fresh run-6 completes the local VG2 proof: six complete genuine PASS executions, 126/126 fixed lanes, 4,134/4,134 .NET cases, 336/336 scripts and 42/42 probes. Both targets pass their real guarded write after fresh shared consumption; both final-preparation source edits return SOURCE_MISMATCH, reach the boundary once, preserve edit/destination and remove the tempfile. Private head/tree e83513343fa13224510d834fbba0e73964b90658 / 24a05aa7561966737417a37b9735055e355413f1 and common inventory d063e8c0499f7fbe11bd0ac79ffd4ffeb52a22c8e34595b36849cb586683f5ad bind 19,318 source files and nine root gitlinks. The full individual transition suite also passes 43/43. Owned children, exact-owner authentication containers and wrapper scratch are cleaned. Historical failures and the failed pre-edit Aspire resource-state baseline remain explicit; platform facts are synthetic and no live approval/seal/CI, whole-NFR/readiness or parent closure follows.
  status: done 2026-11-21
  resolution: Historical six-execution run-6 proves its exact pre-review subject. Two review log-path fixes pass 37 adapter controls; fresh run-7 proves both positive writes and the spec race but its final tracker-race consumption fails the unchanged 15-second concurrent-tenant authentication request (28/29). Run-8 captures the concurrently advanced source/root gitlinks but fails its first sample-host startup exception assertion (688/689 .NET cases; authentication 29/29); no writer is reached. Current-head driver controls pass 4/4 and cleanup finishes. Step-04 halts with the slice in-review and parent 9.2 in-progress; patched-driver completion remains open. Full diagnostics/identities and the current audit-policy reconciliation prerequisite are recorded in the owning spec; older PASS evidence grants no authority over the new source. Audited run-audited-3 passes the six-execution proof for the approved replacement plan, including both guarded writes and both final-preparation refusals. The owning guarded-concurrent-write spec binds exact inputs and records the separate focused test on the advanced dependency pins. Live assurance and parent Story 9.2 remain open.

- source_spec: `_bmad-output/implementation-artifacts/spec-9-2-story-5-3-private-authentication-integration.md`
  summary: Correct the concurrent production-profile actor-component naming rule to match AD-5.
  evidence: `docs/architecture/production-profile-v1.md:47` requires every actor component to be named statestore, while `_bmad-output/planning-artifacts/architecture.md` AD-5 reserves that name for EventStore and requires distinct names for other components in a namespace; introduced by concurrent commit f85419d501f279e9a813435aa73538185ad26ada.

- source_spec: `_bmad-output/implementation-artifacts/spec-9-2-story-5-3-private-authentication-integration.md`
  summary: Align the concurrent production-profile documentation's validator and codec claims with delivered functionality.
  evidence: `docs/architecture/production-profile-v1.md:119` describes ProductionProfileValidator.Validate and canonical encoding/decoding, but the concurrent commit contains contract records and no validator or codec implementation; completion remains separate Story 3.19 work.

- source_spec: `_bmad-output/implementation-artifacts/spec-9-2-story-5-3-guarded-concurrent-write-proof.md`
  summary: Respect the existing namespace resolver in the typed Gateway query emitter.
  evidence: BH1: directly appending AssemblyName produces invalid C# for Owner-Client and ignores RootNamespace. RestApiNamespaceResolver already provides the sanitizer. Separately committed generator behavior predates this guarded-write resumption.
  status: done 2026-11-22
  resolution: Typed Gateway bindings share the REST namespace resolver. Compilation tests cover the configured root, sanitized assembly fallback, and a reserved namespace segment.

- source_spec: `_bmad-output/implementation-artifacts/spec-9-2-story-5-3-guarded-concurrent-write-proof.md`
  summary: Validate null attribute result arguments before emitting typed Gateway bindings.
  evidence: BH2: TypedGatewayQueryEmitter dereferences a nullable Roslyn typed constant, aborting generation for otherwise valid declarations. Reviewer reproduced NullReferenceException in scratch; parent confirmed the unguarded dereference. Separately owned generator work.
  status: done 2026-11-22
  resolution: HESREST015 reports null and missing attribute arguments. Source and referenced-contract tests verify that valid bindings still compile.

- source_spec: `_bmad-output/implementation-artifacts/spec-9-2-story-5-3-guarded-concurrent-write-proof.md`
  summary: Reject unsupported typed Gateway result shapes with diagnostics.
  evidence: BH3: void and unbound generic result symbols become illegal generated generic arguments; reviewer reproduced compiler errors and parent confirmed emission lacks shape validation. Separately owned generator work.
  status: done 2026-11-22
  resolution: HESREST015 rejects unsupported result shapes before emission. Tests cover void, unbound generics, ref-like types, and static result types.

- source_spec: `_bmad-output/implementation-artifacts/spec-9-2-story-5-3-guarded-concurrent-write-proof.md`
  summary: Validate effective result accessibility before emitting public typed Gateway methods.
  evidence: BH4: an internal result exposed by the public generated method creates CS0050; the emitter has no accessibility guard. Separately owned generator work.
  status: done 2026-11-22
  resolution: The emitter checks visibility through containing types, generic arguments, and array elements. Tests cover source and referenced internal results and preserve a public nested result inside a static class.

- source_spec: `_bmad-output/implementation-artifacts/spec-9-2-story-5-3-guarded-concurrent-write-proof.md`
  summary: Diagnose static query request declarations before typed Gateway emission.
  evidence: BH5: Collect admits attributed public static classes, which emission uses as parameter and generic argument types; reviewer reproduced CS0721/CS0718. Separately owned generator work.
  status: done 2026-11-22
  resolution: HESREST015 reports static requests before method generation. The regression compiles the valid sibling without emitting a method for the static request.

- source_spec: `_bmad-output/implementation-artifacts/spec-9-2-story-5-3-guarded-concurrent-write-proof.md`
  summary: Traverse accessible nested query declarations or diagnose their unsupported shape.
  evidence: BH6: Collect visits namespace members but never containing types; a public Outer.Query receives no binding. Parent confirmed the traversal and reviewer reproduced omission. Separately owned generator work.
  status: done 2026-11-22
  resolution: Public nested requests in accessible nongeneric containers now generate typed bindings for source and globally available Contracts. Compilation tests cover accessible and inaccessible enclosing types and alias-only references.

- source_spec: `_bmad-output/implementation-artifacts/spec-9-2-story-5-3-guarded-concurrent-write-proof.md`
  summary: Confirm the permitted referenced-assembly enrollment for typed Gateway query declarations.
  evidence: BH7, unverified medium: the emitter explicitly documents directly referenced Contracts and filters .Contracts. An owning contract/owner decision is needed to establish whether .Requests must also enroll; if required, those attributed declarations are silently omitted. Separately owned generator work.

- source_spec: `_bmad-output/implementation-artifacts/spec-9-2-story-5-3-guarded-concurrent-write-proof.md`
  summary: Execute a generated typed Gateway binding and assert its complete request mapping.
  evidence: VG1 preverified: both new generator tests compile and inspect strings without invoking QueryAsync. Swapping tenantId and aggregateId still compiles and preserves all asserted substrings. Add runtime request/payload and typed-result assertions through the real Gateway HTTP boundary. Separately committed generator behavior, outside guarded-write intent.
  status: done 2026-11-22
  resolution: The compiled binding runs through the real Gateway HTTP client. The test checks the complete request envelope, endpoint, caller authorization and typed response.

- source_spec: `_bmad-output/implementation-artifacts/spec-9-2-story-5-3-guarded-concurrent-write-proof.md`
  summary: Assert the Gateway correlation response header after handled exceptions.
  evidence: BH10/VG2: DefaultHttpContext middleware tests never start the response; the real authorization-unavailable 503 test asserts only body correlation and Retry-After. Removing the added OnStarting block remains unobserved. Add a known caller correlation and exact completed-response header assertion. Separately committed middleware behavior, outside guarded-write intent.
  status: done 2026-11-23
  resolution: The hosted authorization-outage test checks the single final X-Correlation-ID header and the problem body against the exact caller value, along with the existing 503 and Retry-After checks.

- source_spec: `_bmad-output/implementation-artifacts/spec-9-2-story-5-3-guarded-concurrent-write-proof.md`
  summary: Resolve the sample API HTTPS-metadata startup assertion before complete Story 5.3 evidence can pass.
  evidence: Fresh complete run-8 on shared 3b2350e7c1fff640131f8101596c78a59e31a03f executes all 21 fixed lanes but SampleApiHostMiddlewareTests.Host_WhenDevelopmentHttpAuthorityRequiresHttpsMetadata_FailsBeforeServing expects OptionsValidationException and receives WebApplicationFactory ObjectDisposedException for IServiceProvider. The other 688 cases pass; the driver refuses before candidate creation. Keep the startup guard and diagnostic coverage intact; do not weaken assertions merely to pass.

- source_spec: `_bmad-output/implementation-artifacts/spec-9-2-story-5-3-guarded-concurrent-write-proof.md`
  summary: Resolve intermittent concurrent-tenant authentication request timeouts within the fixed evidence bounds.
  evidence: Post-review run-7 passes five complete genuine executions, then its sixth KeycloakAuthenticationTests.ConcurrentTenantCommands_EventsRemainIsolated hits the unchanged 15-second HttpClient timeout under host contention. Other fresh cohorts, including run-8, pass 29/29. The final tracker race remains unproven on the patched subject; retain real persisted isolation assertions, selectors and budgets.

## Deferred from: build of spec-2-15-messageid-only-command-status-identity.md (2026-11-18)

- source_spec: `_bmad-output/implementation-artifacts/spec-2-15-messageid-only-command-status-identity.md`
  summary: Reconcile the gateway status lookup's bounded correlation-index compatibility with AD-17/AD-32, which say a correlation identifier is never status identity (medium).
  evidence: `src/Hexalith.EventStore/Controllers/CommandStatusController.cs` serves `GET /api/v1/commands/status/{messageId}` and, after an exact message-key miss, resolves the path value through `ICommandCorrelationIndex` (Story 4.2's documented compatibility). Story 2.15 removes every `MessageId ?? CorrelationId` fallback from generated REST hosts, so no generated `Location` addresses status by correlation, but a client that sends a correlation ID to the gateway endpoint can still resolve a status record.
  reason: Owner decision on 2026-11-18: FR12 is the generated-REST slice, and the gateway lookup stays out of Story 2.15's scope. Its `CommandsController` and `CommandStatusController` are unchanged. On 2026-11-29 (`sprint-change-proposal-2026-11-29-readiness-decisions.md`), the owner decided to retire the gateway GET correlation fallback under NFR12 and scheduled **Story 2.20** (`2-20-retire-gateway-command-status-correlation-fallback`).
  status: open (scheduled in Story 2.20)
- source_spec: `_bmad-output/implementation-artifacts/spec-2-15-messageid-only-command-status-identity.md`
  summary: Align `docs/reference/problems/command-status-not-found.md` with MessageId-only status identity; it still describes lookup by correlation ID with GUID examples (low).
  evidence: Lines 10-54 say "No command status record was found for the correlation ID" and tell callers to retry with the `correlationId`, while `CommandStatusController` routes `{messageId}` and AD-17/AD-32 make `messageId` the status identity. This is pre-existing, outside Story 2.15's three cited docs, and tied to the open gateway correlation-lookup entry above.
  status: done 2026-11-23
  resolution: The 404 reference and index direct callers to the command message ID. The example uses an authorized tenant scope and a distinct request correlation that matches the response.
- source_spec: `_bmad-output/implementation-artifacts/spec-2-15-messageid-only-command-status-identity.md`
  summary: Anchor the gateway's v1 identifier regexes with `\z` so a trailing newline is rejected, matching `Contracts.Identity.MessageIdGrammar` (low).
  evidence: `src/Hexalith.EventStore/Validation/SubmitCommandRequestValidator.cs:109` and `src/Hexalith.EventStore/Middleware/CorrelationIdMiddleware.cs:50` use `^...$` without `RegexOptions.Multiline`; .NET `$` also matches before a final `\n`, so the gateway admits `"legacy\n"` as a `messageId`, which `MessageIdGrammar.IsValid(…, 1)` rejects. Pre-existing gateway code left unchanged by Story 2.15; a parity test between the two grammars would close it.
  status: done 2026-11-23
  resolution: Submission and persisted lookups use MessageIdGrammar v1 directly. Regression cases exercise the trailing newline at submission, status, workload status, replay and the HTTP correlation boundary.

## Deferred from the Story 9.2 audited proof review on 2026-11-21

- source_spec: `_bmad-output/implementation-artifacts/spec-9-2-story-5-3-guarded-concurrent-write-proof.md`
  summary: Bind the guarded-write transport fixture's Contents responses directly to the selected commit's Git blobs.
  evidence: R2-BH1 verified a potential worktree line-ending variant. Both captured targets independently matched 19 canonical Contents identities and their raw bytes.

- source_spec: `_bmad-output/implementation-artifacts/spec-9-2-story-5-3-guarded-concurrent-write-proof.md`
  summary: Protect shared Git metadata from alternate guarded-write log arguments.
  evidence: R2-BH2 demonstrated parent mkdir through a Git metadata directory before resolving a lexical traversal. R2-EC1 and R2-VG4 independently reproduced a write into a separately initialized direct submodule. The current approved proof used a direct evidence destination.

- source_spec: `_bmad-output/implementation-artifacts/spec-9-2-story-5-3-guarded-concurrent-write-proof.md`
  summary: Exercise guarded writes after the independently advanced root dependency pins.
  evidence: R2-BH6. Run-audited-3 binds the complete earlier private subject. The focused published-app test passes against the newer dependency pins.

- source_spec: `_bmad-output/implementation-artifacts/spec-9-2-story-5-3-guarded-concurrent-write-proof.md`
  summary: Check descendant cleanup in standalone published-app test execution if the SDK exits with a live descendant.
  evidence: R2-BH8, unverified medium. A focused child process that exits while its descendant holds a redirected pipe would settle standalone reachability. The guarded proof reaped owned descendants successfully.

- source_spec: `_bmad-output/implementation-artifacts/spec-9-2-story-5-3-guarded-concurrent-write-proof.md`
  summary: Verify private NuGet cache parent ownership and exercise mutation during archive verification.
  evidence: R2-EC2 reproduced acceptance of a symbolic version directory in the unchanged cache traversal. R2-VG2 found no test for canonical archive mutation within a single inventory pass.

- source_spec: `_bmad-output/implementation-artifacts/spec-9-2-story-5-3-guarded-concurrent-write-proof.md`
  summary: Check scratch availability before separate route-catalog tool setup and handle legacy scheduler port collisions.
  evidence: R2-BH9 shows side effects precede the scratch prerequisite. R2-BH10 shows a temporary port reservation released before Docker binds. These belong to the separate product qualification tools.

- source_spec: `_bmad-output/implementation-artifacts/spec-9-2-story-5-3-guarded-concurrent-write-proof.md`
  summary: Provision exact reference metadata and the legacy runtime for the separate CI compatibility checks.
  evidence: R2-EC5 found that the offline hook invokes a real ApiCompat test without the explicit reference cache provisioned in the separate legacy job. R2-EC6 found a net10.0 consumer in a job that installs the SDK from global.json.

- source_spec: `_bmad-output/implementation-artifacts/spec-five-query-provenance-deferred-fixes.md`
  summary: Validate producer-supplied ETag syntax before the gateway writes its HTTP validator.
  evidence: The gateway accepts a nonblank producer token for a named projection and then adds HTTP quotes. A producer that returns an already quoted or malformed token can yield a malformed header. This pre-existing gap is separate from the route and header authority fixes.
  status: open

### DW-546: A payload aggregate ID property hidden with `new` makes domain-event processing throw instead of resolving or reporting it.

origin: code review of spec-dw-33-43-45-58-60-63-76-deferred-batch (2026-11-24)
location: src/Hexalith.EventStore.Client/Subscriptions/EventStoreDomainEventProcessor.cs (`ResolvePayloadIdProperty`)
source_spec: `spec-dw-33-43-45-58-60-63-76-deferred-batch.md`
severity: medium
reason: `Type.GetProperty(name, Instance | Public)` throws `AmbiguousMatchException` when a derived event hides a base property with `new`. The exception escapes the resolver and `ProcessAsync`, the marker is released, and every redelivery fails the same way. Pre-existing: the earlier lookup was identical. Resolve the most-derived declaration, or report the property as unresolvable like a missing one.
status: done 2026-11-25
resolution: Treat ambiguous hidden properties as unresolved and acknowledge the mismatch through the existing warning path. Verify startup, event delivery, and deduplicated redelivery.

### DW-547: `HostedNineActivationsKeepEightSlotsAndDurableNinthUntilCapacityReleasesThenDrainOwnedCalls` fails intermittently under full-suite load.

origin: full test run of spec-dw-33-43-45-58-60-63-76-deferred-batch (2026-11-24)
location: tests/Hexalith.EventStore.Server.Tests/Projections/ProjectionActivationWorkerTests.Lifetime.cs:246
source_spec: `spec-dw-33-43-45-58-60-63-76-deferred-batch.md`
severity: low
reason: In the sequential full Server.Tests run (8,595 tests) the durable-due count read right after `StopAsync` starts was 7, not 8. Two isolated re-runs passed. The assertion reads `GetDueAsync` while the worker may still be finishing the released first activation, so it depends on scheduling. Make the test wait for the deterministic post-release state before asserting, or bound the read to the cancelled worker's completion.
status: done 2026-11-25
resolution: Signal the ninth delivery only after its cancellable wait is registered so shutdown cannot release it during cleanup before the cancellation boundary is installed. Retain the durable outbox and drain assertions.

### DW-548: Sample API startup validation can surface a disposed test host before the underlying options error

origin: full test run of spec-next-seven-deferred-items (2026-11-25)
location: tests/Hexalith.EventStore.Sample.Tests/SampleApi/SampleApiHostMiddlewareTests.cs
source_spec: `spec-next-seven-deferred-items.md`
severity: low
reason: The unfiltered Release run failed `Host_WhenProductionAuthorityAlgorithmsAreMissing_FailsBeforeServing` because `WebApplicationFactory.CreateClient()` threw `ObjectDisposedException` from `DeferredHost.StartAsync`. One isolated rerun passed and logged the expected `OptionsValidationException` for `AllowedAlgorithms`. Make the startup assertion observe the original options validation failure reliably when the test host shuts down concurrently.
status: done 2026-11-25
resolution: Observe the options failure from the host when DeferredHost reports disposal during startup. Apply the same assertion to all three invalid JWT configurations.

### DW-549: Admin Server Host correlation middleware replaces valid AD-32 correlation IDs

origin: PRD update 2026-11-25, round-4 validation finding M1 (prds/prd-eventstore-2026-07-05/validation-2026-11-25-round-4/validation-report.md)
location: src/Hexalith.EventStore.Admin.Server.Host/Middleware/CorrelationIdMiddleware.cs; tests/Hexalith.EventStore.Admin.Server.Host.Tests/MiddlewareOrderTests.cs
source_spec: `spec-5-4-admin-surface-safety-hygiene.md`
owner: Story 5.4 (PRD FR26-C4)
severity: medium
reason: The registered Admin host middleware (Program.cs:54) keeps `X-Correlation-ID` only when `Guid.TryParse` succeeds and otherwise mints `Guid.NewGuid()`, so a canonical ULID is replaced, and `MiddlewareOrderTests.cs:41` asserts that the minted header parses as a GUID. PRD FR26-C4 and §8.2 forbid `Guid.TryParse` for `correlationId`, and AD-32 requires downstream hosts to preserve valid values. Accept exactly one 1–128-character ASCII alphanumeric-or-hyphen value (ULID and GUID text included) through `CorrelationIdGrammar.IsValid`, otherwise mint `UniqueIdHelper.GenerateSortableUniqueStringId()`, mirroring the gateway middleware including its `OnStarting` restore. Replace the GUID assertion and add host-level regressions: canonical ULID preserved, GUID-form token preserved, blank, duplicate, oversized and malformed values replaced. FR26-C4 closes only when this lands; Story 5.4 stays done.
status: done 2026-12-12
resolution: Aligned Admin Server Host `CorrelationIdMiddleware` with the gateway middleware (`CorrelationIdGrammar.IsValid`, `MaxIdentifierLength = 128`, `UniqueIdHelper.GenerateSortableUniqueStringId()`, and `OnStarting` header restore) and added full `WebApplicationFactory<Program>` host-level regressions in `MiddlewareOrderTests` covering canonical ULID, GUID-form, and 128-char preservation, replacement of blank/duplicate/oversized/malformed headers with canonical ULIDs, and `OnStarting` restore across cleared headers and exception-handler responses.

### DW-550: Measure the Story 7.1 subscriber hot path against NFR2

origin: Story 7.1 review pass 1 (2026-11-26), finding BH-17
location: src/Hexalith.EventStore.Client/Subscriptions/DaprEventStoreDomainEventMarkerStore.cs; src/Hexalith.EventStore.DomainService/EventStoreDomainEventsEndpointExtensions.cs
source_spec: `spec-7-1-delivery-contract-and-poison-handling.md`
owner: Story 7.1 follow-up (supporting NFR2)
severity: medium (unverified)
reason: Durable admission now costs about four state-store round trips to acquire and three for each of two transitions. A bound sink adds an Operations call carrying the full payload before processing, all through one actor per topic. No throughput or latency evidence exists. Settle by measuring per-delivery latency and throughput on the qualified Kafka profile against NFR2.
status: open

---

### DW-551: Bound the cost of Operations dead-letter count and list scans

origin: Story 7.1 review pass 1 (2026-11-26), finding BH-13b
location: src/Hexalith.EventStore.Operations/Actors/DeadLetterDrainActor.cs (ListAsync)
source_spec: `spec-7-1-delivery-contract-and-poison-handling.md`
owner: Story 7.1 follow-up / AD-31 production enablement
severity: medium (unverified)
reason: Each list or count call clears the actor cache and reads every indexed record. The count endpoint is now open to the ReadOnly role and is likely to be polled by dashboards. Settle by measuring count latency for a large retained index, and by checking whether count previously read the cached backlog observation instead of scanning.
status: done 2026-12-12
resolution: Persisted lightweight per-item `DeadLetterIndexEntry` metadata on `DeadLetterIndex` (updated atomically in the same `SaveStateAsync` batch on capture, retry, skip, archive, activation normalization, and replay transitions) and added `IDeadLetterDrainActor.CountAsync` backed by O(1) index reads (`0` `DeadLetterRecord` reads) for both `/internal/dead-letters/count` and `DeadLetterBacklogReconciler`. Bounded `DeadLetterDrainActor.ListAsync` to read at most the requested page of `DeadLetterRecord` items while preserving fail-closed corruption detection and transparent scan fallback/upgrade for legacy indexes without `Entries`; verified with `DeadLetterBoundedScanTests` across a 160-item multi-tenant index.

---

### DW-552: Reconcile the broker-qualification subscription dead-letter route with Story 7.1

origin: Story 7.1 review pass 1 (2026-11-26), finding BH-10c
location: deploy/dapr/qualification/subscriptions.yaml
source_spec: `spec-7-1-delivery-contract-and-poison-handling.md`
owner: Story 3.21 hosted broker qualification
severity: medium (unverified)
reason: The qualification profile still declares `deadLetterTopic: qualification.quarantine`. Story 7.1 removed component and subscription dead-letter routes because one can move a delivery off the live topic before Operations confirms capture. The structured topology test covers only top-level `deploy/dapr` files. Settle by checking whether the qualification resiliency policy can exhaust inbound retries and use that route; if it can, align the profile or record why qualification needs it.
status: done 2026-12-12
resolution: Verified in `tools/qualify-dapr-brokers.py` that the Story 3.21 qualification harness intentionally generates bounded inbound retries (`policy: constant`, `duration: 200ms`, `maxRetries: 2`, untouched by `apply_resiliency`) to exercise broker quarantine (`qualification-poison` -> `qualification.quarantine`) and denied-diversion fail-closed recovery (`qualification-failed-diversion` -> `qualification.quarantine-denied`), while the hash-pinned `deploy/dapr/qualification/` files remain strictly isolated to `qualification-consumer` / `qualification-publisher`. Added structural guardrail tests in `SubscriptionConfigurationTests` enforcing scope isolation, exact two-fixture `deadLetterTopic` allowlist, zero component-level `deadLetterTopic` in `kafka.yaml`/`rabbitmq.yaml`, and recursive Story 7.1 topology enforcement across all `deploy/dapr/` YAML outside `deploy/dapr/qualification/`, plus an operator note under Subscriber Delivery in `docs/guides/configuration-reference.md`.

---

- source_spec: `spec-2-18-bind-conditional-queries-to-the-returned-representation.md`
  summary: Define how conditional revalidation preserves producer paging metadata when the request has no explicit paging inputs.
  evidence: The existing gateway can return `304` for an otherwise eligible request while the selected response has paging metadata. The bodyless carrier and the client omit paging in that case. Story 2.18 preserves the existing guard for explicit request paging.

- source_spec: `spec-2-18-bind-conditional-queries-to-the-returned-representation.md`
  summary: Distinguish opaque dotted validators from self-routing validators during mixed-projection detection.
  evidence: The existing decoder accepts any nonempty suffix after a decodable prefix. A list of quoted opaque validators with different decodable prefixes can therefore miss revalidation despite containing the selected validator.
  status: done 2026-12-12
  resolution: Resolved alongside the expanded `SelfRoutingETag.TryDecode` entry below; hardened `SelfRoutingETag.TryDecode` to require canonical unpadded base64url for both segments, strict UTF-8 decoding with valid non-control/non-format projection type names (`<= 100` chars, non-whitespace, no colon), and a canonical 22-character (16-byte) base64url suffix, preventing dotted opaque lists like `"ab.1", "cd.2"` from triggering false mixed-projection skips. Regression tests added in `SelfRoutingETagTests`, `QueriesControllerTests`, and `QueryResponseProvenancePersistenceTests`.

- source_spec: `spec-2-18-bind-conditional-queries-to-the-returned-representation.md`
  summary: Require a definitive status observation before repairing an exact command replay.
  evidence: The separate command-recovery change in `f84fad626865c5ba1fafeb85bfef6fcba83b7c06` treats both a missing key and a failed Dapr read as null. A repair after a transient read failure can replace terminal status and discard its committed event sequence.
  status: done 2026-12-12
  resolution: Added additive `IDefinitiveCommandStatusStore`, `CommandStatusObservation`, and `CommandStatusObservationOutcome` (`ReadFailed`, `NotFound`, `Found`) without breaking `ICommandStatusStore`; implemented `ObserveStatusAsync` on `DaprCommandStatusStore` and `InMemoryCommandStatusStore` so transient read failures return `ReadFailed` while preserving `ReadStatusAsync` backward compatibility and `OperationCanceledException` propagation. Updated `AggregateActor.RepairMatchingTerminalAdvisoryAsync` to require a definitive observation before writing advisory `Completed` status on exact command replay, failing closed with recovery retention (`advisory_status_read_failed` / `advisory_status_observation_unsupported`) so existing terminal statuses and `CommittedEventSequence` cannot be overwritten after a transient read error. Regression tests added in `DaprCommandStatusStoreTests` and `CommandRecoveryIntegrityTests`.

- source_spec: `spec-2-18-bind-conditional-queries-to-the-returned-representation.md`
  summary: Protect command replay status repair against a concurrent status update.
  evidence: The separate command-recovery change checks the existing row and then saves without a condition. A status update between the read and repair can be replaced by the repair.
  status: done 2026-12-13
  resolution: Added additive `IConditionalCommandStatusStore : IDefinitiveCommandStatusStore` (`TryWriteStatusAsync`) and optional opaque `ETag` on `CommandStatusObservation` without breaking `ICommandStatusStore` or `IDefinitiveCommandStatusStore`. Updated `DaprCommandStatusStore` to observe via `GetStateAndETagAsync` (treating a null record with non-empty ETag as `ReadFailed` and preserving `ReadStatusAsync` compatibility) and write conditionally via `TrySaveStateAsync` with `ConcurrencyMode.FirstWrite`, TTL metadata, observed ETag for `Found` or `string.Empty` for create-if-absent (`NotFound`), and Dapr conflict handling (including gRPC `Aborted`/`FailedPrecondition`/`AlreadyExists` and Dapr 1.19.1 Redis Lua create-if-absent rejections) while propagating transient errors and `OperationCanceledException`. Updated `InMemoryCommandStatusStore` with thread-safe monotonic ETag versioning and atomic conditional writes, and updated `AggregateActor.RepairMatchingTerminalAdvisoryAsync` to require `IConditionalCommandStatusStore` and a non-empty observed ETag on `Received` placeholders, failing closed without unconditional overwrite and emitting bounded recovery retention telemetry (`advisory_status_concurrent_update`, `advisory_status_etag_missing`, `advisory_status_conditional_write_unsupported`, `advisory_status_write_failed`). Regression tests added in `DaprCommandStatusStoreTests` and `CommandRecoveryIntegrityTests` (and updated `AggregateActorIdempotencyTests`).

- source_spec: `spec-2-18-bind-conditional-queries-to-the-returned-representation.md`
  summary: Reconcile exact replay status repair with fenced command reconciliation.
  evidence: The fenced actor method returns the inspected terminal result without running the direct command replay repair. The gateway returns 503 for a receipt-only result when the original status cannot be refreshed.
  status: done 2026-12-13
  resolution: Updated `AggregateActor.ReconcileFencedCommandAsync` to invoke `RepairMatchingTerminalAdvisoryAsync(request.Command, cached)` after fence, tenant, cache-barrier, and exact idempotency inspection confirm `IdempotencyCheckOutcome.ExactTerminalDuplicate` with an exact `request.Command.CorrelationId == cached.CorrelationId` match (and updated `IAggregateActor.ReconcileFencedCommandAsync` XML documentation). Preserves all fencing (`ValidateReconciliationAsync`), exact actor identity binding (`TryMatchActorIdentity`), pending `TerminalAdvisoryIntent` repair (preserving `CommittedEventSequence`), definitive observation (`IDefinitiveCommandStatusStore`), conditional status writes (`IConditionalCommandStatusStore`), and fail-closed gateway 503 behavior when status cannot be refreshed; gateway `SubmitCommandHandler.TryRefreshReconciledStatusAsync` now observes and renews the repaired `Completed` status instead of returning 503 for repairable receipt-only recoveries. Regression tests added in `CommandRecoveryIntegrityTests` and `SubmitCommandHandlerIdempotencyAdmissionTests`.

- source_spec: `spec-2-18-bind-conditional-queries-to-the-returned-representation.md`
  summary: Verify aggregate identity binding for the command replay status fallback.
  evidence: Medium, unverified. The lookup uses tenant and command identity and the fallback lacks the adjacent branch's full actor identity check. Confirm whether a compatibility or local caller can reach the fallback with a mismatched aggregate actor.
  status: done 2026-12-13
  resolution: Confirmed that direct actor proxy, compatibility, and local `ProcessCommandAsync` / `ProcessAuthorizedCommandAsync` / `ProcessFencedCommandAsync` callers only pass `TenantValidator` (tenant segment only) before idempotency lookup, so a same-tenant command with a mismatched `Domain` or `AggregateId` (or non-canonical casing) could reach the `RepairMatchingTerminalAdvisoryAsync` fallback branch. Added `TryMatchActorIdentity` enforcing exact `command.AggregateIdentity.ActorId == Host.Id.GetId()` and canonical ordinal `TenantId`/`Domain`/`AggregateId` binding across both branches, failing closed on the fallback branch with `ReportRecoveryRetention(command.MessageId, "advisory_actor_identity_mismatch")` before observing or writing status, and hardened the observed `CommandStatus.Received` placeholder check against `actorIdentity` and all non-placeholder metadata fields (`TimeoutDuration`, `Retryable`, `RecoveryReasonCode`, `DrainAttemptCount`). Regression tests added in `CommandRecoveryIntegrityTests`.

## Deferred from: code review of spec-2-15-messageid-only-command-status-identity.md (2026-11-28)

- source_spec: `_bmad-output/implementation-artifacts/spec-2-15-messageid-only-command-status-identity.md`
  summary: Add a real-filter G-STATUS-ID row with a digest-matched v2 compiled declaration (low).
  evidence: `GeneratedCatalogDeclarationTests.GeneratedCommandPublishesOnlyTheCompiledDeclarationMessageIdVersionForTheAction` pins `declared.ShouldBe(1)` and then `published.ShouldBe(declared)`; every v2 runtime row writes `MessageIdVersionKey` directly. A filter that published a constant `1` would pass every test. No v2 declaration exists in the routing catalog, so add the row (publish `2`, refuse a v1-only id) when the first v2 contract is introduced.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-2-15-messageid-only-command-status-identity.md`
  summary: List the replay endpoint's invalid-identifier 400 in `docs/reference/problems/bad-request.md` (low).
  evidence: `src/Hexalith.EventStore/Controllers/ReplayController.cs:87-94` returns `ProblemTypeUris.BadRequest` with "Correlation ID must be 1-128 characters of alphanumerics and hyphens (with alphanumeric anchors).", but the page's Common Causes name only the status endpoint. Pre-existing; the page never listed replay.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-2-15-messageid-only-command-status-identity.md`
  summary: Enforce G-STATUS-ID assurance at the Story 2.15 completion writer.
  evidence: Read-only completion checks for both targets returned `ordinary-slice` with no verification even though G-STATUS-ID has no owner attestation or completed seal. The Phase 4 completion owner needs to bind Story 2.15 to verified gate consumption before allowing either `done` write.
  status: superseded 2026-11-29
  resolution: Custom Phase 4 completion writer, gate risk matrix, and Story 9.2 seal machinery were retired by `sprint-change-proposal-2026-11-29.md`; Story 2.15 closed `done` on 2026-11-29 via `sprint-change-proposal-2026-11-29-readiness-decisions.md`.

- source_spec: `_bmad-output/implementation-artifacts/spec-2-15-messageid-only-command-status-identity.md`
  summary: Update `docs/reference/problems/forbidden.md` for explicit-scope command-status refusals (low).
  evidence: The page still lists "Command status query attempted without any tenant claims". `CommandStatusController.TryResolveExplicitStatusScope` returns 403 for both or neither of `X-Hexalith-Tenant`/`X-Hexalith-Scope`, a repeated header, a `tenant`/`tenantId` query parameter, an unknown platform scope, or a platform permission claim not present exactly once. Pre-existing; found by review pass 3.
  status: open

## Deferred from: code review of spec-2-18-bind-conditional-queries-to-the-returned-representation.md (2026-11-28)

- The existing default-paging entry also covers this review. `QueriesController` can return `304` for a request without explicit paging and lose producer paging metadata because the response has no carrier for it.
- The existing dotted-validator entry also covers this review. Different decodable prefixes on quoted opaque tags can skip a valid match because the decoder accepts any nonempty suffix.

- source_spec: `_bmad-output/implementation-artifacts/spec-2-18-bind-conditional-queries-to-the-returned-representation.md`
  summary: Ensure `.github/workflows/phase-4-high-risk-nfr-story-done.yml` emits `$RUNNER_TEMP/phase-4-transition` diagnostics if Story 2.18 pre-provisioning fails (and align pre-provisioning with CiCd ownership).
  evidence: In `.github/workflows/phase-4-high-risk-nfr-story-done.yml`, `Provision pinned Story 2.18 evidence inputs` runs before `Verify this guarded attempt` creates `$RUNNER_TEMP/phase-4-transition/`; if provisioning fails, `Upload attempt diagnostics` (`if-no-files-found: error`) also fails with no diagnostic artifact. Workflow edits are owned by `Hexalith.CiCd`.

- source_spec: `_bmad-output/implementation-artifacts/spec-phase-4-governance-simplification.md`
  summary: Coordinate `Hexalith.CiCd` workflow cleanup to remove `.github/workflows/phase-4-*.yml`, strip `assured-decision` from `.github/workflows/oq8-governing-design.yml`, and remove the deleted `test_phase_4_transition.py` step from `.github/workflows/publication-authority.yml`.
  evidence: Deleting the 30 Phase 4 files leaves `.github/workflows/publication-authority.yml:28-29` exiting `5` (`NO TESTS RAN`) before `check_production_profile_bridge.py` runs, and leaves `phase-4-transition-fixtures.yml`/`phase-4-gate-risk-matrix.yml` invoking deleted files. `.github/workflows/` is owned by `Hexalith.CiCd` and cannot be edited in EventStore.

- source_spec: `_bmad-output/implementation-artifacts/spec-phase-4-governance-simplification.md`
  summary: Update Story 3.19's `tools/publication_authority.py` (`REGISTRY` / `authenticate_records()`) and `docs/architecture/publication-authority-v1.md` to drop the retired `owner-role-registry.json` and 24-hour JSON issue-comment approval contract.
  evidence: `tools/publication_authority.py:28,207,379` still pins `owner-role-registry.json` and reads `control.local(REGISTRY)` in `authenticate_records()`, which is unreachable from CLI `live()`/`structural` today but will fail when Story 3.19 wires an unmocked caller against a real checkout.

- source_spec: `_bmad-output/implementation-artifacts/spec-phase-4-governance-simplification.md`
  summary: Ensure local offline `microsoft.netcore.app.ref` `10.0.15` reference metadata is available or documented for `tools/tests/test_release_api_compatibility.py`.
  evidence: `test_release_api_compatibility.RealApiCompatTests.test_actual_compatible_removed_member_and_named_argument_controls` fails locally with `Offline real control requires reference metadata 10.0.15` when that package is absent from the local NuGet cache (pre-existing in untouched compatibility verifier).

- source_spec: `_bmad-output/implementation-artifacts/spec-phase-4-governance-simplification.md`
  summary: Add a 2026-11-29 supersession note to `_bmad-output/planning-artifacts/implementation-readiness.md` and finalize Story 2.18 (`spec-2-18` + `#410` + `sprint-status.yaml`) once CI replaces failed `b5e4215fc` run `46241850106`.
  evidence: `implementation-readiness.md` still references retired `validate-phase-4-gate-risk-matrix.py` and `validate-phase-4-mvp-coverage.py`; Story 2.18 remains at `review`/`in-review` and `#410` open per Owner Decision Option A because `b5e4215fc` CI run `46241850106` failed on two unrelated `Hexalith.EventStore.Server.Tests` cases (while Integration Tests `46241849736` succeeded).

- source_spec: `_bmad-output/implementation-artifacts/spec-2-18-bind-conditional-queries-to-the-returned-representation.md`
  summary: Retire the remaining Phase 4 dispatch and risk-matrix workflows through Hexalith.CiCd.
  evidence: The high-risk story workflow imports deleted modules before handling its dispatch request. Other retired workflows still invoke removed validator scripts. The risk-matrix workflow failed on `611c4b68ae05920b34d129f3883ff93eaf2a23a3` in run `46471573311`.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-2-18-bind-conditional-queries-to-the-returned-representation.md`
  summary: Reconcile the CI-fix follow-up spec when Story 2.18 closes.
  evidence: `spec-fix-main-ci-server-tests-and-close-story-2-18.md` has status `done` with an unchecked remote closure task. The original story now records the successful workflow runs and the outstanding maintainer approval.
  status: done 2026-12-01
  resolution: Story 2.18 closes through PR #412. The follow-up spec's remote closure task is checked off and points to that PR and the green `21c245379` workflow runs.

## Deferred from: code review of spec-2-18-bind-conditional-queries-to-the-returned-representation.md (2026-11-30)

- source_spec: `_bmad-output/implementation-artifacts/spec-2-18-bind-conditional-queries-to-the-returned-representation.md`
  summary: Align `SafeDenialQueryRouter` with `QueryAdapterFailureClassifier` for case-insensitive `Forbidden` and colon-suffixed `missing-projection-state` (high, Story 2.19 regression).
  evidence: `QueryAdapterFailureClassifier.GetSentinel` (`src/Hexalith.EventStore.Server/Queries/QueryAdapterFailureClassifier.cs:66-96`) matches `Forbidden` with `StringComparison.OrdinalIgnoreCase` and strips `:detail` suffixes before matching `missing-projection-state`, whereas `SafeDenialQueryRouter.cs:71-73` compares with case-sensitive `StringComparison.Ordinal` and without suffix stripping. On an opted-in safe-denial route, lowercase `"forbidden"` bypasses `SafeDenialQueryRouter` and becomes HTTP `403` instead of `404`, breaking safe-denial indistinguishability. Introduced by Story 2.19 commit `a318c0d8f`.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-2-18-bind-conditional-queries-to-the-returned-representation.md`
  summary: Distinguish dotted opaque validators from self-routing validators in `SelfRoutingETag.TryDecode` (medium, pre-existing; expands existing dotted-validator entry).
  evidence: `SelfRoutingETag.TryDecode` (`src/Hexalith.EventStore.Server/Queries/SelfRoutingETag.cs:45-105`) accepts any base64url-ish prefix + `.` + any non-empty suffix with lenient UTF-8 decoding. Besides false mixed-projection skips on quoted dotted opaque lists (`"ab.1","cd.2"`), this also allows unquoted dotted opaque tokens like `v1.0` to pass `TryGetConditionalValidators` (`QueriesController.cs:685-686`) and return `304`.
  status: done 2026-12-12
  resolution: Hardened `SelfRoutingETag.TryDecode` (`src/Hexalith.EventStore.Server/Queries/SelfRoutingETag.cs`) using `Base64Url.DecodeFromChars` + canonical base64url round-trip verification for both prefix and suffix, strict UTF-8 decoding (`throwOnInvalidBytes: true`), `IsValidProjectionType` plus control/format-character rejection, and exact 22-character (16-byte) suffix enforcement matching `SelfRoutingETag.GenerateNew` and `ProjectionQueryETag.Create`; also ensured `QueriesController.TryGetConditionalValidators` clears `validators` on failure. Quoted dotted opaque lists (`"ab.1", "cd.2"`, `"aQ.1", "YQ.2"`, `"Y291bnRlcg.1", "b3JkZXJz.2"`) now revalidate and return `304`, unquoted dotted opaque tokens (`v1.0`, `ab.1`, `rev.1`, non-canonical suffixes) fail validation and return `200`, and genuine mixed-projection self-routing lists still fail open with `200` and EventId 1067. Added unit, controller, and Kestrel wire regression tests in `SelfRoutingETagTests`, `QueriesControllerTests`, and `QueryResponseProvenancePersistenceTests`.

- source_spec: `_bmad-output/implementation-artifacts/spec-2-18-bind-conditional-queries-to-the-returned-representation.md`
  summary: Preserve safe `ex.GetType().Name` in `QueryRouter.ActorInvocationFailed` logs (medium, Story 2.19).
  evidence: `QueryRouter.cs:269-273,575-589` passes `ProtectedDataDiagnosticRedactor.RedactException(ex, "ActorInvocationFailed")` (which returns the same constant string for all non-protected exceptions), dropping `ex.GetType().Name` and preventing operators from distinguishing timeout, RPC, and invocation exceptions in `500` logs (unlike `EventReplayProjectionActor.cs:105` and `ProjectionNotificationController.cs:120`).
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-2-18-bind-conditional-queries-to-the-returned-representation.md`
  summary: Tighten `EventStoreGatewayClient.NormalizeIfNoneMatch` for quoted empty/wildcard/oversized tags and non-obs-text Unicode (low, pre-existing).
  evidence: `EventStoreGatewayClient.cs:388,693-728` (untouched by Story 2.18) allows quoted `""`, `"*"`, and >4096-char strings through `EntityTagHeaderValue.TryParse` (server safely returns `200`), and throws `FormatException` in `IfNoneMatch.ParseAdd` on unquoted non-obs-text Unicode such as `☃` instead of degrading to an unconditional request.
  status: open

## Deferred from: code review of spec-2-18-bind-conditional-queries-to-the-returned-representation.md (2026-12-01)

- source_spec: `_bmad-output/implementation-artifacts/spec-2-18-bind-conditional-queries-to-the-returned-representation.md`
  summary: Notify `IProjectionChangeNotifier` in `EventReplayProjectionActor.RollbackProjectionAsync` so `ETagActor` stamps rotate and SignalR subscribers refresh on rollback (medium, pre-existing).
  evidence: `EventReplayProjectionActor.RollbackProjectionAsync` (`src/Hexalith.EventStore.Server/Actors/EventReplayProjectionActor.cs:230-270`) persists the rollback and invalidates the local actor cache, but unlike `UpdateProjectionAsync`, `PromoteProjectionAsync`, and `PromoteReplayAsync`, never calls `NotifyProjectionHintsAsync` even though `ProjectionType` and `TenantId` are available from `receipt.Value.PreviousState ?? receipt.Value.PromotedState`. Pre-existing outside Story 2.18 scope.
  status: done 2026-12-12
  resolution: Invoke `NotifyProjectionHintsAsync` fail-open in `EventReplayProjectionActor.RollbackProjectionAsync` after `SaveRebuildStateAsync` succeeds, notifying the restored `PreviousState` (plus `PromotedState` when `ProjectionType` or `TenantId` differs) or `PromotedState` when `PreviousState` is null, while skipping notification on no-op/rejected rollbacks and preserving `OperationCanceledException` propagation. Added focused regression tests in `EventReplayProjectionActorTests`.

## Deferred from: code review of spec-2-18-bind-conditional-queries-to-the-returned-representation.md (2026-12-01, second pass)

- source_spec: `_bmad-output/implementation-artifacts/spec-2-18-bind-conditional-queries-to-the-returned-representation.md`
  summary: Notify projection hints on idempotent promotion retries and lost-committed-save recovery in `EventReplayProjectionActor` (medium, pre-existing).
  evidence: `PromoteReplayAsync` returns from its lost-committed-save `catch` (`src/Hexalith.EventStore.Server/Actors/EventReplayProjectionActor.ReplayPublication.cs:132-138`) and `PromoteProjectionAsync` returns on an existing matching receipt (`src/Hexalith.EventStore.Server/Actors/EventReplayProjectionActor.cs:146-150`) without calling `NotifyProjectionHintsAsync`, so the shared actor-cache stamp and SignalR refresh hint can be skipped after a committed promotion. The warm local cache is invalidated centrally in `SavePublicationStateAsync`, and HTTP validators are content-derived. Related to the rollback-notification entry above.
  status: done 2026-12-12
  resolution: Invoke `NotifyProjectionHintsFailOpenAsync` in `EventReplayProjectionActor.PromoteProjectionAsync` when an existing matching receipt inspects as `Promoted` (skipping notification on non-promoted statuses and preserving `OperationCanceledException` propagation), and invoke `NotifyReplayHintsFailOpenAsync` in `EventReplayProjectionActor.PromoteReplayAsync` on lost-committed-save recovery and uncompleted idempotent retries that have not yet notified on the current activation (while preserving no-republish for completed tombstones and already-notified retries, fail-open `ProjectionDeliveryDiagnostics` recording, and `OperationCanceledException` propagation). Added focused regression tests in `EventReplayProjectionActorTests` and `EventReplayProjectionActorTests.ReplayPublication`.

- source_spec: `_bmad-output/implementation-artifacts/spec-2-18-bind-conditional-queries-to-the-returned-representation.md`
  summary: Invalidate earlier actor query entries after the cache-stamp service returns no stamp (medium, pre-existing).
  evidence: `CachingProjectionActor.QueryAsync` uses the origin response when the stamp lookup returns null and retains earlier entries. If the old stamp is available again before an update notification arrives, it can select the previous cached response. Define the desired fail-open cache behavior and exercise the stamp recovery sequence.
  status: done 2026-12-12
  resolution: Documented and implemented fail-open cache invalidation in `CachingProjectionActor.QueryAsync` (`src/Hexalith.EventStore.Server/Actors/CachingProjectionActor.cs`): when `IETagService.GetCurrentETagAsync` returns `null`/whitespace or throws a transient non-cancellation error (logged via EventId 1072 while preserving `OperationCanceledException` propagation), `InvalidateCache()` immediately clears `_payloadCache` and resets `_cachedETag` before origin execution so recovering an earlier stamp never resurrects pre-outage entries (even across multiple cached query keys or when origin fails/throws, while preserving `_discoveredProjectionType`). Added stamp-loss and stamp-recovery regression tests in `CachingProjectionActorTests`.

- source_spec: `_bmad-output/implementation-artifacts/spec-2-18-bind-conditional-queries-to-the-returned-representation.md`
  summary: Review the opaque producer validator field in the HTTP 304 debug event (low, pre-existing).
  evidence: `QueriesController` EventId 1062 has logged up to eight characters of an explicit producer tag since the story baseline. A shorter tag fits entirely in the existing field. Review log consumers before changing the event payload.
  status: open

## Deferred from: code review of spec-2-18-bind-conditional-queries-to-the-returned-representation.md (2026-12-01, third pass)

- source_spec: `_bmad-output/implementation-artifacts/spec-2-18-bind-conditional-queries-to-the-returned-representation.md`
  summary: Skip caching projection-type-mismatched results under `_discoveredProjectionType`'s cache stamp in `CachingProjectionActor` (medium, pre-existing).
  evidence: `CachingProjectionActor.QueryAsync` (`src/Hexalith.EventStore.Server/Actors/CachingProjectionActor.cs:109-125`) logs `ProjectionTypeMismatch` when a query returns a valid `ProjectionType` differing from `_discoveredProjectionType`, but falls through and caches the payload, `ProjectionType`, and `Metadata.ETag` under `_discoveredProjectionType`'s cache stamp. Subsequent updates to the mismatched projection will not rotate `_discoveredProjectionType`'s stamp, allowing warm cache hits to serve stale payloads and validators. Pre-existing since before Story 2.18; note that unnamed `ProjectionType: null` caching is intentionally preserved and tested by `QueryAsync_WarmUnnamedResultRemainsUnnamedAfterDiscovery`.
  status: done 2026-12-12
  resolution: Return the origin `QueryResult` immediately after logging `ProjectionTypeMismatch` in `CachingProjectionActor.QueryAsync` so results with a valid `ProjectionType` differing from `_discoveredProjectionType` are never cached under `_discoveredProjectionType`'s cache stamp, while keeping `_discoveredProjectionType` unchanged and preserving unnamed (`ProjectionType: null`) and invalid-projection-type fallback caching. Added focused regression tests in `CachingProjectionActorTests`.

## Deferred from: code review of spec-2-18-bind-conditional-queries-to-the-returned-representation.md (2026-12-01, fourth pass)

- source_spec: `_bmad-output/implementation-artifacts/spec-2-18-bind-conditional-queries-to-the-returned-representation.md`
  summary: Validate or reject repeated physical `If-None-Match` headers in generated REST API controllers instead of comma-joining via `[FromHeader] string?` (medium, pre-existing).
  evidence: `RestApiControllerEmitter` (`src/Hexalith.EventStore.RestApi.Generators/RestApiControllerEmitter.cs:330`) emits `[FromHeader(Name = "If-None-Match")] string? ifNoneMatch` on generated query endpoints. When a caller sends split malformed physical headers (`If-None-Match: "rev` and `If-None-Match: 1"`), ASP.NET Core MVC joins them with a comma into `"rev,1"` before forwarding to `EventStoreGatewayClient.SubmitQueryAsync`, where `NormalizeIfNoneMatch` parses `"rev,1"` as a single valid quoted ETag and forwards it to `QueriesController.Submit`. Pre-existing outside Story 2.18 scope (which does not modify `RestApiControllerEmitter`).
  status: done 2026-12-12
  resolution: Generated query actions in `RestApiControllerEmitter` now resolve `If-None-Match` via `ResolveIfNoneMatch(ifNoneMatch)`, reading raw physical `Request.Headers.IfNoneMatch` values (falling back to the bound `[FromHeader]` parameter when absent or when `HttpContext` is null). Single physical headers pass through unchanged (blank normalized to `null`); repeated physical headers validate every physical field independently as bounded RFC 9110 strong quoted entity-tags (`MaxIfNoneMatchValues = 10`, `MaxHeaderValueLength = 4096`) and degrade to `null` (unconditional `200 OK`) if any field is empty, split/malformed, unquoted, weak, wildcard, or over-limit instead of forwarding MVC's comma-joined string. Added HTTP/Kestrel and direct-invocation regression tests in `RestApiGeneratedControllerErrorSemanticsTests.IfNoneMatch.cs` and reserved-identifier coverage in `RestApiControllerGenerationTests.cs`.

- source_spec: none
  summary: Verify offline on the pinned `apache/kafka:4.3.1` container image whether `StandardAuthorizerData` logs `INFO DENY` to `/opt/kafka/logs/kafka-authorizer.log` or container stdout, and stage/verify official Linux `amd64` Dapr `1.19.2`/`1.19.1` qualification archives.
  evidence: Split from Story 3.21 multi-goal build (`split goal 1`) so EventStore `Hexalith.Builds` `v6.12.2` pin alignment (`C1`) can be planned, verified, and merged independently of Docker image/archive inspection.

- source_spec: none
  summary: Align `Hexalith.Platform` and `Hexalith.CiCd` to `Hexalith.Builds` `v6.12.2`, freeze Platform's Kafka-only `--platform-config`, and run the hosted 12-vector Kafka-only Phase A qualification lane after separate single-attempt dispatch approval.
  evidence: Split from Story 3.21 multi-goal build (`split goal 1`) because cross-repo Platform/CiCd alignment and hosted qualification dispatch live outside EventStore's `C1` pin-alignment slice and require separate approval.

- source_spec: none
  summary: Complete Platform Story 4.17 Phase B staging/Kubernetes rehearsal, Story 4.16 Path C1 proof, Story 7.22 restore posture, and AD-26 PR/CI/maintainer promotion handoff for Stories 5.7 and 3.19.
  evidence: Split from Story 3.21 multi-goal build (`split goal 1`) because Phase B rehearsal and AD-26 promotion are downstream gated deliverables separate from EventStore's `C1` `v6.12.2` pin alignment.

## Deferred from: code review of spec-2-18-bind-conditional-queries-to-the-returned-representation.md (2026-12-01, sixth pass)

- source_spec: `_bmad-output/implementation-artifacts/spec-2-18-bind-conditional-queries-to-the-returned-representation.md`
  summary: Suppress `ETag` emission and `304 Not Modified` on `Cache-Control: no-store` identity-admitted queries in `QueriesController.Submit` (medium, pre-existing).
  evidence: `QueriesController.Submit` (`src/Hexalith.EventStore/Controllers/QueriesController.cs:336-353,393-458`) sets `Response.Headers.CacheControl = "no-store"` for identity-admitted queries, yet still emits `Response.Headers.ETag` (and `Metadata.ETag`) and can return `304 Not Modified` on empty or entity-id-only payloads when the routed response is `ProjectionBacked` with a valid strong producer validator. Pre-existing outside Story 2.18 scope (lines 336-353 were untouched by Story 2.18).
  status: done 2026-12-12
  resolution: `QueriesController.Submit` now suppresses `producerETag` whenever `Cache-Control: no-store` is set for identity-admitted queries so `Response.Headers.ETag` and `Metadata.ETag` are omitted and `304 Not Modified` is never returned even on matching `If-None-Match` with empty or entity-id-only payloads, while `QueriesController.SubmitBoundOwnerAuthorityAsync` also clears `Metadata.ETag` alongside `Cache-Control: no-store`. Non-identity `ProjectionBacked` queries retain existing `ETag` and `304 Not Modified` behavior. Regression tests added in `QueriesControllerTests` and `BoundOwnerQueryControllerTests`.

- source_spec: `_bmad-output/implementation-artifacts/spec-3-21-builds-v6-12-2-pin-alignment.md`
  summary: Archive the displaced pre-DW-714 `src/Hexalith.EventStore.Aspire/DevelopmentRouteCatalogTransport.cs` under `deploy/dapr/qualification/public-identities/1.19.1-original-inputs/` so the historical `1.19.1` qualification lock test suites pass on `HEAD`.
  evidence: Pre-existing regression introduced by commit `a613898ec` (`fix(aspire): reserve distinct development transport ports (DW-714)`) before C1 baseline `5fe25baa6`; `src/Hexalith.EventStore.Aspire/DevelopmentRouteCatalogTransport.cs` changed from SHA-256 `1c5381b918a83984fe2adfbba6599fa34885e8f09466a69722f18444792f0495` to `e7a8c17f7e57303ae273c82149195db9af8cbbac9a256a6a9aa410e52cc6167e`, causing historical `1.19.1` lock checks in `test_dapr_kafka_only_qualification.py` (2/15), `test_dapr_runtime_qualification.py`, `test_dapr_platform_broker_configuration.py`, and `test_dapr_platform_broker_qualification.py` to fail with `ValueError: inputs.src/Hexalith.EventStore.Aspire/DevelopmentRouteCatalogTransport.cs: source/component bytes drifted`. Untouched during C1 because C1 frozen constraints forbid editing existing `public-identities/*` archives.

## Story 4.16 — Deferred Platform proof

- source_spec: `_bmad-output/implementation-artifacts/spec-4-16-append-write-once-conformance-through-enforced-envelope.md`
  summary: Deliver Platform's DBA-owned Path C1 PostgreSQL PL/pgSQL trigger, Stories 5.6/5.7 per-app physical target and DB role isolation (`DBA`/`eventstore`/`eventstore-admin`), and AC8 isolation proof.
  evidence: Split from Story 4.16 on 2026-12-01 (user approved `Split; 1A, 2B, 3A`) because `Hexalith.Platform` (`594beee5`) has no Path C1 trigger or role isolation yet and prerequisite stories `5.6`/`5.7` are `backlog`; EventStore implements `StateRevision` + conflict/reconciliation + disposable PostgreSQL candidate feasibility first while `G-APPEND` remains `FAIL/BLOCKED`.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-4-16-append-write-once-conformance-through-enforced-envelope.md`
  summary: Deliver Platform two-host placement failover fault control and execute Story 4.16 AC5 live failover-overlap proof across independent EventStore hosts in both commit orders.
  evidence: Split from Story 4.16 on 2026-12-01 (user approved `Split; 1A, 2B, 3A`) because Platform has not yet supplied bounded host/placement failover controls that resume an old suspended writer over a usable persistence path.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-4-16-append-write-once-conformance-through-enforced-envelope.md`
  summary: Execute Story 4.16 AC9 production upgrade, migration/rollback, and restore rehearsal consuming Stories 3.18, 5.6, 5.7, and 7.22.
  evidence: Split from Story 4.16 on 2026-12-01 (user approved `Split; 1A, 2B, 3A`) because prerequisite stories `3.18`, `5.6`, `5.7`, and `7.22` are `backlog`.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-4-16-append-write-once-conformance-through-enforced-envelope.md`
  summary: Bind passing Story 4.16 AC1–AC10 production-path proof, trigger digest, DB roles, and prerequisite evidence (`3.17`/`3.18`/`3.19`/`3.21`/`5.6`/`5.7`/`7.6`/`7.22`) into canonical `deploy/dapr/production-profile.yaml` (AD-26) to close AC11 and `G-APPEND`.
  evidence: Split from Story 4.16 on 2026-12-01 (user approved `Split; 1A, 2B, 3A`) because canonical AD-26 profile (`3.19`), writer inventory (`3.17`), OpenBao secret custody (`7.6`), and Platform Phase B rehearsal (`3.21`) are not yet delivered; `G-APPEND` stays `FAIL/BLOCKED` until this final gate closes.
  status: open

## Deferred from Story 2.20 review (2026-12-02)

- source_spec: `_bmad-output/implementation-artifacts/spec-2-20-retire-gateway-command-status-correlation-fallback.md`
  summary: Model the mutually exclusive tenant and platform scope headers in the gateway status OpenAPI operation.
  evidence: The mandatory explicit scope predates Story 2.20. `CommandDocumentationTransformer` now describes the two headers, but Swagger's form and generated clients still lack named parameters.

- source_spec: `_bmad-output/implementation-artifacts/spec-2-20-retire-gateway-command-status-correlation-fallback.md`
  summary: Migrate existing live polling helpers to the accepted MessageId and the original explicit scope while keeping correlation for tracing.
  evidence: `ContractTestHelpers`, `CommandLifecycleTests`, and `LiveCommandSurfaceSmokeTests` build status requests without a scope header at baseline. The traced callers submit no independent correlation ID, so the IDs coincide. The pre-existing missing scope can return 403 regardless of identity.

- source_spec: `_bmad-output/implementation-artifacts/spec-2-20-retire-gateway-command-status-correlation-fallback.md`
  summary: Include the explicit tenant header in the first-domain-service quickstart's Location polling example.
  evidence: `docs/getting-started/first-domain-service.md` mentions only the same token, but the status route already requires explicit scope and returns 403 otherwise.

- source_spec: `_bmad-output/implementation-artifacts/spec-2-20-retire-gateway-command-status-correlation-fallback.md`
  summary: Correct the status key examples in the deployment and disaster recovery guides and distinguish physical Dapr key prefixes from the logical key.
  evidence: The deployment progression, Docker Compose, and disaster recovery guides contain stale correlation-based key patterns. `CommandStatusConstants.BuildKey` was message-primary at the Story 2.20 baseline.

## Deferred from the resumed Story 5.5 quick review

- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-internal-and-domain-service-trust-boundary-plan.md`
  summary: Require authenticated actor binding before the SDK considers a legacy query's administrator hint.
  evidence: The base dispatcher passed unbound query actor data to independently registered administrator verifiers. Tenants strips the hint separately. The follow-up moves supplied-binding validation before verifier invocation but leaves the legacy unbound lane intact.
  status: done 2026-12-12
  resolution: Added `QueryActorAuthorityBinding` (outbound `DaprDomainQueryInvoker` and `DomainServiceWorkloadAssertionHandler` binding `eventstore:bound-tenant`, `eventstore:bound-domain`, and `eventstore:bound-actor` for legacy queries carrying `IsGlobalAdmin = true` when the issuer supports resource binding) and `DomainQueryActorBinding` on the domain-service receiver (`POST /query`, `DomainRouteCatalogGuard`, `DomainQueryDispatcher`, and `DomainServiceAdministratorAssertions.RebuildAsync`). Any supplied signed actor/tenant/domain binding mismatch or ambiguity fails closed before verifier invocation or query dispatch (`403` on `/query` and catalog guard, `safe-denial` in `DomainQueryDispatcher`); administrator hint verification now requires verified `QueryCallerAuthorityBinding` or an unambiguous signed `eventstore:bound-actor` claim matching `QueryEnvelope.UserId` on an authenticated `EventStoreWorkload` principal (with consistent `OriginalActorId`/`IsDelegated`/`DelegationId` metadata) before any `IDomainServiceAdministratorVerifier` runs, while unbound legacy queries strip `IsGlobalAdmin` without invoking verifiers. Regression tests added in `DomainServiceQueryActorBindingTests`, `CatalogReceiverScopeTests`, `DomainServiceWorkloadAssertionHandlerTests`, and `DaprDomainQueryInvokerTests`.

- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-internal-and-domain-service-trust-boundary-plan.md`
  summary: Apply canonical domain-service guards to the effective selected request path.
  evidence: Startup and late endpoint checks at base resolve only the raw route template. A selected parameterized endpoint falls into the noncanonical policy bucket even when serving a canonical path.
  status: done 2026-12-12
  resolution: Added `EventStoreDomainServiceRouteMatcher` and updated `EventStoreDomainServiceEndpointInventory`, `EventStoreDomainServiceSecurityStartupValidator`, and `EventStoreDomainServiceSecurityExtensions.UseEventStoreDomainServiceEndpointSecurity` so both startup validation and runtime/late endpoint enforcement evaluate canonical domain-service and sidecar guards against parameterized/catch-all/optional/complex route templates (failing closed on custom or host-replaced constraints) as well as the effective selected request path (`Request.Path` and `PathBase + Path`, including case variants, trailing slashes, percent-encoded paths, and non-`RouteEndpoint` selections). Any parameterized endpoint overlapping or serving a canonical path must carry the exact canonical operation policy, pass `HasCanonicalOperationPolicyAsync`, and install `DomainRouteCatalogGuardMetadata` when accepting POST, while legitimate noncanonical parameterized endpoints and probes continue to work. Regression tests added in `DomainServiceCanonicalPathGuardTests`.

- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-internal-and-domain-service-trust-boundary-plan.md`
  summary: Reject duplicate tenant or provenance fields before binding the projection callback DTO.
  evidence: The base gateway's MVC JSON binding can resolve duplicate fields before the callback verifier runs. Canonicalization and provenance verification have no access to the original multiplicity.

- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-internal-and-domain-service-trust-boundary-plan.md`
  summary: Return support-safe projection callback model-binding errors before publisher authentication.
  evidence: The unchanged public MVC error factory can include caller-controlled formatter error paths from callback body keys before provenance verification.

- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-internal-and-domain-service-trust-boundary-plan.md`
  summary: Enforce physical cardinality of the signed workload caller identity.
  evidence: The unchanged receiver evaluator deduplicates caller claims before checking count, unlike the bound issuer's claim-count check.
  status: done 2026-12-12
  resolution: `WorkloadAssertionEvaluator.Evaluate` now counts every physical `EventStoreWorkloadAuthenticationDefaults.CallerClaimType` claim in `validated.FindAll(...)` without `.Distinct(...)`, rejecting missing or single blank/whitespace caller claims with `CallerMissing` and rejecting any duplicate caller claims (identical, differing, blank/whitespace, or split across `ClaimsIdentity` instances) with `CallerAmbiguous`. Regression tests added in `WorkloadAssertionEvaluatorTests`.

- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-internal-and-domain-service-trust-boundary-plan.md`
  summary: Put authority discovery, signing-key retrieval, and queue waits inside one issuance deadline.
  evidence: Q-5 fixes the response-body deadline on the token POST. The base metadata requests retain per-HTTP-request timeouts and the gate waits depend on caller cancellation instead of an overall budget.

- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-internal-and-domain-service-trust-boundary-plan.md`
  summary: Require authenticated actor binding before restoring a domain-service command's administrator context.
  evidence: QS-1. For unenrolled domains, `/process` can rebuild administrator context after a current-membership check without proving that the request is bound to the named actor. Complete-source admission is optional there. Verify the trusted actor before the membership lookup while preserving authenticated delegated commands.
  status: done 2026-12-12
  resolution: Added `CommandActorAuthorityBinding` (outbound `DaprDomainServiceInvoker`, `DaprCommandPreAdmissionAuthorizer`, and `DomainServiceWorkloadAssertionHandler` binding `eventstore:bound-tenant`, `eventstore:bound-domain`, and `eventstore:bound-actor` when the issuer supports resource binding) and `DomainCommandActorBinding` on the domain-service receiver (`POST /process`, `POST /process/authorize`, `DomainRouteCatalogGuard`, `DomainServiceRequestRouter`, and `DomainServiceAdministratorAssertions.RebuildAsync`). Any supplied signed actor/tenant/domain binding mismatch fails closed with HTTP `403` and bounded `WorkloadAuthenticationTelemetry` denial before membership lookup or processing; administrator context restoration now requires verified complete-source binding or an unambiguous signed `eventstore:bound-actor` claim matching `CommandEnvelope.UserId` on an authenticated `EventStoreWorkload` principal (with consistent `eventstore:verified-origin`/`eventstore:verified-actor` metadata for delegated commands) before any `IDomainServiceAdministratorVerifier` membership check runs. Regression tests added in `DomainServiceCommandActorBindingTests`, `CatalogReceiverScopeTests`, `DomainServiceWorkloadAssertionHandlerTests`, and `DaprDomainServiceInvokerTests`.

- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-internal-and-domain-service-trust-boundary-plan.md`
  summary: Enforce a workload assertion's signed tenant binding on domain replay.
  evidence: QS-2. The operation policy preserves authenticated resource bindings, but replay applies catalog tenant eligibility without comparing the signed tenant binding to the canonical request tenant. Prove matching signed scope is accepted and mismatched scope is denied before reconstruction.
  status: done 2026-12-12
  resolution: Added `DomainReplayTenantBinding` and enforced it on `POST /replay-state`, in `DomainRouteCatalogGuard` before catalog lease admission, and in `DomainServiceRequestRouter.Replay`/`ReplayAsync` before reconstruction. When `eventstore:bound-tenant` is present on the workload principal, it must be a single non-blank exact match for the canonical request tenant (`TenantCanonicalizer.TryCanonicalize`); mismatched, non-canonical, wildcard, reserved (`system`), malformed, or ambiguous bindings fail closed with HTTP `403` and bounded `WorkloadAuthenticationTelemetry` denial before any aggregate reconstruction runs, while unbound operation-only assertions remain accepted. Regression tests added in `DomainServiceReplayTenantBindingTests` and `CatalogReceiverScopeTests`.

- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-internal-and-domain-service-trust-boundary-plan.md`
  summary: Supply the provider verification credential in the BMad Pact CI example.
  evidence: QH-1. Both copies of the example enforce an environment-provided test credential that their own Verify pacts step does not supply or generate.
  status: done 2026-12-04
  resolution: Both examples scope the configured test-provider credential to the verifier step and distinguish it from the broker token.

- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-internal-and-domain-service-trust-boundary-plan.md`
  summary: Keep BMad Pact examples deterministic without embedding operational credentials.
  evidence: QH-2. Both BMad copies persist newly generated values in exact request bodies or header matcher examples, so sorting interactions cannot make repeated pact generation stable.
  status: done 2026-12-04
  resolution: Both copies use stable mock examples with runtime provider injection. The local Pact smoke test produced byte-identical contracts and verified live against runtime inputs.

- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-internal-and-domain-service-trust-boundary-plan.md`
  summary: Reject PubSub at startup when the authority cannot issue the required projection provenance.
  evidence: QH-3. Startup accepts a generic resource-binding capability, but the built-in authority profile rejects a projection notification's binding shape. Prove startup refusal for unsupported configurations and end-to-end delivery for any supported binding profile.
  status: done 2026-12-04
  resolution: Startup validation distinguishes projection provenance from the issuer's domain binding support. The Development publisher still round-trips both overloads through the gateway.

- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-internal-and-domain-service-trust-boundary-plan.md`
  summary: Apply the shared tenant canonicalizer to both projection notifier overloads.
  evidence: QH-4. The notifier rejects canonicalizable mixed-case tenants and permits the reserved partition through its topic and Direct actor paths. Verify one canonical topic, actor and group, and no effect for invalid or reserved tenants.
  status: done 2026-12-04
  resolution: Both notifier overloads use the shared public tenant canonicalizer before any transport effects. Direct and PubSub tests cover canonical routing and zero effects on denied input.

- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-internal-and-domain-service-trust-boundary-plan.md`
  summary: Restore the real two-gateway persisted projection query comparison under an approved multi-replica composition in Story 2.13's distribution qualification.
  evidence: The withdrawn Dapr projection-notification test compared the same projection-backed Counter value and strong ETag on two gateways. The supported Direct test verifies a single gateway, and the two-sidecar recovery suite verifies state-store readback, not a second public projection query.

## Deferred from: code review of story-internal-and-domain-service-trust-boundary-plan.md (2026-12-05)

- Deferred-work ledger hygiene (`_bmad-output/initiative-eventstore/deferred-work.md:7170-7220`): close or sweep the two pre-existing superseded projection-callback DTO binding items at lines 7170-7176 now that `POST /projections/changed` is retired before body reading/binding, and optionally prefix the QA-4 entry at line 7220 with `QA-4.` for consistency.

- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-internal-and-domain-service-trust-boundary-plan.md`
  summary: QCL-5. Enforce physical claim cardinality for `iat` and `exp` in `WorkloadAssertionEvaluator.TryReadSingleNumericDate`.
  evidence: Pre-existing at `c1faa0bf` (`src/Hexalith.EventStore.ServiceDefaults/Authentication/WorkloadAssertionEvaluator.cs:156-163`): `TryReadSingleNumericDate` deduplicates `iat` and `exp` claims with `.Distinct(StringComparer.Ordinal)` before checking `values.Length == 1`, admitting duplicate identical timestamps instead of rejecting them as ambiguous.
  status: done 2026-12-12
  resolution: `WorkloadAssertionEvaluator.TryReadSingleNumericDate` now counts every physical claim in `principal.FindAll(claimType)` without `.Distinct(...)`, rejecting missing or duplicate `iat`/`exp` claims (identical, differing, or split across `ClaimsIdentity` instances) with `AssertionStale`. Regression tests added in `WorkloadAssertionEvaluatorTests`.

- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-internal-and-domain-service-trust-boundary-plan.md`
  summary: QCL-6. Add verifier-unavailable 503/telemetry events and whitespace-bearer rejection to the forwarded-human owner-query scheme.
  evidence: Introduced by separate commits `1ab34bba5` and `5d0d45230` (`src/Hexalith.EventStore/Authentication/ConfigureJwtBearerOptions.cs:40-51`, `ForwardedOwnerQueryCaller.cs:31-58`, `QueriesController.cs:177-184`, `WorkloadJwtBearerEvents.cs:159-166`): `ForwardedOwnerQueryCaller.Scheme` does not configure `JwtBearerEvents` prefetch/denial telemetry so OIDC outages return `403` without reason/correlation telemetry instead of bounded `503`, and `WorkloadJwtBearerEvents.cs:163-164` allows whitespace-only `Bearer   ` past the `credential-conflict` gate before `QueriesController` returns `403`.
  status: done 2026-12-12
  resolution: Configured `ForwardedOwnerQueryJwtBearerEvents` on `ForwardedOwnerQueryCaller.Scheme` to prefetch OIDC metadata and emit bounded `WorkloadAuthenticationTelemetry` denial events with reason and correlation ID, updated `ForwardedOwnerQueryCaller` and `QueriesController` to return bounded HTTP `503` on verifier outages while preserving `403` on non-outage validation failures, and hardened `WorkloadJwtBearerEvents` to reject whitespace-only `Bearer` values at the `credential-conflict` gate. Regression tests added in `WorkloadJwtBearerEventsTests`, `ForwardedOwnerQueryCallerTests`, and `DaprInternalAuthenticationHandlerTests`.

- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-authenticated-fallback-and-dapr-framework-route-protection-plan.md`
  summary: Prove Story 5.14's D-1 framework-route denials and valid controls on the executable Gateway and Operations hosts with private runtime state.
  evidence: The isolated synthetic app proves the shared HTTP channel boundary and Redis end-state, not these executable host mappings. Gateway status checks and the Operations non-401 POST smoke row do not prove zero handler/actor work or unchanged persisted actor state. Settle with negative and valid controls on the correctly matched methods on both named hosts, using owned infrastructure.

- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-operators-can-diagnose-recover-and-administer-honestly/tickets/story-admin-claims-normalization-plan.md`
  summary: Classify the existing tenantless Admin Dapr infrastructure diagnostics explicitly.
  evidence: The component and health/history routes have fixed tenantless operations and role checks. A separate policy decision is needed before changing their scope or catalog admission.

- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-operators-can-diagnose-recover-and-administer-honestly/tickets/story-admin-claims-normalization-plan.md`
  summary: Prove physical tenant-scope cardinality on direct Gateway snapshot and snapshot-policy mutation bodies.
  evidence: The existing Gateway guards do not validate body property duplication or a competing tenant query. The Story 7.2 Admin MVC guards establish both before protected work. Settle the direct Gateway behavior with invalid-scope zero-work and valid controls.
  status: done 2026-12-12
  resolution: Enrolled `AdminStorageCommandController` in Gateway's `AdminTenantAuthorizationFilter` (`Order = -2001`), implemented `IAsyncResourceFilter` request buffering and physical root JSON `tenantId` cardinality validation (rejecting exact/case/Unicode-escaped duplicates, competing body `tenant` aliases, missing/non-string/malformed bodies, non-UTF-8 charsets, and competing `tenantId`/`tenant` query, route, or header scopes with bounded HTTP `403` before protected work), and hardened `AdminStorageCommandController.HasUnambiguousTenantScope()` against competing query/route scopes. Added Gateway host zero-work and persisted state-store regression tests in `AdminStorageCommandGatewayScopeTests`, plus unit tests in `AdminStorageCommandControllerTests` and `AdminTenantAuthorizationFilterTests`.

- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-operators-can-diagnose-recover-and-administer-honestly/tickets/story-admin-claims-normalization-plan.md`
  summary: Adapt the Pub/Sub dashboard dead-letter count to the explicit tenant contract.
  evidence: The pre-existing count request has no selected tenant. Story 7.2 intentionally denies implicit global reads and the dashboard displays N/A. A UI follow-up can send an explicitly selected tenant or remove the unsupported global metric request.
