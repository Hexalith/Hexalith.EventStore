#!/usr/bin/env bash
# Execute the source-only campaign. Never writes to Projects authority or product inputs.
set -euo pipefail
umask 077
here="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd -P)"
owner="$(cd -- "$here/../.." && pwd -P)"
selected=d826a810763d9f31040605681a64887596254863
fixture="tests/Hexalith.EventStore.PublishedCompatibility.Tests"
case_method='*ProjectsPinnedSourceOnlyAsync'

failure() {
    local bundle="$1" boundary="$2" status="$3"
    shift 3
    if [[ -e "$bundle/failure.json" ]]; then return 0; fi
    python3 -B - "$bundle" "$boundary" "$status" "$@" <<'PY'
import json
from pathlib import Path
import sys
bundle, boundary, status, *command = sys.argv[1:]
receipt = {"boundary": boundary, "command": command, "exitCode": int(status)}
with (Path(bundle) / "failure.json").open("x", encoding="utf-8") as output:
    json.dump(receipt, output, indent=2)
    output.write("\n")
PY
}

if [[ "${1:-}" == --campaign ]]; then
    # Called only by the non-root SDK runner with the private daemon endpoint.
    [[ $# -eq 4 && "${DOCKER_HOST:-}" == tcp://127.0.0.1:2375 ]]
    bundle="$2" projects="$3" builds="$4"
    workspace="$TMPDIR"
    export PYTHONDONTWRITEBYTECODE=1
    export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 MSBUILDDISABLENODEREUSE=1
    export DOTNET_CLI_HOME="$workspace/native-dotnet-home"
    unset CI GITHUB_ACTIONS

    stage=runtime-materialization
    command=(python3 -B "$here/runtime.py" --eventstore-repo "$owner" --builds-repo "$builds"
        --destination "$workspace/dapr-binaries" --receipt "$bundle/runtime.json")
    finish_campaign() {
        local attempted=$? retention=0
        trap - EXIT
        set +e
        python3 -B "$here/retain.py" "$workspace" "$bundle" || retention=$?
        if (( attempted != 0 )); then failure "$bundle" "$stage" "$attempted" "${command[@]}"; fi
        if (( retention != 0 )); then
            failure "$bundle" retain-native-evidence "$retention" python3 "$here/retain.py" "$workspace" "$bundle"
            if (( attempted == 0 )); then attempted="$retention"; fi
        fi
        exit "$attempted"
    }
    trap finish_campaign EXIT
    "${command[@]}"

    stage=exact-source-materialization
    command=(python3 -Bu "$here/source.py" --projects "$projects" --evidence "$bundle" --work "$workspace/work")
    "${command[@]}"

    export EVENTSTORE_DAPR_RUNTIME_PROFILE=1.19.3
    export EVENTSTORE_DAPR_RUNTIME_BINARIES="$workspace/dapr-binaries"
    export P1R_QUALIFICATION_SCRATCH_ROOT="$workspace/invocations"
    export P1R_QUALIFICATION_REPOSITORY="$workspace/work/coordinator/references/Hexalith.EventStore"
    export P1R_SOURCE_MATERIALIZED="$workspace/work/materialized.json"
    export P1R_SOURCE_CASE_MAP="$bundle/case-map.json"
    mkdir "$P1R_QUALIFICATION_SCRATCH_ROOT"
    cd "$P1R_QUALIFICATION_REPOSITORY"
    dll="$P1R_QUALIFICATION_REPOSITORY/$fixture/bin/Debug/net11.0/${fixture##*/}.dll"
    stage=persisted-native-cases
    command=(timeout --signal=TERM --kill-after=30s 65m dotnet "$dll" -method "$case_method" -result-xml "$workspace/native.xml")
    "${command[@]}" > "$workspace/native.log" 2>&1
    exit 0
fi

if [[ "${1:-}" == --isolate ]]; then
    [[ $# -eq 4 ]]
    bundle="$2" projects="$3" builds="$4"
    printf '%s\n' "$TMPDIR" > "$bundle/isolation-workspace.txt"
    cd "$owner"
    exec bash "$here/private-engine.sh" "$bundle" "$owner" "$projects" "$builds" -- \
        bash "$here/run.sh" --campaign "$bundle" "$projects" "$builds"
fi

if (( $# < 2 || $# > 4 )) || [[ "$1" != "$selected" || "${TMPDIR:-}" != */hexalith-job.* ]]; then
    printf 'Usage: run-with-temp bash %s %s FRESH_EVIDENCE [PROJECTS_REPO] [BUILDS_REPO]\n' "${0##*/}" "$selected" >&2
    exit 2
fi
bundle="$(realpath -m -- "$2")"
projects="$(realpath -e -- "${3:-"$owner/../projects"}")"
builds="$(realpath -e -- "${4:-"$owner/../builds"}")"
if [[ "$bundle" == "$TMPDIR" || "$bundle" == "$TMPDIR/"* || -e "$bundle" || -L "$bundle" ]]; then
    printf 'Evidence must be a new directory outside the disposable workspace.\n' >&2
    exit 2
fi
mkdir -- "$bundle"
predecessor="$owner/_bmad-output/implementation-artifacts/evidence/p1r-story-7-1-20261130/private-engine-03/run"
cp -- "$here/fixture.patch" "$here/case-map.json" "$bundle/"
cp -- "$predecessor/candidate-fixture.patch" "$bundle/predecessor-fixture.patch"
cp -- "$predecessor/support-boundary-disposition.json" "$bundle/predecessor-case-disposition.json"
# The case map and historical disposition must be compatible before launch.
python3 -B - "$here" "$bundle" <<'PY'
import sys
from pathlib import Path
sys.path.insert(0, sys.argv[1])
from audit import check_map, digest, HISTORICAL_RECEIPT_SHA256, read_json
bundle = Path(sys.argv[2])
prior = bundle / "predecessor-case-disposition.json"
if digest(prior) != HISTORICAL_RECEIPT_SHA256:
    raise SystemExit("Historical case receipt bytes differ")
check_map(read_json(bundle / "case-map.json"), read_json(prior))
PY

status=0
run-with-temp bash "$here/run.sh" --isolate "$bundle" "$projects" "$builds" || status=$?
scratch_status=0
python3 -B - "$bundle" "$TMPDIR" <<'PY' || scratch_status=$?
from pathlib import Path
import json
import sys
bundle, parent = map(Path, sys.argv[1:])
locator = bundle / "isolation-workspace.txt"
scratch = Path(locator.read_text().strip()) if locator.is_file() else parent
absent = scratch.parent == parent and not scratch.exists() and not scratch.is_symlink()
(bundle / "scratch-observation.json").write_text(json.dumps({"workspaceAbsent": absent, "workspace": str(scratch)}) + "\n")
if not absent:
    raise SystemExit(1)
PY
if (( status != 0 )); then
    failure "$bundle" private-engine "$status" bash "$here/private-engine.sh" "$bundle" "$owner" "$projects" "$builds"
elif (( scratch_status != 0 )); then
    failure "$bundle" scratch-cleanup "$scratch_status" run-with-temp bash "$here/run.sh" --isolate "$bundle" "$projects" "$builds"
fi
audit_status=0
python3 -B "$here/audit.py" "$bundle" --output "$bundle/candidate-result.json" || audit_status=$?
if (( status != 0 )); then exit "$status"; fi
exit "$audit_status"
