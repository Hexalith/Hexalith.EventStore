# Story 8.6 | Proposed diagnostic disposition for MSAL 4.94.0

**Pending owner decision.** This entire UTF-8 file, with LF endings and a final LF, is the proposed normative text. Only separate, explicit owner approval of its SHA-256 can make it effective. Withholding approval keeps the existing policy and failing sentinel in force.

## Scope of the proposed decision

Allow local implementation and validation of one change to the recognition of vendor request correlations in the shared EventStore diagnostic test policy. The only approved client identity that may appear remains the independently selected, configured ManagedIdentityClientId in the two already designated Azure-Identity events. Exporters that enable these sources can see that identifier. No new identity, data category or channel is permitted.

The reference revision is Hexalith.EventStore `47294ff43f532cf791fe40884112b727024dcfa4` with Builds `6c46e86d4660713d3091757a8eeaebfdf6d234c4` and Tenants `f7c7b7e6d1bee245c89ba09f8a8ef492aceea8d6`. The scope is the net11.0 Release adapter test path with deterministic user-assigned managed identity. Bind the seven selected binaries, paths, package hashes and declared repository commits in `47294ff43f532cf791fe40884112b727024dcfa4/identities.json`, SHA-256 `50a89d1067eecdd86128a3f5881f74916e114537c804000e6cc7b13b74fd7347`.

| Component | Exact package |
|---|---|
| Azure.Core | 1.65.1 |
| Azure.Identity | 1.21.0 |
| Azure.Security.KeyVault.Keys | 4.11.0 |
| Microsoft.Identity.Client | 4.94.0 |
| Microsoft.Identity.Client.Extensions.Msal | 4.92.0 |
| Microsoft.IdentityModel.Abstractions | 8.26.0 |
| System.ClientModel | 1.17.1 |

This binding identifies the observed inputs for diagnostic review only. Package-pin acceptance, the Dapr inventory proposal and catalog changes remain separate decisions. Recheck the bound inputs before implementation. Stop on any relevant SDK, source, formatter, event schema, credential or profile drift, or any newly observed identifier or channel, pending fresh disposition.

## Exact rule

1. Preserve full capture and all current prohibitions. Refuse unreadable payloads. Scan complete original fields and existing equivalent encodings for prohibited content and encoded identities before considering a correlation. Never remove any portion from those scans.
2. Only for channel `EventSource`, source `Azure-Identity`, name `LogMsalAlways`, ID 24 and exactly one payload field, replace the old MSAL 4.92 version recognition with the single literal `4.94.0.0`. Require the case-sensitive prefix `False MSAL 4.94.0.0 ` at offset zero, the existing bracket-free single-line platform segment, then the first bracketed field in the exact form `[yyyy-MM-dd HH:mm:ssZ - <correlation>]`. Require a valid invariant UTC “u” timestamp and one nonzero D-format GUID distinct from every configured or selected client ID. Grant no correlation exception to any other spelling, version, position, malformed field, PII-enabled prefix or event.
3. Exclude only the matched correlation GUID span from the subsequent identity comparison. Inspect the entire remainder, including the platform segment, all body content and decoded views. Reject any unapproved identity, repeated correlation elsewhere or protected value. Count a selected identity only when it actually appears outside that slot and matches the enrolled selection. A correlation alone never supplies selected-identity evidence.
4. Keep event 26 `ManagedIdentityCredentialSelected` unchanged, including its exact source, channel, field count and identity checks. Require positive selected-identity evidence for both event 24 and event 26. Reject any disallowed record even if another record passes. Preserve every other channel restriction and observer. Retain only closed categories, counts and safe fingerprints from observations.

## Conditions after approval

Preserve the original signed-off texts and frozen story intent. This supplement references the following normative SHA-256 values.

- Azure SDK boundary `fcf861aa3ba5d723ca589a8ac8a2a31c54a972fe96a28ec71db69e560ecc2394`
- Azure.Core correction `360da00f91d3134054e4ec3f18c0b96921a36911a89d5935e7d59409634ca07e`
- Identifier-only disposition `a0a746aeab4de17c1b1b95cfa37fbf42a119e29af0c7354fe174d09512b389d9`

Record the actual decision, human approver, scope and supplemental digest in a separate approval record, owning Story 8.6 and context, and boundary register before changing expectations. Preserve historical digests and the 2026-12-06 pin decision. Claim only the review actually performed. Keep the shared classifier and evidence bindings consistent. Any future live authority must explicitly bind both diagnostic digests and the applicable SDK authority.

Retain every test and security assertion. Update the version-bound positive fixture and retain the wrong-version negatives. Add coverage for retired and shortened versions, invalid or misplaced correlations, zero and configured IDs, protected content inside the slot, additional body IDs, and missing selected-event evidence. Keep schema, encoding, channel and canary checks. Preserve the native subprocess, one physical request and typed failure assertions. Rerun the full audited Release adapter suite, affected guards and repeat the offline acquisition measurements. Any remaining failure blocks acceptance.

No raw telemetry export, SDK or adapter changes, package overrides, credential chains, enabled diagnostic switches, listener manipulation, reflection, audit suppression or test bypass. Preserve all cancellation, retry, custody, buffer, remote-only operation and conservative reconciliation requirements. No live Azure access, environment changes, production, Server activation, Story 8.7, G5, managed CI edits, commit, push, PR, publication, deployment, R2 acceptance or Story 34.3 checkpoint changes are granted.
