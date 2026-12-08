#!/usr/bin/env bash
# Execute the source-only campaign. Never writes to Projects authority or product inputs.
set -euo pipefail
umask 077
here="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd -P)"
owner="$(cd -- "$here/../.." && pwd -P)"
selected=86e6c0f48c80ea1ec7e85860a69b2365a131aacc
fixture="tests/Hexalith.EventStore.PublishedCompatibility.Tests"
case_method='*ProjectsPinnedSourceOnlyAsync'

failure() {
    local bundle="$1" boundary="$2" status="$3"
    shift 3
    if [[ -e "$bundle/failure.json" ]]; then return 0; fi
    python3 -B - "$bundle" "$boundary" "$status" "${failure_log:-}" "$@" <<'PY'
import hashlib
import json
from pathlib import Path
import sys
bundle, boundary, status, log, *command = sys.argv[1:]
receipt = {"boundary": boundary, "command": command, "exitCode": int(status)}
if log and Path(log).is_file():
    with Path(log).open("rb") as stream:
        receipt["diagnosticSha256"] = hashlib.file_digest(stream, "sha256").hexdigest()
if boundary == "private-engine" and (Path(bundle) / "outer-cleanup.json").is_file():
    outer = json.loads((Path(bundle) / "outer-cleanup.json").read_bytes())
    if outer.get("failureCommand"):
        receipt.update(boundary=outer["stage"], command=outer["failureCommand"],
                       diagnosticSha256=outer["diagnosticSha256"])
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

if (( $# < 2 || $# > 4 )) || [[ "${TMPDIR:-}" != */hexalith-job.* ]]; then
    printf 'Usage: run-with-temp bash %s %s FRESH_EVIDENCE [PROJECTS_REPO] [BUILDS_REPO]\n' "${0##*/}" "$selected" >&2
    exit 2
fi
bundle="$(realpath -m -- "$2")"
if [[ "$bundle" == "$TMPDIR" || "$bundle" == "$TMPDIR/"* || -e "$bundle" || -L "$bundle" ]]; then
    printf 'Evidence must be a new directory outside the disposable workspace.\n' >&2
    exit 2
fi
mkdir -- "$bundle"
preflight_failure() {
    local status=$?
    trap - EXIT
    if (( status != 0 )); then
        failure "$bundle" "$stage" "$status" "${command[@]}"
        printf 'Source qualification stopped at %s (exit %d).\n' "$stage" "$status" >&2
        python3 -B "$here/audit.py" "$bundle" --output "$bundle/candidate-result.json" || :
    fi
    exit "$status"
}
trap preflight_failure EXIT
failure_log="$TMPDIR/preflight-stderr.log"
predecessor="$owner/_bmad-output/implementation-artifacts/evidence/p1r-story-7-1-20261130/private-engine-03/run"
stage=copy-source-fixture
command=(cp -- "$here/fixture.patch" "$here/case-map.json" "$bundle/")
"${command[@]}" 2>"$failure_log"
stage=validate-projects-anchor
command=(test "$1" = "$selected")
"${command[@]}" 2>"$failure_log"
stage=resolve-projects-source
command=(realpath -e -- "${3:-"$owner/../projects"}")
projects="$("${command[@]}" 2>"$failure_log")"
stage=resolve-builds-source
command=(realpath -e -- "${4:-"$owner/../builds"}")
builds="$("${command[@]}" 2>"$failure_log")"
stage=copy-predecessor-fixture
command=(cp -- "$predecessor/candidate-fixture.patch" "$bundle/predecessor-fixture.patch")
"${command[@]}" 2>"$failure_log"
stage=copy-predecessor-cases
command=(cp -- "$predecessor/support-boundary-disposition.json" "$bundle/predecessor-case-disposition.json")
"${command[@]}" 2>"$failure_log"
stage=validate-predecessor-and-source-case-map
command=(python3 -B - "$here" "$bundle")
"${command[@]}" 2>"$failure_log" <<'PYTHON'
import sys
from pathlib import Path
sys.path.insert(0, sys.argv[1])
from audit import check_map, digest, HISTORICAL_RECEIPT_SHA256, PREDECESSOR_PATCH, read_json
bundle = Path(sys.argv[2])
prior = bundle / "predecessor-case-disposition.json"
if digest(prior) != HISTORICAL_RECEIPT_SHA256 or digest(bundle / "predecessor-fixture.patch") != PREDECESSOR_PATCH:
    raise SystemExit("Historical case receipt or fixture patch bytes differ")
check_map(read_json(bundle / "case-map.json"), read_json(prior))
PYTHON
trap - EXIT
unset failure_log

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
    failure "$bundle" private-engine "$status" bash "$here/private-engine.sh" "$bundle" "$owner" "$projects" "$builds" -- \
        bash "$here/run.sh" --campaign "$bundle" "$projects" "$builds"
elif (( scratch_status != 0 )); then
    failure "$bundle" scratch-cleanup "$scratch_status" run-with-temp bash "$here/run.sh" --isolate "$bundle" "$projects" "$builds"
fi
audit_status=0
python3 -B "$here/audit.py" "$bundle" --output "$bundle/candidate-result.json" || audit_status=$?
if (( status != 0 )); then exit "$status"; fi
exit "$audit_status"
