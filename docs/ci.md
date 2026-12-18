# EventStore CI and qualification

Hexalith.CiCd owns the workflows, CI configuration, the Builds gitlink and its
`.gitmodules` section. Change that policy in Hexalith.CiCd and let delivery apply
it. EventStore owns the product checks under `.github/actions/`.

Managed CI restores and builds `Hexalith.EventStore.CI.slnx` in Release with
`UseHexalithProjectReferences=false`. Every retained product test project is in
the solution. The shared classifier runs ordinary unit tests, then environment
setup, the unit hook, ordinary integration/browser tests and the integration
hook. Enabled project exclusions always map to a real hook or qualification job.

| Coverage | Managed execution |
| --- | --- |
| Ordinary API/unit/adapter/package contracts | Shared unit stage |
| Browser, AppHost and other ordinary integration suites | Shared integration stage; browsers and Dapr enabled |
| Payload vectors and invariant globalization | `after-unit-tests`; existing Release assemblies, minimum counts and fail-skips retained |
| Azure authority schema | `after-unit-tests`, only `AzureIdentityAuthoritySchemaTests`; no Azure authority or custody secrets |
| Manifest package inventory, archive validation and all package consumers | `after-unit-tests`; pack existing Release output, then compile isolated consumers |
| Hosted checkpointed process API | The DomainService package consumer executes the real process-host proof |
| Actor-admission diagnostics, broker execution profile and profile bridge | `after-unit-tests`; offline product suites with no live authority |
| Folded snapshot compatibility | `after-unit-tests`; pack existing current-module output and compile isolated old/current consumers |
| Server live sidecars | `after-integration-tests`; fixture-owned Dapr 1.18.2 sidecar/placement/scheduler and private Redis ports |
| Published compatibility | `after-integration-tests`; original authenticated 1.18.4 private archives and isolated historical consumers |
| Payload lifecycle | `after-integration-tests`; isolated pinned daprd 1.18.7 and PostgreSQL fixture |
| Kubernetes crypto | `after-integration-tests`; lock-verified daprd 1.19.1, kind 0.31.0 and pinned node image; explicit 14-test lane |
| Kafka qualification | `nightly` runs the pinned Kafka profile on an exclusive hosted worker |
| Live-scale projections | `nightly` runs the explicit LiveScale tests against Dapr 1.19.3 |
| Real Azure conformance | Explicit rendered manual qualification on the designated private runner and approval environment |

## Nightly checks

The full hook runs Kafka followed by all 11 explicit LiveScale cases when
invoked without a shard, including on Builds v6.21.0. Once CiCd delivers a
Builds release supporting `.github/actions/nightly/shards.json`, the shared
release workflow prepares four independent hosted runners.

| Shard | Required coverage |
| --- | --- |
| `brokers` | Kafka qualification and production-authority rejection |
| `buffered` | Buffered dispatcher recovery at 10,001 and 32,769 events |
| `streamed` | Streamed dispatcher recovery at 10,001 and 32,769 events |
| `projections` | All remaining LiveScale cases, including inherited-owner replay, shared epoch and serialized telemetry checks |

The three test groups enforce minimum counts of 2, 2 and 7 and fail on skips.
New LiveScale cases automatically join `projections` unless they carry one of
the two dispatcher owner traits. Each runner uploads `eventstore-nightly-<shard>`.
Compare the phase elapsed times in the dispatcher TRX output to distinguish
staging, promotion, resumption and inherited-owner replay costs.

## Product fixtures

Product fixture preparation may install isolated runtimes and create disposable
backends. It never replaces the infrastructure pinned by shared Builds. Private 1.18.2
resources have unique names, loopback ports and exact owned container IDs;
cleanup checks owner labels and preserves the shared infrastructure snapshot.
Catalog and payload 1.18.7 selectors are independent of the shared runtime.
The existing Platform boundary still applies: these fixtures are retained until
an approved Platform replacement passes the same product contracts.

The OQ8 tests keep PostgreSQL under fixture ownership. A GitHub Actions service
can pull the pinned image, report readiness and clean up at job exit, but its
lifetime is the job. The fixture runs from local xUnit as well as multiple CI
lanes. It allocates a fresh loopback port and database credential per run,
records the exact container ID, and checks cleanup after successful and failed
initialization. Replacing it with a job service would require a second local
startup path and would move the cleanup checks outside the test. Each lane
should preload the reviewed digest, then let the fixture check it and start its
own container. [GitHub Actions service container lifecycle](https://docs.github.com/en/actions/tutorials/use-containerized-services/use-docker-service-containers)

The MVP deployment target is on-premises Kubernetes. Qualify the applicable
native and Kubernetes/kind product routes. Live Azure and its private runner,
environment, owner authority and custody provisioning are deferred until
post-MVP.

The historical published consumers use the SDK 10.0.402 latest-patch policy.
Folded snapshot compatibility still executes a net10.0 consumer, and the
profile and package checks use the historical runtimes where required. Keep .NET
10 Core and ASP.NET runtimes available alongside the current .NET 11 toolchain.
A successful local check does not prove that the shared hosted job provides
this toolchain.

The future manual `payload-azure` job requires all of the following:

- A compatible published immutable Builds release and successful ordinary CI
  at the exact qualification source SHA.
- Explicit `workflow_dispatch` on the rendered `qualification.yml`, selecting
  `job=payload-azure` with exact lowercase `authority-sha256`. Its default
  `nightly` selection never selects the manual Azure lane.
- Runner group `payload-protection-azure-private-ephemeral`, labels
  `[self-hosted, linux, x64]`, and approval environment
  `payload-protection-azure-conformance`.
- Explicit environment secrets `PAYLOAD_AZURE_AUTHORITY_JSON` and
  `PAYLOAD_AZURE_CUSTODY_JSON`, mapped only to the qualification action step.
- Owner-provisioned private networking and the existing hash-pinned daprd
  1.18.7 executable. Shared preparation builds once with `environment: preserve`.

The generic private-job contract supplies `HEXALITH_AUTHORITY_SHA256` and
`HEXALITH_SOURCE_SHA`; the action maps them to its strict request validator.
It verifies digest, exact source, expiry and custody binding before
service commands. The unchanged `AzureLiveAuthority.Load` enforces the complete
closed authority, resource/identity/network bindings, owner receipt and fault
windows before fixture initialization or Azure calls. Healthy tests and the
externally prepared fault-observation class keep their minimum counts and
fail-skips behavior. This job creates no owner authority, changes no Azure
resource or network, and does not prepare faults. Its authority files are mode
0600 beneath the disposable job directory and are removed on exit. Ordinary CI,
unattended releases and nightly jobs receive no Azure authority.

Run disposable verification beneath `run-with-temp`; package feeds, source
exports and output scratch belong under its `TMPDIR`. Keep useful logs outside
that directory. Do not suppress dependency audits or product failures. The
preparation exception in CiCd's story 20 is limited to committed pre-adoption
product pushes and expires on accepted adoption. After adoption, every module
push requires successful `python3 references/Hexalith.Builds/check.py`.

The offline source-trust fixture obtains commitlint 21.2.4 through the selected
direct Builds' signed, integrity-locked guard tools in its disposable workspace.
It validates its fixture commit messages against the exact root legacy policy
while that file exists, then the canonical Builds policy after adoption retires
the root tooling. No root `node_modules` installation is required by this check.

Release publication follows CiCd's central nightly process. The migration
remains open until the adopted perimeter, normal checker and green CI are
verified and EventStore has its own passing publication or valid no-release
outcome. Use a central nightly run started after adoption on main, scheduled
or authorized with `qualify-bump: false`. An unexecuted lane is reported as such.
