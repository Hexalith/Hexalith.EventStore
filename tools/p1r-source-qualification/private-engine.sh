#!/usr/bin/env bash
# Own a private Docker daemon and SDK runner for one qualifying command.
set -euo pipefail
umask 077

if (( $# < 4 )); then
    printf 'Usage: %s EVIDENCE READ_ONLY_PATH... -- COMMAND [ARG...]\n' "${0##*/}" >&2
    exit 2
fi
base="$(realpath -e -- "$1")"
shift
scratch="$(realpath -e -- "${TMPDIR:?use run-with-temp}")"
if [[ "${scratch##*/}" != hexalith-job.* || "$base" == "$scratch" || "$base" == "$scratch/"* || ! -d "$base" ]]; then
    printf 'Use run-with-temp and an existing evidence directory outside TMPDIR.\n' >&2
    exit 2
fi
receipt="$base/outer-cleanup.json"
bootstrap="$base/runner-bootstrap.json"
if [[ -e "$receipt" || -L "$receipt" || -e "$bootstrap" || -L "$bootstrap" ]]; then
    printf 'Refusing to overwrite an existing isolation receipt.\n' >&2
    exit 2
fi

mounts=()
bind() {
    local source="$1" destination="$2" mode="${3:-}"
    if [[ "$source$destination" == *','* || "$source$destination" == *$'\n'* ]]; then
        printf 'Unsupported mount path.\n' >&2
        exit 2
    fi
    mounts+=(--mount "type=bind,src=$source,dst=$destination${mode:+,$mode}")
}
while [[ $# -gt 0 && "$1" != -- ]]; do
    source="$(realpath -e -- "$1")"
    [[ "$source" != / && "$source" != "$scratch" && "$source" != "$base" ]] || exit 2
    bind "$source" "$source" readonly
    shift
done
[[ "$#" -ge 2 && "$1" == -- ]] || exit 2
shift

uid="$(id -u)" gid="$(id -g)"
if [[ "$uid" == 0 ]]; then
    printf 'The private fixture runner requires a non-root host account.\n' >&2
    exit 2
fi
owner="p1r-private-$(tr '[:upper:]' '[:lower:]' <<< "${scratch##*.}")"
engine="$owner-engine"
runner="$owner-runner"
network="$owner-network"
volume="$owner-engine-data"
label="p1r.isolation=$owner"
engine_image=docker@sha256:1e08cdb63405ca788aea94ef35b792d1e299607c667d33d7bcbcae1fd2611ced
sdk_image=mcr.microsoft.com/dotnet/sdk@sha256:65f3c7c6a25a239ab3e6719f2896147e7b68242ff2d8818dd70498bde6ef8bea
redis_image=docker.io/library/redis:7.4-alpine@sha256:ff02b58f971e7d7d156a1267e283fcbbeee91773b6aa36c49dac28ecfe28eadf
sentinel="p1r-shared-cleanup-sentinel"
sentinel_format='{{.Id}}|{{.Image}}|{{.State.StartedAt}}|{{.State.Running}}'

# The host engine is only used for the outer owned resources. It is never mounted in the runner.
unset DOCKER_CONTEXT DOCKER_TLS_VERIFY DOCKER_CERT_PATH
export DOCKER_HOST=unix:///var/run/docker.sock
stage=check-images
command_exit=null
sentinel_before= sentinel_after= engine_id= runner_id= redis_id= volume_id= network_id= private_version=
inner_absent=false
outer_workspace="$(pwd -P)"

inner() {
    docker exec "$engine" docker "$@"
}

release_owned() {
    local kind="$1" name="$2" found
    local format='{{index .Labels "p1r.isolation"}}'
    local identifiers=(--format '{{.Name}}') flags=()
    if [[ "$kind" == container ]]; then
        format='{{index .Config.Labels "p1r.isolation"}}'
        identifiers=(--all --format '{{.Names}}')
        flags=(--force --volumes)
    fi
    found="$(docker "$kind" ls "${identifiers[@]}")" || return 1
    if ! grep -Fxq -- "$name" <<< "$found"; then return 0; fi
    found="$(docker "$kind" inspect --format "$format" "$name")" || return 1
    [[ "$found" == "$owner" ]] || return 1
    docker "$kind" rm "${flags[@]}" "$name" >/dev/null
}

finish() {
    local status=$? clean=true sentinel_unchanged=false residue kind result
    trap - EXIT INT TERM
    set +e
    if [[ -n "$sentinel_before" ]]; then
        sentinel_after="$(inner container inspect --format "$sentinel_format" "$sentinel" 2>/dev/null)"
        if [[ "$sentinel_before" == "$sentinel_after" ]]; then sentinel_unchanged=true; fi
        # Snapshot the private daemon before destroying it. Forced outer teardown is not
        # evidence that the fixture cleaned its own labeled resources or preserved the sentinel.
        inner_absent=true
        for kind in container volume network; do
            local selectors=(--filter label=p1r.owner --quiet)
            if [[ "$kind" == container ]]; then selectors+=(--all); fi
            residue="$(inner "$kind" ls "${selectors[@]}" 2>/dev/null)" || inner_absent=false
            if [[ -n "$residue" ]]; then inner_absent=false; fi
        done
    fi

    release_owned container "$runner" || clean=false
    release_owned container "$engine" || clean=false
    release_owned volume "$volume" || clean=false
    release_owned network "$network" || clean=false
    for kind in container volume network; do
        local selectors=(--filter "label=$label" --quiet)
        if [[ "$kind" == container ]]; then selectors+=(--all); fi
        residue="$(docker "$kind" ls "${selectors[@]}" 2>/dev/null)" || clean=false
        if [[ -n "$residue" ]]; then clean=false; fi
    done
    if [[ "$clean" != true || "$inner_absent" != true || "$sentinel_unchanged" != true ]]; then
        printf 'Private fixture cleanup or sentinel verification was incomplete.\n' >&2
        if (( status == 0 )); then status=1; fi
    fi
    python3 - "$receipt" "$owner" "$stage" "$command_exit" "$status" "$sentinel_unchanged" \
        "$inner_absent" "$clean" "$sentinel_before" "$sentinel_after" "$engine_id" "$runner_id" \
        "$redis_id" "$network_id" "$volume_id" "$private_version" "$engine_image" "$sdk_image" "$redis_image" "$scratch" <<'PY'
import hashlib
import json
from pathlib import Path
import sys

(path, owner, stage, command, status, unchanged, inner_absent, outer_absent,
 before, after, engine, runner, redis, network, volume, version,
 engine_image, sdk_image, redis_image, scratch) = sys.argv[1:]
receipt = {
    "schema": "hexalith.eventstore.p1r-source-private-engine.v1", "owner": owner,
    "stage": stage, "commandExit": json.loads(command), "wrapperExit": int(status),
    "sentinelBefore": before or None, "sentinelAfter": after or None,
    "sentinelUnchanged": unchanged == "true", "privateResourcesAbsent": inner_absent == "true",
    "ownedResourcesAbsent": outer_absent == "true",
    "cleanupVerified": all(value == "true" for value in (unchanged, inner_absent, outer_absent)),
    "privateEngineVersionAndDriver": version or None,
    "resources": {
        "engine": {"image": engine_image, "id": engine or None},
        "runner": {"image": sdk_image, "id": runner or None},
        "redis": {"image": redis_image, "id": redis or None},
        "networkId": network or None, "engineVolume": volume or None,
    },
}
if stage.startswith("runner-bootstrap/"):
    command_file = Path(scratch) / "bootstrap-command"
    if command_file.is_file():
        receipt["failureCommand"] = [arg.decode() for arg in command_file.read_bytes().split(b"\0")[:-1]]
        subsystem = stage.removeprefix("runner-bootstrap/")
        log = Path(scratch) / (subsystem + ".log")
        if not log.is_file():
            log = Path(scratch) / "private-runner.log"
        with log.open("rb") as stream:
            receipt["diagnosticSha256"] = hashlib.file_digest(stream, "sha256").hexdigest()
with Path(path).open("x", encoding="utf-8") as file:
    json.dump(receipt, file, indent=2, sort_keys=True)
    file.write("\n")
PY
    result=$?
    if (( result != 0 && status == 0 )); then status=1; fi
    if (( status != 0 )); then printf 'Private fixture exit %d (stage %s).\n' "$status" "$stage" >&2; fi
    exit "$status"
}

trap finish EXIT
trap 'exit 130' INT
trap 'exit 143' TERM
for image in "$engine_image" "$sdk_image"; do
    [[ "$(docker image inspect --format '{{.Os}}/{{.Architecture}}' "$image")" == linux/amd64 ]]
done

stage=private-engine-startup
network_id="$(docker network create --label "$label" "$network")"
volume_id="$(docker volume create --label "$label" "$volume")"
engine_id="$(docker run -d --pull never --privileged --name "$engine" --label "$label" --network "$network" \
    --mount "type=volume,src=$volume,dst=/var/lib/docker" \
    "$engine_image" dockerd --host=unix:///var/run/docker.sock --host=tcp://127.0.0.1:2375 --tls=false)"
for _ in {1..90}; do
    if private_version="$(inner info --format '{{.ServerVersion}}|{{.Driver}}' 2>/dev/null)"; then break; fi
    sleep 1
done
[[ -n "$private_version" ]]

stage=private-redis-identity
if ! inner pull "$redis_image" > "$scratch/redis-pull.log" 2>&1; then
    docker save --output "$scratch/redis-image.tar" "$redis_image"
    docker cp "$scratch/redis-image.tar" "$engine:/redis-image.tar"
    inner load --input /redis-image.tar > "$scratch/redis-load.log" 2>&1
fi
[[ "$(inner image inspect --format '{{.Os}}/{{.Architecture}}' "$redis_image")" == linux/amd64 ]]
redis_id="$(inner image inspect --format '{{.Id}}' "$redis_image")"
inner create --name "$sentinel" --label "$label" "$redis_image" >/dev/null
sentinel_before="$(inner container inspect --format "$sentinel_format" "$sentinel")"

stage=qualification-command
docker cp "$engine:/usr/local/bin/docker" "$scratch/p1r-docker"
chmod 755 "$scratch/p1r-docker"
bind "$base" "$base"
bind "$scratch" "$scratch"
bind "$(realpath -e -- "$(command -v run-with-temp)")" /usr/local/bin/run-with-temp readonly
bind "$scratch/p1r-docker" /usr/local/bin/docker readonly

command_exit=0
docker run --init --pull never --name "$runner" --label "$label" --network "container:$engine" \
    "${mounts[@]}" --workdir "$outer_workspace" --env DOCKER_HOST=tcp://127.0.0.1:2375 \
    --env "TMPDIR=$scratch" --env "TMP=$scratch" --env "TEMP=$scratch" \
    --entrypoint /bin/bash "$sdk_image" -c '
        set -euo pipefail
        umask 077
        uid="$1" gid="$2" bootstrap="$3"
        shift 3
        bootstrap_step() {
            local phase="$1"
            shift
            printf "%s\n" "$phase" > "$TMPDIR/bootstrap-stage"
            printf "%s\0" "$@" > "$TMPDIR/bootstrap-command"
            "$@"
        }
        bootstrap_step apt-update apt-get -o Acquire::Retries=2 update > "$TMPDIR/apt-update.log" 2>&1
        bootstrap_step apt-install apt-get -o Acquire::Retries=2 install -y --no-install-recommends jq python3 > "$TMPDIR/apt-install.log" 2>&1
        runner_home="$TMPDIR/runner-home"
        account="$(getent passwd "$uid" | cut -d: -f1 || true)"
        if [[ -z "$account" ]]; then
            if ! getent group "$gid" >/dev/null; then bootstrap_step runner-account groupadd -g "$gid" p1rqualifier; fi
            account=p1rqualifier
            bootstrap_step runner-account useradd -M -u "$uid" -g "$gid" -d "$runner_home" -s /bin/bash "$account"
        else
            bootstrap_step runner-account usermod -d "$runner_home" "$account"
        fi
        bootstrap_step runner-account install -d -m 700 -o "$uid" -g "$gid" "$runner_home"
        bootstrap_step runner-account cd "$TMPDIR"
        jq_version="$(bootstrap_step tool-versions runuser -u "$account" -- jq --version)"
        dotnet_version="$(bootstrap_step tool-versions runuser -u "$account" -- dotnet --version)"
        bootstrap_step tool-versions runuser -u "$account" -- python3 - "$bootstrap" "$jq_version" "$dotnet_version" <<'"'"'PY'"'"'
import json
import os
from pathlib import Path
import sys

with Path(sys.argv[1]).open("x", encoding="utf-8") as file:
    json.dump({"userId": os.getuid(), "python": sys.version.split()[0],
               "jq": sys.argv[2], "dotnet": sys.argv[3]}, file)
    file.write("\n")
PY
        cd "$OLDPWD"
        exec runuser -u "$account" -- "$@"
    ' bootstrap "$uid" "$gid" "$bootstrap" "$@" > "$scratch/private-runner.log" 2>&1 || command_exit=$?
runner_id="$(docker container inspect --format '{{.Id}}' "$runner" 2>/dev/null)" || :
if [[ ! -s "$bootstrap" ]]; then
    stage=runner-bootstrap
    if read -r failed_stage < "$scratch/bootstrap-stage"; then
        case "$failed_stage" in
            apt-update|apt-install|runner-account|tool-versions) stage="runner-bootstrap/$failed_stage";;
        esac
    fi
fi
exit "$command_exit"
