# Breaking-Change Proposal & Deprecation Registry

This directory governs SemVer-major breaking changes and public-surface deprecations for all 14 release packages declared in [`tools/release-packages.json`](../../../tools/release-packages.json) and inventoried in [`docs/architecture/public-surface-compatibility-inventory.json`](../public-surface-compatibility-inventory.json).

## Authority & Governance

- **Baseline anchor:** Signed `v8.0.0` (`2ecaf16cdea445be8310d0a1666528f8ddfd50a5`, `net11.0`; `Hexalith.EventStore.RestApi.Generators` stays `netstandard2.0`).
- **Application support.** All applications must use EventStore 8.0.0 or later and remain compatible with the v8 contracts. The release gate starts at the signed 8.0.0 packages. Earlier applications must migrate before upgrading. No earlier release is a compatibility target.
- **Enforcement.** Run `python3 tools/public_surface_compatibility.py check 8.1.0` for source checks and `python3 tools/verify-release-api-compatibility.py <package-directory> 8.1.0` for a packed candidate, substituting the actual candidate version. The latter authenticates all 14 baseline packages, compares public surfaces and assemblies, then runs the isolated consumers.
- **Historical proposals.** The registry retains earlier decisions for traceability. The approved Admin actor lookup migration is part of the v8 baseline. Its approval applies only to the unchanged snapshot. Any new incompatible change requires a later major and a new approved proposal.
- **Approval control:** Standard GitHub pull request + green required CI checks on the exact commit SHA + explicit maintainer PR approval/merge (`_bmad-output/initiative-eventstore/sprint-change-proposal-2026-11-29.md`).

## Schema (`registry.json`)

```json
{
  "schema_version": 1,
  "baseline_tag": "v8.0.0",
  "baseline_commit": "2ecaf16cdea445be8310d0a1666528f8ddfd50a5",
  "proposals": [
    {
      "proposal_id": "BCP-YYYY-NNNN",
      "status": "approved",
      "target_major": 9,
      "affected_surface_ids": ["api:Hexalith.EventStore.Testing.Integration"],
      "migration_path": "Concrete consumer migration steps.",
      "approval_pr_url": "https://github.com/Hexalith/Hexalith.EventStore/pull/1234",
      "preserves_inventory": true,
      "preserves_evidence": true
    }
  ],
  "deprecations": [
    {
      "symbol": "Namespace.TypeOrMember",
      "package_id": "Hexalith.EventStore.Contracts",
      "replacement": "Documented replacement API or contract",
      "migration_path": "Concrete consumer migration steps."
    }
  ]
}
```

## Non-Negotiable Rules

1. **Exact inventory IDs:** Every entry in `affected_surface_ids` must match an exact canonical `surface_id` in `docs/architecture/public-surface-compatibility-inventory.json`. Unknown IDs fail closed.
2. **SemVer-major only:** Breaking changes or removals are refused on patch, minor, or unapproved major releases. An approved proposal only authorizes breaking changes when `candidate_major > baseline_major` and `baseline_major < proposal.target_major <= candidate_major` (refusing future-major and baseline-or-older proposals while preserving prior approved major proposals across multi-major jumps against the same baseline).
3. **No waivers:** Proposals may never waive inventory completeness, migration documentation, or isolated package-only consumer proof (`waives_inventory`, `waives_migration`, `waives_evidence`, etc. fail closed).
4. **No AC4 shortcuts:** Proposals for AC4 Dapr/Platform ownership surfaces (`ac4-stream-reader`, `ac4-descriptor-bindings`, `ac4-admin-actor-lookup`) may never use provider-dependent shims, fabricated legacy metadata, silent endpoint reinterpretation, forced package/catalog updates, or broadened actor-state grants.
5. **Documented deprecations:** Every `[Obsolete]` public type, member, enum value, or interface member across the 14 manifest packages (including linked `<Compile Include>` files) must have an entry in `deprecations` with non-empty `replacement` and `migration_path`.
6. **Downstream ownership:** Proposals for Stories `2.20`, `3.24`, `5.6`, `5.7`, `7.11`, and `7.19` are authored in their own stories/PRs — never pre-authored here.
