---
title: 'Story 3.21 Dapr 1.19.2 broker execution-profile preparation'
type: 'feature'
created: '2026-11-26'
status: 'superseded'
superseded_by: 'spec-3-21-phase-b-rehearsal-intake-and-handoff.md'
superseded_on: '2026-12-01'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

Bind the owner-approved Dapr runtime/control-plane and components-contrib 1.19.2, CLI and .NET SDK 1.19.1 to a versioned EventStore profile and the exact Platform comparison configuration. Verify the installer, producer and independent verifier offline, preserving the historical profiles, packets and 24-vector predicates. Keep live capture blocked pending supported remediation, Kafka witnesses, Builds adoption and separate hosted approval. Record the exact handoff and gate owners in Story 3.21. Candidate-02 remains technical FAIL at 20/24. Selection, production eligibility, target custody and G5 remain pending.

</frozen-after-approval>

## Implementation Notes

The explicit profile uses the existing schema-3 packet format and the original
24-vector contract. It locks the comparison configuration by bytes and uses the
Linux amd64 image children for this lane. Historical locks stay byte-identical.
Their exact displaced inputs are retained under
`deploy/dapr/qualification/public-identities/1.19.1-platform-config-v1-inputs/`.
Historical hosted packets retain their own verifier revision.

The installer and producer expose `--validate-only`. The live producer refuses
this preparation profile before output creation. The verifier accepts truthful
negative fixture evidence for integrity and independently checks technical
qualification and authority. The C# caller requires a fresh evidence directory
and surfaces capture refusal before attempting packet verification.

[Story 3.21 records the Platform handoff and remaining gates](spec-3-21-production-dapr-runtime-pin-and-durable-broker-qualification.md#1192-execution-profile-preparation--2026-11-26).

The independent review surfaced historical source, matrix and cleanup controls.
Candidate-02 replays at its original source SHA with all three expected exits
and transcript hashes. The versioned verifier refuses additional broker keys
and contradictory cleanup error inventories. Offline controls cover both tool
archives and extracted hashes, blocked capture and the executed-receipt checks
using synthetic data. Actual loaded CLI and container image receipt binding
remain part of the separate toolchain and hosted preflight evidence.
