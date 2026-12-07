# Projects-pinned source-only P1R qualification

This fixture tests the exact EventStore source at both root gitlinks of Projects
`d826a810763d9f31040605681a64887596254863`. It does not qualify published
packages, change the Projects authority index, select Story 7.1, or accept a
result. Earlier-point restores are containment only. Writable rollback stays
`null`.

The `case-map.json` accounts for the 101 exact predecessor rows. It retains 98
behavioral analogues, including the two containment and two refusal cases.
Three release archive/tag provenance rows do not apply. Both source cohorts
instead load fresh Debug Host, Domain and Probe executables. The extra source
cases cover independent provenance, private runtime startup and the two
injected recovery failures. Runtime startup includes a rejected attempt with
two independent strong before/after Dapr reads and no durable change or lease.

`fixture.patch` is the complete test-only overlay against EventStore
`a08ca16d`. The unmodified predecessor overlay is verified, applied only as a
check, and retained separately in each packet. The product and its dependency
revisions are checked out from their committed objects in the disposable
workspace. The fixture uses synthetic tenant coordinates, not Tenants
application calls. The pinned Tenants tree is available to source resolution,
but the retained restore graph shows whether a consumer actually uses it.
All Dapr .NET packages must resolve to 1.19.1 from the Projects Builds catalog. Fixture runtime 1.19.3 is verified separately. Neither the
EventStore nested Builds gitlink nor the Builds archive producer supplies the
effective package graph.

From the EventStore checkout, on Linux amd64 with Docker and `run-with-temp`:

```bash
PYTHONDONTWRITEBYTECODE=1 python3 -m unittest discover -s tools/p1r-source-qualification -p 'test_*.py'
run-with-temp bash tools/p1r-source-qualification/run.sh \
  d826a810763d9f31040605681a64887596254863 /absolute/new/evidence-directory
python3 -B tools/p1r-source-qualification/audit.py /absolute/new/evidence-directory
```

The optional third and fourth runner arguments select the local Projects
object source and the local Builds object source that contains the pinned
archive catalog revision. Their defaults are the adjacent Projects and Builds
repositories. Required Git objects and digest-pinned images must already be
available locally. The runner needs access to the official Dapr archives,
NuGet and the SDK image's Linux bootstrap package sources.

The runner creates a private daemon and non-root SDK runner with read-only
source mounts, fresh restore caches and Redis. It records only native result
structure, approved metadata, hashes and exact failing command boundaries.
Native, graph and runtime evidence do not carry credentials, raw synthetic
business payloads, or provider backups. The scratch observer runs after
`run-with-temp` has closed the qualification workspace. The independent audit
returns nonzero on any blocker and can report technical qualification only
with owner acceptance pending.
