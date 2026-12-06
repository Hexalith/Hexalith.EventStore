#!/usr/bin/env python3
"""Build the isolated EventStore payload-crypto 1.19.2 candidate."""
import argparse
import base64
import datetime as dt
import difflib
import fcntl
import hashlib
import io
import json
import os
import platform
import re
import shutil
import signal
import socket
import stat
import struct
import subprocess
import sys
import tempfile
import time
import xml.etree.ElementTree as ET
import zipfile
from contextlib import contextmanager
from pathlib import Path, PurePosixPath

ROOT = Path(__file__).resolve().parents[1]
SCRIPT = "tools/payload_crypto_1192.py"
TESTS = "tools/tests/test_payload_crypto_1192.py"
PROFILE = "deploy/dapr/qualification/payload-crypto-1.19.2.v1.json"
PROFILE_SHA256 = "7222abaac254dbf0b3b1d1278d1ddf544dfae84a614098971a07819fce398c15"
BUILDS = "references/Hexalith.Builds"
AUTHORITY = "src/Hexalith.EventStore.PayloadProtection/PayloadProtectionAuthorityProfile.cs"
LANE = "tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests/"
FIXTURE = LANE + "KubernetesCryptoFixture.cs"
ENVIRONMENT = LANE + "KubernetesCryptoLiveEnvironment.cs"
SOURCE = "https://api.nuget.org/v3/index.json"
AUDIT_FILES = ("service_index.dat", "vuln_index.dat", "vuln_data_base.dat", "vuln_data_update.dat")
EXPLICIT = rb"\[Fact\(Explicit = true\)\]\n    public async Task (\w+)\(\)"
REFUSAL = "Live 1.19.2 qualification requires separate authorization for this exact build and owned worker."
ADMISSION = ".payload-crypto-1192-admission.json"
MARKER = "Hexalith.EventStore.slnx"
GIT = "/usr/bin/git"
APPROVAL_SCHEMA = "hexalith.eventstore.payload-crypto-execution.v2"
FAILURE_DISPOSITION = "discard-exclusive-disposable-worker"
APPROVAL_BOUNDARY = (
    "Obtain the exact expected approval SHA-256 independently from the authenticated later decision. "
    "This runner checks the supplied receipt against that digest and subject, but cannot create the decision "
    "or attest issuer identity or authority."
)
EXECUTE_OPTIONS = ("--approval", "--expected-approval-sha256", "--manifest", "--bundle", "--evidence")
PYTHON_FLAGS = ("-I", "-S", "-B")
SOURCE_TOKEN_DOMAIN = b"hexalith.eventstore.payload-crypto.synthetic-source.v1\0"


class Refusal(ValueError):
    """The candidate is incomplete or a scope/input check failed."""


def require(condition, reason):
    if not condition:
        raise Refusal(reason)


def sha256(data):
    return hashlib.sha256(data).hexdigest()


def file_digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def canonical(data):
    return (json.dumps(data, sort_keys=True, separators=(",", ":"), ensure_ascii=True) + "\n").encode()


def relative(value):
    path = PurePosixPath(value)
    require(not path.is_absolute() and ".." not in path.parts and path.as_posix() == value,
            "noncanonical relative path")
    return Path(value)


def checked_regular(path):
    require(path.is_file() and path.resolve(strict=True) == path, f"not a regular, nonlinked file: {path.name}")
    return path


def bound_bytes(path, digest):
    data = checked_regular(path).read_bytes()
    require(sha256(data) == digest, f"SHA-256 mismatch: {path.name}")
    return data


def write_once(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("xb") as stream:
        stream.write(data)


def load_profile(root=ROOT):
    profile = json.loads(bound_bytes(root / PROFILE, PROFILE_SHA256))
    require(profile["scope"] == "isolated-synthetic-build-candidate"
            and profile["executionAuthorized"] is False, REFUSAL)
    return profile


def bind_review(profile, inputs):
    review = profile["review"]
    data = {role: bound_bytes(inputs / relative(review[role]["file"]), review[role]["sha256"])
            for role in ("manifest", "archive", "acceptance")}
    subject = json.loads(data["acceptance"])["subject"]
    require(subject["reviewManifestSha256"] == review["manifest"]["sha256"]
            and subject["reviewArchiveSha256"] == review["archive"]["sha256"]
            and subject["eventStoreReviewCommit"] == profile["source"]["eventStoreCommit"]
            and subject["proposedNormativeSha256"] == review["normativeSha256"]
            and subject["prospectiveEffectiveAuthoritySha256"] == review["prospectiveAuthoritySha256"]
            and subject["runtimeAndComponentsContrib"] == profile["runtime"]["version"]
            and subject["sdk"] == "1.19.1" and subject["previousRevisionAndAuthorityPreserved"] is True,
            "review receipt does not accept this exact candidate content")
    acceptance = json.loads(data["acceptance"])
    require(acceptance["state"] == "CONTENT_ACCEPTED_EXECUTION_NOT_AUTHORIZED"
            and acceptance["authorization"]["qualificationSpecificationContentAccepted"] is True
            and acceptance["authorization"]["testsOrRehearsalAuthorized"] is False,
            "not a content-only review receipt")
    with zipfile.ZipFile(io.BytesIO(data["archive"])) as archive:
        normative = archive.read(review["normativeAttachment"])
        require(sha256(normative) == review["normativeSha256"]
                and archive.read("review-manifest.json") == data["manifest"]
                and sha256(archive.read("revision-4-normative.txt")) == review["priorNormativeSha256"]
                and sha256(archive.read("eventstore-runtime-reference-lock.json")) == profile["runtime"]["lock"]["sha256"],
                "the accepted archive does not bind the exact amendment, preserved predecessor and runtime lock")
    for normative_name, authority_name in (
        ("normativeSha256", "prospectiveAuthoritySha256"), ("priorNormativeSha256", "priorAuthoritySha256")
    ):
        derivation = (b"HXPA\x03" + bytes.fromhex(review["predecessorEffectiveAuthoritySha256"])
                      + bytes.fromhex(review[normative_name]))
        require(sha256(derivation) == review[authority_name], "authority derivation mismatch")


def child_env(tmp, sdk=None):
    env = {"PATH": "/usr/bin:/bin", "LC_ALL": "C.UTF-8", "TMPDIR": str(tmp),
           "TMP": str(tmp), "TEMP": str(tmp), "GIT_CONFIG_NOSYSTEM": "1",
           "GIT_CONFIG_GLOBAL": "/dev/null", "GIT_NO_REPLACE_OBJECTS": "1", "GIT_OPTIONAL_LOCKS": "0"}
    if sdk is not None:
        env.update({"DOTNET_ROOT": str(sdk.parent), "DOTNET_CLI_HOME": str(tmp / "dotnet-home"),
                    "DOTNET_CLI_TELEMETRY_OPTOUT": "1", "DOTNET_NOLOGO": "1",
                    "MSBUILDDISABLENODEREUSE": "1", "DOTNET_SKIP_FIRST_TIME_EXPERIENCE": "1",
                    "DOTNET_CLI_USE_MSBUILD_SERVER": "0", "NuGetAudit": "true"})
    return env


def git(repo, args, env):
    return subprocess.check_output([GIT, "-C", str(repo), *args], env=env, stderr=subprocess.PIPE)


def verify_source(root, profile, env):
    source = profile["source"]
    base, builds = source["eventStoreCommit"], source["buildsGitlink"]
    require(git(root, ["rev-parse", "HEAD"], env).decode().strip() == base,
            "EventStore HEAD is not the bound baseline")
    require(git(root, ["diff", "--no-ext-diff", "--no-textconv", "--name-only",
                       "--ignore-submodules=all", base, "--"], env) == b"",
            "tracked EventStore source drifted from the bound baseline")
    expected = f"160000 commit {builds}\t{BUILDS}\n".encode()
    require(git(root, ["ls-tree", base, BUILDS], env) == expected, "the direct Builds gitlink changed")
    builds_repo = root / BUILDS
    require(builds_repo.resolve(strict=True) == builds_repo
            and git(builds_repo, ["rev-parse", "HEAD"], env).decode().strip() == builds
            and git(builds_repo, ["diff", "--no-ext-diff", "--no-textconv", "--name-only",
                                  "--ignore-submodules=all", builds, "--"], env) == b"",
            "the direct Builds source does not match the bound gitlink")
    return builds_repo


def extract_snapshot(repo, revision, dest, env, paths=()):
    dest.mkdir(mode=0o700, parents=True, exist_ok=True)
    records = git(repo, ["ls-tree", "-r", "-z", revision, "--", *paths], env).split(b"\0")
    selected = []
    for record in filter(None, records):
        header, name = record.split(b"\t", 1)
        mode, kind, oid = header.split()
        if mode in {b"120000", b"160000"}:
            # Do not materialize Git links or unrelated repository metadata symlinks.
            continue
        require(kind == b"blob" and mode in {b"100644", b"100755"}, "unsupported Git tree entry")
        selected.append((relative(name.decode()), mode, oid))
    inventory = {}
    # Use raw Git blobs, not archive/worktree bytes translated by .gitattributes.
    with tempfile.TemporaryFile(dir=env["TMPDIR"]) as requests, tempfile.TemporaryFile(dir=env["TMPDIR"]) as blobs:
        requests.write(b"".join(oid + b"\n" for _, _, oid in selected))
        requests.seek(0)
        subprocess.run([GIT, "-C", str(repo), "cat-file", "--batch"], env=env, stdin=requests,
                       stdout=blobs, check=True)
        blobs.seek(0)
        for path, mode, oid in selected:
            actual, kind, size = blobs.readline().split()
            require(actual == oid and kind == b"blob", "Git blob identity mismatch")
            content = blobs.read(int(size))
            require(blobs.read(1) == b"\n", "incomplete Git blob")
            write_once(dest / path, content)
            if mode == b"100755":
                (dest / path).chmod(0o755)
            inventory[path.as_posix()] = {"gitObject": oid.decode(), "mode": mode.decode(), "sha256": sha256(content)}
        require(not blobs.read(1), "unexpected extra Git blobs")
    return sha256(canonical(inventory))

def verify_snapshot(tree, profile):
    for group in ("amendment", "projectedFiles", "unchangedInputs"):
        for path, digest in profile["source"][group].items():
            bound_bytes(tree / relative(path), digest)
    bound_bytes(tree / BUILDS / "Props/Directory.Packages.props", profile["source"]["buildsCatalogSha256"])
    runtime = profile["runtime"]
    lock = json.loads(bound_bytes(tree / relative(runtime["lock"]["path"]), runtime["lock"]["sha256"]))
    locked = lock["runtime"]
    require(locked["version"] == runtime["version"] and locked["componentsVersion"] == runtime["componentsContribVersion"]
            and locked["binarySha256"] == runtime["binarySha256"] and locked["archives"]["daprd"] == runtime["archive"]
            and locked["sources"][:2] == runtime["sources"], "runtime selection differs from the certified public input lock")
    go_mod = bound_bytes(tree / relative(runtime["goMod"]["path"]), runtime["goMod"]["sha256"])
    require(lock["inputs"][runtime["goMod"]["path"]] == runtime["goMod"]["sha256"]
            and re.findall(rb"^\s*github\.com/dapr/components-contrib v([^\s]+)$", go_mod, re.M)
            == [runtime["componentsContribVersion"].encode()], "embedded contrib source pin differs from the lock")
    checksum_path = runtime["archive"]["checksumPath"]
    checksum = bound_bytes(tree / relative(checksum_path), lock["inputs"][checksum_path]).split()
    require(checksum and checksum[0].decode() == runtime["archive"]["sha256"], "daprd public archive checksum mismatch")
    suite = checked_regular(tree / relative(profile["execution"]["suiteSource"])).read_bytes()
    names = [name.decode() for name in re.findall(EXPLICIT, suite)]
    require(names == profile["execution"]["explicitMethods"] and len(set(names)) == len(names) == 15
            and suite.count(b"[Fact(") == 15 and b'[Trait("Lane", "KubernetesCrypto")]' in suite,
            "the unchanged test source does not contain exactly the 15 explicit cases")


def substitute(data, old, new, count=1):
    old, new = old.encode(), new.encode()
    require(data.count(old) == count, "projected edit did not match its exact occurrence count")
    return data.replace(old, new)


def projected_files(profile, inputs, source_token, package_set_sha, launcher_sha, python_sha):
    require(set(inputs) == {AUTHORITY, FIXTURE, ENVIRONMENT}, "unexpected projection input")
    require(re.fullmatch(r"[a-f0-9]{40}", source_token), "invalid synthetic source token")
    require(re.fullmatch(r"[a-f0-9]{64}", package_set_sha), "invalid measured package-set digest")
    require(all(re.fullmatch(r"[a-f0-9]{64}", value) for value in (launcher_sha, python_sha)),
            "invalid launcher identity")
    review = profile["review"]
    prior, normative = review["priorNormativeSha256"], review["normativeSha256"]
    prior_auth, authority = review["priorAuthoritySha256"], review["prospectiveAuthoritySha256"]
    updated = dict(inputs)
    updated[AUTHORITY] = substitute(
        substitute(updated[AUTHORITY], prior, normative, 2), prior_auth, authority)
    fixture = substitute(substitute(updated[FIXTURE], prior, normative), prior_auth, authority)
    fixture = substitute(fixture, "runtime-lock-1.19.1.json", Path(PROFILE).name)
    fixture = substitute(fixture, "1.19.1", "1.19.2", 6)
    fixture = substitute(
        fixture,
        '        using JsonDocument runtimeLock = JsonDocument.Parse(await File.ReadAllBytesAsync(Path.Combine(root, "deploy", "dapr", "qualification", "' + Path(PROFILE).name + '"), token));',
        '        byte[] profileBytes = await File.ReadAllBytesAsync(Path.Combine(root, "deploy", "dapr", "qualification", "' + Path(PROFILE).name + '"), token);\n'
        '        if (Convert.ToHexStringLower(SHA256.HashData(profileBytes)) != "' + PROFILE_SHA256 + '")\n'
        '        { throw new InvalidOperationException("The isolated profile does not match its reviewed digest."); }\n'
        '        using JsonDocument runtimeLock = JsonDocument.Parse(profileBytes);\n'
        '        string? receiptDigest = Environment.GetEnvironmentVariable("HEXALITH_PP_1192_ADMISSION_SHA256");\n'
        '        string receiptPath = Path.Combine(root, "' + ADMISSION + '");\n'
        '        if (receiptDigest is not { Length: 64 } || !File.Exists(receiptPath))\n'
        '        { throw new InvalidOperationException("' + REFUSAL + '"); }\n'
        '        byte[] receiptBytes = await File.ReadAllBytesAsync(receiptPath, token);\n'
        '        if (Convert.ToHexStringLower(SHA256.HashData(receiptBytes)) != receiptDigest)\n'
        '        { throw new InvalidOperationException("' + REFUSAL + '"); }\n'
        '        using JsonDocument admission = JsonDocument.Parse(receiptBytes);\n'
        '        string parentLine = (await File.ReadAllLinesAsync("/proc/self/status", token)).Single(line => line.StartsWith("PPid:", StringComparison.Ordinal));\n'
        '        if (!int.TryParse(parentLine.AsSpan(5).Trim(), CultureInfo.InvariantCulture, out int parentId) || parentId <= 1\n'
        '            || parentId != admission.RootElement.GetProperty("launcherPid").GetInt32())\n'
        '        { throw new InvalidOperationException("' + REFUSAL + '"); }\n'
        '        string parent = Path.Combine("/proc", parentId.ToString(CultureInfo.InvariantCulture));\n'
        '        string[] launcher = (await File.ReadAllTextAsync(Path.Combine(parent, "cmdline"), token)).Split(\'\\0\', StringSplitOptions.RemoveEmptyEntries);\n'
        '        if (launcher.Length != 16 || launcher[1] != "-I" || launcher[2] != "-S" || launcher[3] != "-B"\n'
        '            || !Path.IsPathFullyQualified(launcher[4]) || launcher[5] != "execute"\n'
        '            || launcher[6] != "--approval" || launcher[8] != "--expected-approval-sha256"\n'
        '            || launcher[10] != "--manifest" || launcher[12] != "--bundle" || launcher[14] != "--evidence"\n'
        '            || !admission.RootElement.GetProperty("launcherArgv").EnumerateArray().Select(arg => arg.GetString()).SequenceEqual(launcher))\n'
        '        { throw new InvalidOperationException("' + REFUSAL + '"); }\n'
        '        await using FileStream launcherScript = File.OpenRead(launcher[4]);\n'
        '        await using FileStream launcherPython = File.OpenRead(Path.Combine(parent, "exe"));\n'
        '        if (Convert.ToHexStringLower(await SHA256.HashDataAsync(launcherScript, token)) != "' + launcher_sha + '"\n'
        '            || Convert.ToHexStringLower(await SHA256.HashDataAsync(launcherPython, token)) != "' + python_sha + '")\n'
        '        { throw new InvalidOperationException("' + REFUSAL + '"); }\n'
        '        string assemblyPath = typeof(KubernetesCryptoFixture).Assembly.Location;\n'
        '        await using FileStream assembly = File.OpenRead(assemblyPath);\n'
        '        string worker = admission.RootElement.GetProperty("workerRoot").GetString() ?? "";\n'
        '        if (!OperatingSystem.IsLinux() || !Path.IsPathFullyQualified(worker) || !Directory.Exists(worker)\n'
        '            || File.GetUnixFileMode(worker) != (UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute)\n'
        '            || admission.RootElement.GetProperty("testAssemblySha256").GetString() != Convert.ToHexStringLower(await SHA256.HashDataAsync(assembly, token))\n'
        '            || admission.RootElement.GetProperty("profileSha256").GetString() != "' + PROFILE_SHA256 + '"\n'
        '            || Environment.GetEnvironmentVariable("DOCKER_HOST") != "unix://" + Path.Combine(worker, "docker.sock")\n'
        '            || Environment.GetEnvironmentVariable("DOCKER_CONTEXT") is not null || Environment.GetEnvironmentVariable("KUBECONFIG") is not null)\n'
        '        { throw new InvalidOperationException("' + REFUSAL + '"); }',
    )
    fixture = substitute(
        fixture, '        JsonElement runtime = runtimeLock.RootElement.GetProperty("runtime");',
        '        return runtimeLock.RootElement.GetProperty("runtime").Clone();\n'
        '    }\n\n'
        '    private async ValueTask VerifyToolsAsync(JsonElement runtime, CancellationToken token)\n'
        '    {',
    )
    fixture = substitute(fixture, "    private async ValueTask VerifyToolsAsync(CancellationToken token)",
                         "    private static async ValueTask<JsonElement> VerifyAdmissionAsync(CancellationToken token)")
    fixture = substitute(fixture, "            await VerifyToolsAsync(token);",
                         "            await VerifyToolsAsync(runtime, token);")
    fixture = substitute(fixture, "            if (!_listening)",
                         "            JsonElement runtime = await VerifyAdmissionAsync(token);\n            if (!_listening)")
    fixture = substitute(
        fixture, '            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".dapr", "bin", "daprd");',
        '            : throw new InvalidOperationException("' + REFUSAL + '");',
    )
    # The profile check must precede every process and allocation. Keep the existing tool,
    # owned-kind and loopback checks past that gate intact for future review.
    updated[FIXTURE] = fixture
    identity = f'new("{source_token}", "{package_set_sha}", WrappedDekV2.ClosedBackendId'
    updated[ENVIRONMENT] = substitute(
        substitute(updated[ENVIRONMENT], prior, normative), "new(new('b', 40), new('c', 64), WrappedDekV2.ClosedBackendId", identity)
    return updated


def source_identity(profile, inputs, overlay, source_snapshot, builds_snapshot, launcher_sha, python_sha):
    template = projected_files(profile, inputs, "0" * 40, "0" * 64, launcher_sha, python_sha)
    ingredients = {
        "eventStoreBaseCommit": profile["source"]["eventStoreCommit"],
        "buildsGitlink": profile["source"]["buildsGitlink"],
        "eventStoreSourceSnapshotSha256": source_snapshot,
        "buildsSourceSnapshotSha256": builds_snapshot,
        "additiveFiles": {path: sha256(content) for path, content in overlay.items()},
        "projectedPreimages": {path: sha256(content) for path, content in inputs.items()},
        "projectionTemplate": {path: sha256(content) for path, content in template.items()},
    }
    digest = sha256(SOURCE_TOKEN_DOMAIN + canonical(ingredients))
    return {"sourceToken": digest[:40], "sha256": digest, "ingredients": ingredients,
            "algorithm": "first 40 hex of SHA-256(domain with NUL + canonical ingredients); not a Git revision",
            "domain": SOURCE_TOKEN_DOMAIN[:-1].decode(),
            "templateSlots": "40 zeroes for source token and 64 zeroes for the separate package-set hash"}


def private_parent():
    names = [os.environ.get(name) for name in ("TMPDIR", "TMP", "TEMP")]
    require(names[0] and names.count(names[0]) == 3, "use run-with-temp for the disposable build")
    parent = Path(names[0])
    info = parent.stat(follow_symlinks=False)
    require(parent.is_absolute() and parent.resolve(strict=True) == parent
            and stat.S_ISDIR(info.st_mode) and info.st_uid == os.geteuid()
            and stat.S_IMODE(info.st_mode) == 0o700 and not parent.is_relative_to(ROOT),
            "scratch must be a private, owned, nonlinked directory outside the checkout")
    return parent


def seed_http_cache(source, target):
    require(source.name.endswith("$ps:_api.nuget.org_v3_index.json"), "expected the official NuGet HTTP cache directory")
    pinned = {}
    for name in AUDIT_FILES:
        old = checked_regular(source / name)
        new = target / source.name / name
        write_once(new, old.read_bytes())
        os.utime(new, ns=(old.stat().st_atime_ns, old.stat().st_mtime_ns))
        pinned[name] = file_digest(new)
    return pinned


def command_live_free(argv, cwd, env, log, *, capture=False):
    if capture:
        return subprocess.check_output(argv, cwd=cwd, env=env, stderr=subprocess.STDOUT).decode().strip()
    print(f"Running {argv[1]} in the candidate projection", flush=True)
    with log.open("ab") as stream:
        stream.write(canonical({"argv": [str(part) for part in argv]}))
        stream.flush()
        subprocess.run(argv, cwd=cwd, env=env, stdout=stream, stderr=subprocess.STDOUT, check=True)


def validate_asset_pins(doc, project, tree, settings):
    p = doc["project"]["restore"]
    require(Path(p["projectPath"]) == tree / project and p["sources"] == {SOURCE: {}}
            and p["configFilePaths"] == [str(tree / "nuget.config")],
            "restore resolved a foreign project or package configuration")
    require(p["restoreAuditProperties"] == {"enableAudit": "true", "auditLevel": "low", "auditMode": "all"}
            and p["warningProperties"]["allWarningsAsErrors"] is True, "restore suppressed normal package audit or warnings")
    references = p["frameworks"][settings["framework"]]["projectReferences"]
    for entry in references.values():
        reference = Path(entry["projectPath"])
        require(reference.is_relative_to(tree) and reference.relative_to(tree).as_posix() in settings["projects"],
                "package-mode graph contains an unapproved project reference")
    require(set(doc["targets"]) == {settings["framework"]}, "unexpected restored target framework")
    require(not any(log.get("code") in {"NU1900", "NU1905"} for log in doc.get("logs", [])),
            "NuGet could not audit a source")


def inventory_dependencies(tree, profile, allowed_folders, *, snapshot=None):
    settings = profile["build"]
    archive_inventory, graphs, seen = {}, {}, {}
    for project in settings["projects"]:
        asset = tree / Path(project).parent / "obj/project.assets.json"
        doc = json.loads(checked_regular(asset).read_bytes())
        validate_asset_pins(doc, project, tree, settings)
        folders = [Path(name) for name in doc["packageFolders"]]
        require(set(folders) == set(allowed_folders),
                "restore consulted an unapproved package folder")
        libraries = doc["libraries"]
        projects = set(settings["projects"]) - {project}
        for name, entry in libraries.items():
            if entry["type"] == "project":
                ref = (tree / Path(project).parent / entry["msbuildProject"]).resolve()
                require(ref.is_relative_to(tree) and ref.relative_to(tree).as_posix() in projects,
                        "restored graph references a foreign source project")
                continue
            require(entry["type"] == "package" and entry["path"] == name.lower(), "unknown package identity")
            folder = relative(entry["path"])
            resolved = [base / folder for base in folders if (base / folder / ".nupkg.metadata").exists()]
            require(len(resolved) == 1, f"package not uniquely resolved: {name}")
            root = resolved[0]
            filename = ".".join(folder.parts) + ".nupkg"
            nupkg = checked_regular(root / filename)
            cache_hash = checked_regular(root / (filename + ".sha512")).read_text().strip()
            meta = json.loads(checked_regular(root / ".nupkg.metadata").read_bytes())
            with nupkg.open("rb") as stream:
                raw_sha512 = base64.b64encode(hashlib.file_digest(stream, "sha512").digest()).decode()
            content_hash = meta["contentHash"]
            require(meta["source"] == SOURCE and content_hash == entry["sha512"]
                    and cache_hash in {raw_sha512, content_hash},
                    f"archive source or NuGet content hash mismatch: {name}")
            listed = [path for path in entry["files"] if path not in {".nupkg.metadata", filename + ".sha512"}]
            asset_key = (nupkg, tuple(listed))
            if asset_key not in seen:
                # The compiler consumes extracted assets, not the archive itself.
                # Verify both, including package build logic, analyzers and native files.
                with zipfile.ZipFile(nupkg) as archive:
                    members = {member.casefold(): member for member in archive.namelist()}
                    require(len(members) == len(archive.namelist()), f"ambiguous package archive paths: {name}")
                    file_hashes = {}
                    for asset in listed:
                        expected = sha256(archive.read(members[asset.casefold()]))
                        require(file_digest(checked_regular(root / relative(asset))) == expected,
                                f"extracted asset differs from the package archive: {name}/{asset}")
                        file_hashes[asset] = expected
                seen[asset_key] = sha256(canonical(file_hashes))
                if snapshot is not None:
                    for asset in (filename, filename + ".sha512", ".nupkg.metadata", *listed):
                        rel = relative(asset)
                        target = snapshot / folder / rel
                        origin = checked_regular(root / rel)
                        target.parent.mkdir(parents=True, exist_ok=True)
                        if not target.exists():
                            shutil.copyfile(origin, target)
            archived = {"archiveSha256": file_digest(nupkg), "archiveSha512Base64": raw_sha512,
                        "nugetContentSha512": content_hash, "cacheSha512Base64": cache_hash, "source": SOURCE,
                        "extractedAssetsSha256": seen[asset_key]}
            require(archive_inventory.get(name, archived) == archived, f"project package identities disagree: {name}")
            archive_inventory[name] = archived
        graphs[project] = {"targets": doc["targets"], "libraries": sorted(libraries),
                           "directDependencies": doc["projectFileDependencyGroups"]}
    for name, pin in settings["packages"].items():
        identity = f"{name}/{pin['version']}"
        resolved = archive_inventory.get(identity, {})
        require(resolved.get("archiveSha256") == pin["archiveSha256"]
                and resolved.get("nugetContentSha512") == pin["retainedCanonicalNuGetContentSha512"]
                and {entry for entry in archive_inventory if entry.lower().startswith(name.lower() + "/")} == {identity},
                f"resolved package differs from the reviewed SDK: {name}")
        require(identity in graphs[settings["project"]]["libraries"], f"test assembly does not resolve {name}")
    return {"archives": archive_inventory, "projects": graphs}


def artifact_inventory(tree, profile):
    artifacts = {}
    for project in profile["build"]["projects"]:
        framework = profile["build"]["framework"]
        output = tree / Path(project).parent / "bin/Release" / framework
        main = output / (Path(project).stem + ".dll")
        checked_regular(main)
        for path in sorted(output.rglob("*")):
            if path.is_file():
                artifacts[path.relative_to(tree).as_posix()] = {
                    "sha256": file_digest(checked_regular(path)), "bytes": path.stat().st_size,
                }
    return artifacts


def tree_file_inventory(directory):
    require(directory.is_dir() and directory.resolve(strict=True) == directory, "runtime directory is missing or linked")
    files = {}
    for path in sorted(directory.rglob("*")):
        require(not path.is_symlink() and (path.is_dir() or path.is_file()), "runtime contains a link or special file")
        if path.is_file():
            files[path.relative_to(directory).as_posix()] = file_digest(checked_regular(path))
    require(files, "runtime directory is empty")
    return files


def runtime_inventory(sdk, framework_version, hostfxr_version=None):
    root = sdk.parent
    require(re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+", framework_version), "unexpected test runtime version")
    fxr = root / "host/fxr"
    if hostfxr_version is None:
        versions = [path.name for path in fxr.iterdir() if path.is_dir()]
        require(versions and all(re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+", version) for version in versions),
                "ambiguous installed hostfxr versions")
        hostfxr_version = max(versions, key=lambda version: tuple(map(int, version.split("."))))
    require(re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+", hostfxr_version), "unexpected hostfxr version")
    return {
        "hostfxr": {"version": hostfxr_version, "files": tree_file_inventory(fxr / hostfxr_version)},
        "Microsoft.NETCore.App": {"version": framework_version,
                                  "files": tree_file_inventory(root / "shared/Microsoft.NETCore.App" / framework_version)},
    }


def stage_runtime(sdk, pinned, temp, host_sha):
    framework, fxr = pinned["Microsoft.NETCore.App"]["version"], pinned["hostfxr"]["version"]
    require(runtime_inventory(sdk, framework, fxr) == pinned, "worker .NET runtime does not match the candidate")
    dest = temp / "dotnet"
    for path in (Path("host/fxr") / fxr, Path("shared/Microsoft.NETCore.App") / framework):
        shutil.copytree(sdk.parent / path, dest / path, symlinks=True)
    target = dest / "dotnet"
    shutil.copyfile(sdk, target)
    target.chmod(0o500)
    require(file_digest(target) == host_sha and runtime_inventory(target, framework, fxr) == pinned,
            "worker .NET content changed while staging")
    return target


def test_output(profile):
    settings = profile["build"]
    return Path(settings["project"]).parent / "bin/Release" / settings["framework"]


def test_assembly(profile):
    return (test_output(profile) / (Path(profile["build"]["project"]).stem + ".dll")).as_posix()


def full_case_names(profile):
    execution = profile["execution"]
    return [execution["class"] + "." + method for method in execution["explicitMethods"]]


def write_bundle(tree, profile, artifacts, output):
    prefix = test_output(profile).as_posix() + "/"
    files = {path: artifact for path, artifact in artifacts.items() if path.startswith(prefix)}
    for path in (MARKER, PROFILE):
        bound = checked_regular(tree / path)
        files[path] = {"sha256": file_digest(bound), "bytes": bound.stat().st_size}
    with zipfile.ZipFile(output, "x", compression=zipfile.ZIP_DEFLATED) as bundle:
        for path, entry in sorted(files.items()):
            data = bound_bytes(tree / relative(path), entry["sha256"])
            bundle.writestr(path, data, compress_type=zipfile.ZIP_DEFLATED)
    return {"sha256": file_digest(output), "files": files}


def additive_patch(overlay):
    patch = []
    for path, data in sorted(overlay.items()):
        patch.append(f"diff --git a/{path} b/{path}\nnew file mode 100644\n")
        patch.extend(difflib.unified_diff([], data.decode().splitlines(keepends=True),
                                          fromfile="/dev/null", tofile="b/" + path))
    return "".join(patch).encode()


def prepare(root, profile, args, parent, evidence):
    with tempfile.TemporaryDirectory(prefix="payload-crypto-1192-", dir=parent) as scratch:
        temp = Path(scratch)
        env = child_env(temp)
        bind_review(profile, args.review_inputs)
        builds = verify_source(root, profile, env)
        tree = temp / "projection"
        source = profile["source"]
        paths = {".editorconfig", ".gitattributes", "README.md", "LICENSE",
                 MARKER, "buildTransitive", "tests/Directory.Build.props",
                 "src/Hexalith.EventStore.Contracts", "src/Hexalith.EventStore.PayloadProtection",
                 "tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests",
                 profile["runtime"]["lock"]["path"], profile["runtime"]["goMod"]["path"],
                 profile["runtime"]["archive"]["checksumPath"],
                 *source["amendment"], *source["unchangedInputs"]}
        # Do not request entries both as a directory and an explicit descendant.
        paths = sorted(path for path in paths if not any(path.startswith(other + "/") for other in paths))
        source_archive = extract_snapshot(root, source["eventStoreCommit"], tree, env, paths)
        builds_archive = extract_snapshot(builds, source["buildsGitlink"], tree / BUILDS, env)
        verify_snapshot(tree, profile)
        overlay = {path: checked_regular(root / path).read_bytes() for path in (SCRIPT, PROFILE, TESTS)}
        require(sha256(overlay[PROFILE]) == PROFILE_SHA256, "overlay profile changed after admission")
        for path, content in overlay.items():
            write_once(tree / path, content)
        patch_file = evidence / "candidate-source.patch"
        write_once(patch_file, additive_patch(overlay))
        inputs = {path: bound_bytes(tree / path, digest) for path, digest in source["projectedFiles"].items()}

        sdk = checked_regular(args.dotnet)
        settings = profile["build"]
        env = child_env(temp, sdk)
        discovery = temp / "nuget-discovery"
        cache = temp / "nuget-snapshot"
        http_cache = temp / "nuget-http"
        seed_http_cache(args.audit_cache, http_cache)
        env.update({"NUGET_PACKAGES": str(discovery), "NUGET_HTTP_CACHE_PATH": str(http_cache)})
        version = command_live_free([sdk, "--version"], tree, env, None, capture=True)
        require(version == settings["sdkVersion"], "the installed SDK is not the bound SDK")
        build_log = evidence / "compile.log"
        props = ["-m:1", "-warnaserror", "-p:Configuration=Release", "-p:UseHexalithProjectReferences=false",
                 "-p:UseNuGetDeps=true", "-p:UseSharedCompilation=false",
                 "-p:NuGetAudit=true", "-p:NuGetAuditMode=all", "-p:NuGetAuditLevel=low"]
        restore = [sdk, "restore", settings["project"], "--configfile", str(tree / "nuget.config"), *props]
        command_live_free([*restore, f"-p:RestoreFallbackFolders={args.package_cache}"], tree, env, build_log)
        packages = inventory_dependencies(tree, profile, (args.package_cache, discovery), snapshot=cache)
        for project in settings["projects"]:
            shutil.rmtree(tree / Path(project).parent / "obj")
        env["NUGET_PACKAGES"] = str(cache)
        private_restore = ["-p:RestoreFallbackFolders=", f"-p:RestorePackagesPath={cache}"]
        command_live_free([*restore, *private_restore], tree, env, build_log)
        require(inventory_dependencies(tree, profile, (cache,)) == packages,
                "audited restore against the private package snapshot changed the dependency closure")
        audit_inputs = {name: file_digest(checked_regular(http_cache / args.audit_cache.name / name))
                        for name in AUDIT_FILES}
        package_set_sha = sha256(canonical(packages))
        launcher_sha, python_sha = sha256(overlay[SCRIPT]), file_digest(Path("/proc/self/exe"))
        identity = source_identity(profile, inputs, overlay, source_archive, builds_archive, launcher_sha, python_sha)
        projected = projected_files(profile, inputs, identity["sourceToken"], package_set_sha, launcher_sha, python_sha)
        patch = []
        for path, content in sorted(projected.items()):
            checked_regular(tree / path).write_bytes(content)
            patch.extend(difflib.unified_diff(inputs[path].decode().splitlines(keepends=True),
                                               content.decode().splitlines(keepends=True),
                                               fromfile="a/" + path, tofile="b/" + path))
        patch_bytes = "".join(patch).encode()
        write_once(evidence / "projection.diff", patch_bytes)

        build = [sdk, "build", settings["project"], "--no-restore", *private_restore, *props]
        command_live_free(build, tree, env, build_log)
        require(inventory_dependencies(tree, profile, (cache,)) == packages,
                "restored dependency inventory changed during the compile")
        for path, content in projected.items():
            bound_bytes(tree / path, sha256(content))
        artifacts = artifact_inventory(tree, profile)
        test_dir = test_output(profile)
        runtime_config = json.loads(checked_regular((tree / test_assembly(profile)).with_suffix(".runtimeconfig.json")).read_bytes())
        options = runtime_config["runtimeOptions"]
        require(options["tfm"] == settings["framework"] and "frameworks" not in options
                and options["framework"]["name"] == "Microsoft.NETCore.App", "unexpected test runtime framework")
        dotnet_runtime = runtime_inventory(sdk, options["framework"]["version"])
        for name in settings["packages"]:
            require((test_dir / (name + ".dll")).as_posix() in artifacts, f"built output is missing {name}")
        tracked = {path: {"beforeSha256": sha256(inputs[path]), "afterSha256": sha256(content)}
                   for path, content in projected.items()}
        overlay_inventory = {
            "eventStoreSourceSnapshotSha256": source_archive, "buildsSourceSnapshotSha256": builds_archive,
            "additiveFiles": {path: sha256(content) for path, content in overlay.items()},
            "additivePatchSha256": file_digest(patch_file),
            "projectedFiles": tracked, "projectionPatchSha256": sha256(patch_bytes),
        }
        bundle = write_bundle(tree, profile, artifacts, evidence / "test-artifacts.zip")
        manifest = {
            "schema": "hexalith.eventstore.payload-crypto-build.v1",
            "status": "compiled-only-not-authorized-for-execution",
            "executionAuthorized": False,
            "qualificationResult": None, "profileSha256": PROFILE_SHA256,
            "profile": profile,
            "sourceOverlay": overlay_inventory, "sourceOverlaySha256": sha256(canonical(overlay_inventory)),
            "syntheticLease": {"sourceSha": identity["sourceToken"], "sourceIdentity": identity,
                               "sourceShaRole": "domain-separated synthetic source token in the legacy 40-hex sourceSha field; not a Git revision",
                               "packageSetSha256": package_set_sha,
                               "authoritySha256": profile["review"]["prospectiveAuthoritySha256"]},
            "sdk": {"version": version, "hostSha256": file_digest(sdk),
                    "msbuildSha256": file_digest(sdk.parent / "sdk" / version / "MSBuild.dll"),
                    "csharpCompilerSha256": file_digest(sdk.parent / "sdk" / version / "Roslyn/bincore/csc.dll")},
            "dotnetTestRuntime": dotnet_runtime,
            "compile": {"configuration": "Release", "maxCpuCount": 1, "externalDependencyMode": "NuGet",
                        "packageInputs": "private scratch snapshot, re-restored and inventoried before compile",
                        "nugetAudit": {"mode": "all", "level": "low", "cachedInputs": audit_inputs},
                        "os": platform.system(), "machine": platform.machine()},
            "resolvedDependencies": packages,
            "testBundle": bundle,
            "futureExecution": {"testAssembly": test_assembly(profile), "cases": full_case_names(profile),
                                "casesSha256": sha256(canonical(full_case_names(profile))),
                                "authorizationSchema": APPROVAL_SCHEMA,
                                "approvalBoundary": APPROVAL_BOUNDARY,
                                "requiredWorkerFailureDisposition": FAILURE_DISPOSITION,
                                "launcher": {"scriptSha256": launcher_sha, "pythonExecutableSha256": python_sha,
                                             "pythonFlags": PYTHON_FLAGS, "orderedOptions": EXECUTE_OPTIONS},
                                "workerRequirements": "private non-root Linux amd64 worker; dedicated empty rootless dockerd, explicit private Unix socket/data root, verified local tools and preloaded exact images",
                                "requiredPersistedProof": profile["execution"]["requiredPersistedProof"],
                                "requiredCleanup": profile["execution"]["requiredCleanup"]},
            "artifactOutputs": artifacts,
            "compileLogSha256": file_digest(build_log),
        }
        verify_source(root, profile, child_env(temp))
        write_once(evidence / "build-manifest.json", canonical(manifest))
        outputs = ("build-manifest.json", "candidate-source.patch", "compile.log", "projection.diff", "test-artifacts.zip")
        write_once(evidence / "SHA256SUMS", "".join(f"{file_digest(evidence / name)}  {name}\n" for name in outputs).encode())
        print(f"Build-only manifest SHA-256: {file_digest(evidence / 'build-manifest.json')}", flush=True)


def parse_receipt(path, expected_digest, manifest_path, bundle_path, profile, now):
    require(re.fullmatch(r"[a-f0-9]{64}", expected_digest), APPROVAL_BOUNDARY)
    owner = checked_regular(path).stat()
    require(owner.st_uid == os.geteuid() and stat.S_IMODE(owner.st_mode) == 0o600, REFUSAL)
    receipt = json.loads(bound_bytes(path, expected_digest))
    require(set(receipt) == {"schema", "decision", "profileSha256", "buildManifestSha256", "bundleSha256",
                            "sourceOverlaySha256", "testAssemblySha256", "casesSha256",
                            "validFromUtc", "validUntilUtc", "worker", "decisionReference", "workerFailureDisposition"}
            and receipt["schema"] == APPROVAL_SCHEMA
            and receipt["decision"] == "approved-isolated-synthetic-execution"
            and isinstance(receipt["decisionReference"], str) and receipt["decisionReference"].strip()
            and receipt["workerFailureDisposition"] == FAILURE_DISPOSITION
            and receipt["profileSha256"] == PROFILE_SHA256, REFUSAL)
    window = [dt.datetime.strptime(receipt[key], "%Y-%m-%dT%H:%M:%SZ").replace(tzinfo=dt.timezone.utc)
              for key in ("validFromUtc", "validUntilUtc")]
    require(window[0] <= now < window[1], "execution authorization is not current")
    manifest = json.loads(bound_bytes(manifest_path, receipt["buildManifestSha256"]))
    bundle = manifest["testBundle"]
    cases = full_case_names(profile)
    assembly = test_assembly(profile)
    require(manifest["status"] == "compiled-only-not-authorized-for-execution"
            and manifest["executionAuthorized"] is False and manifest["qualificationResult"] is None
            and manifest["profile"] == profile and manifest["profileSha256"] == PROFILE_SHA256
            and sha256(canonical(manifest["sourceOverlay"])) == manifest["sourceOverlaySha256"] == receipt["sourceOverlaySha256"]
            and manifest["sourceOverlay"]["additiveFiles"][SCRIPT] == file_digest(ROOT / SCRIPT)
            and bundle["files"][assembly]["sha256"] == receipt["testAssemblySha256"]
            and manifest["futureExecution"]["cases"] == cases and receipt["casesSha256"] == sha256(canonical(cases))
            and file_digest(checked_regular(bundle_path)) == bundle["sha256"] == receipt["bundleSha256"], REFUSAL)
    return receipt, manifest


def extract_bundle(path, bundle, tree, profile):
    files = bundle["files"]
    prefix = test_output(profile).as_posix() + "/"
    require({MARKER, PROFILE, test_assembly(profile)} <= set(files)
            and all(name in {MARKER, PROFILE} or name.startswith(prefix) for name in files),
            "bundle contains an input outside the test runtime and root markers")
    with zipfile.ZipFile(path) as archive:
        require(sorted(archive.namelist()) == sorted(files), "bundle file inventory mismatch")
        for name, metadata in files.items():
            path = relative(name)
            entry = archive.getinfo(name)
            require(entry.file_size == metadata["bytes"], "bundle member size mismatch")
            data = archive.read(entry)
            require(sha256(data) == metadata["sha256"], "bundle member hash mismatch")
            write_once(tree / path, data)
    load_profile(tree)


def owned_worker(receipt, parent, profile, manifest):
    config = receipt["worker"]
    require(set(config) == {"root", "uid", "machineIdSha256", "dockerClientSha256", "dockerdSha256"},
            "missing or unknown dedicated worker identity")
    root = Path(config["root"])
    info = root.stat(follow_symlinks=False)
    require(root.is_absolute() and root.resolve(strict=True) == root
            and stat.S_ISDIR(info.st_mode) and stat.S_IMODE(info.st_mode) == 0o700
            and 0 != os.geteuid() == config["uid"] == info.st_uid
            and not root.is_relative_to(ROOT) and not root.is_relative_to(parent)
            and file_digest(Path("/etc/machine-id")) == config["machineIdSha256"],
            "worker is not the separately authorized private local worker")
    tools = {name: root / "tools" / name for name in ("daprd", "kind", "docker")}
    tools["dotnet"] = root / "dotnet" / "dotnet"
    expected = {"daprd": profile["runtime"]["binarySha256"], "kind": profile["execution"]["kindBinarySha256"],
                "docker": config["dockerClientSha256"], "dotnet": manifest["sdk"]["hostSha256"]}
    for name, path in tools.items():
        require(file_digest(checked_regular(path)) == expected[name] and os.access(path, os.X_OK),
                f"worker {name} is not the verified local executable")
    return root, tools, expected


@contextmanager
def exclusive_worker(worker):
    path = worker / ".payload-crypto-1192.lock"
    fd = os.open(path, os.O_CREAT | os.O_RDWR | os.O_NOFOLLOW | os.O_NONBLOCK, 0o600)
    try:
        info = os.fstat(fd)
        require(stat.S_ISREG(info.st_mode) and info.st_uid == os.geteuid()
                and stat.S_IMODE(info.st_mode) == 0o600 and info.st_nlink == 1,
                "worker lock is not private, owned and nonlinked")
        try:
            fcntl.flock(fd, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except BlockingIOError as error:
            raise Refusal("the dedicated worker already has an active launcher") from error
        current = path.stat(follow_symlinks=False)
        require((info.st_dev, info.st_ino) == (current.st_dev, current.st_ino),
                "dedicated worker lock changed")
        yield
    finally:
        os.close(fd)


def owned_daemon(worker, config):
    listener = worker / "docker.sock"
    info = listener.stat(follow_symlinks=False)
    data = worker / "docker-data"
    require(stat.S_ISSOCK(info.st_mode) and info.st_uid == os.geteuid()
            and not info.st_mode & (stat.S_IWGRP | stat.S_IWOTH)
            and data.is_dir() and data.resolve(strict=True) == data
            and data.stat().st_uid == os.geteuid()
            and stat.S_IMODE(data.stat().st_mode) == 0o700,
            "refusing a shared, linked or nonlocal Docker endpoint")
    with socket.socket(socket.AF_UNIX, socket.SOCK_STREAM) as local:
        local.settimeout(3)
        local.connect(str(listener))
        pid, uid, _ = struct.unpack("3i", local.getsockopt(socket.SOL_SOCKET, socket.SO_PEERCRED, struct.calcsize("3i")))
        proc = Path("/proc") / str(pid)
        command = (proc / "cmdline").read_bytes().split(b"\0")
        expected_host = f"--host=unix://{listener}".encode()
        require(pid > 0 and uid == os.geteuid()
                and file_digest(proc / "exe") == config["dockerdSha256"]
                and (proc / "exe").resolve(strict=True).name == "dockerd"
                and [part for part in command if part.startswith((b"--host", b"-H"))] == [expected_host]
                and [part for part in command if part.startswith(b"--data-root")] == [f"--data-root={data}".encode()],
                "local socket peer is not the authorized dedicated dockerd")
    return "unix://" + str(listener), (info.st_dev, info.st_ino, pid)


def verify_trx(path, profile):
    data = checked_regular(path).read_bytes()
    root = ET.fromstring(data)
    expected = set(full_case_names(profile))
    definitions = root.findall("./{*}TestDefinitions/{*}UnitTest")
    declared = {}
    for case in definitions:
        method = case.find("./{*}TestMethod")
        require(method is not None, "missing test method in TRX")
        identity = method.attrib["className"].split(",", 1)[0] + "." + method.attrib["name"]
        require(case.attrib["id"] not in declared and identity in expected, "foreign or duplicate test definition")
        declared[case.attrib["id"]] = identity
    results = root.findall("./{*}Results/{*}UnitTestResult")
    require(len(definitions) == len(results) == 15
            and all(result.attrib["outcome"] == "Passed" for result in results)
            and {declared.get(result.attrib["testId"]) for result in results} == expected,
            "not all 15 exact cases passed with zero skips, missing or surplus results")
    counters = root.find("./{*}ResultSummary/{*}Counters")
    require(counters is not None and all(counters.attrib.get(field) == "15" for field in ("total", "executed", "passed"))
            and all(int(value) == 0 for key, value in counters.attrib.items() if key not in {"total", "executed", "passed"}),
            "TRX summary does not match the exact passed cases")
    return data


def test_command(sdk, tree, profile, results, framework_version):
    return [sdk, "exec", "--fx-version", framework_version, tree / test_assembly(profile),
            *[value for case in full_case_names(profile) for value in ("--filter-method", case)],
            "--explicit", "only", "--minimum-expected-tests", "15", "--fail-skips", "on",
            "--results-directory", results, "--report-xunit-trx", "--report-xunit-trx-filename", "crypto.trx"]


def process_group_exists(pid):
    try:
        os.killpg(pid, 0)
    except ProcessLookupError:
        return False
    return True


def stop_lane_process(process):
    for sig, grace in ((signal.SIGTERM, 10), (signal.SIGKILL, 5)):
        if not process_group_exists(process.pid):
            return
        try:
            os.killpg(process.pid, sig)
        except ProcessLookupError:
            return
        deadline = time.monotonic() + grace
        while time.monotonic() < deadline:
            process.poll()
            if not process_group_exists(process.pid):
                return
            time.sleep(0.1)


def run_qualification(command, tree, env, log):
    with log.open("xb") as stream:
        process = subprocess.Popen(command, cwd=tree, env=env, stdin=subprocess.DEVNULL, stdout=stream,
                                   stderr=subprocess.STDOUT, start_new_session=True)
        try:
            status = process.wait(timeout=35 * 60)
        except (subprocess.TimeoutExpired, KeyboardInterrupt) as error:
            stop_lane_process(process)
            raise Refusal("qualification interrupted or timed out; owned leftovers are unconfirmed; discard the dedicated worker") from error
        if process_group_exists(process.pid):
            stop_lane_process(process)
            raise Refusal("qualification subprocesses did not stop cleanly; owned leftovers are unconfirmed; discard the dedicated worker")
    require(status == 0, f"qualification failed, restricted output SHA-256={file_digest(log)}")


def launcher_command(args, manifest):
    actual = (Path("/proc/self/cmdline").read_bytes().decode().rstrip("\0")).split("\0")
    values = (args.approval, args.expected_approval_sha256, args.manifest, args.bundle, args.evidence)
    expected = [*PYTHON_FLAGS, str(ROOT / SCRIPT), "execute",
                *[part for option, value in zip(EXECUTE_OPTIONS, values, strict=True) for part in (option, str(value))]]
    pin = manifest["futureExecution"]["launcher"]
    require(actual[1:] == expected and file_digest(Path("/proc/self/exe")) == pin["pythonExecutableSha256"]
            and file_digest(ROOT / SCRIPT) == pin["scriptSha256"],
            "launch with the exact pinned Python and script using -I -S -B and the documented execute option order")
    return actual


def execute_candidate(args, parent, profile, evidence):
    receipt, manifest = parse_receipt(args.approval, args.expected_approval_sha256, args.manifest, args.bundle,
                                      profile, dt.datetime.now(dt.timezone.utc))
    launcher_argv = launcher_command(args, manifest)
    worker, tools, expected = owned_worker(receipt, parent, profile, manifest)
    with exclusive_worker(worker), tempfile.TemporaryDirectory(prefix="payload-crypto-run-", dir=parent) as scratch:
        temp = Path(scratch)
        tree = temp / "projection"
        extract_bundle(args.bundle, manifest["testBundle"], tree, profile)
        dotnet = stage_runtime(tools["dotnet"], manifest["dotnetTestRuntime"], temp, expected["dotnet"])
        env = child_env(temp, dotnet)
        env["DOTNET_ROLL_FORWARD"] = "Disable"
        checked_tools = temp / "verified-tools"
        checked_tools.mkdir(mode=0o700)
        for name in ("daprd", "kind", "docker"):
            path = checked_tools / name
            shutil.copyfile(tools[name], path)
            require(file_digest(path) == expected[name], f"worker {name} changed during staging")
            path.chmod(0o500)
        docker_host, daemon_identity = owned_daemon(worker, receipt["worker"])
        env.update({"DOCKER_HOST": docker_host,
                    "DOCKER_CONFIG": str(temp / "docker-config"), "KIND_EXPERIMENTAL_PROVIDER": "docker",
                    "QUALIFICATION_DAPRD": str(checked_tools / "daprd"), "HEXALITH_PP_KIND": str(checked_tools / "kind"),
                    "PATH": str(checked_tools) + ":" + env["PATH"]})
        Path(env["DOCKER_CONFIG"]).mkdir(mode=0o700)

        def docker(*argv):
            return subprocess.check_output([checked_tools / "docker", *argv], cwd=tree, env=env, stdin=subprocess.DEVNULL,
                                           stderr=subprocess.DEVNULL, timeout=30).decode().strip()

        info = json.loads(docker("info", "--format", "{{json .}}"))
        require(info["DockerRootDir"] == str(worker / "docker-data")
                and "name=rootless" in info["SecurityOptions"] and not docker("ps", "--all", "--quiet"),
                "Docker is not the empty dedicated rootless daemon")
        for image in (profile["execution"]["kindNodeImage"], profile["execution"]["postgresImage"]):
            require(docker("image", "inspect", "--format", "{{.Id}}", image),
                    "the exact synthetic image must already be present on the local daemon")
        admission = canonical({"profileSha256": PROFILE_SHA256, "workerRoot": str(worker),
                               "launcherPid": os.getpid(), "launcherArgv": launcher_argv,
                               "testAssemblySha256": receipt["testAssemblySha256"]})
        write_once(tree / ADMISSION, admission)
        env["HEXALITH_PP_1192_ADMISSION_SHA256"] = sha256(admission)
        results = temp / "results"
        results.mkdir(mode=0o700)
        try:
            version = manifest["dotnetTestRuntime"]["Microsoft.NETCore.App"]["version"]
            run_qualification(test_command(dotnet, tree, profile, results, version), tree, env, temp / "restricted.log")
            trx = verify_trx(results / "crypto.trx", profile)
        except (Exception, KeyboardInterrupt) as error:
            # A failed run cannot certify ownership or cleanup, even if a subsequent list were empty.
            raise Refusal(f"{error}; owned cleanup unconfirmed; discard the dedicated worker under the bound decision") from error
        try:
            require(owned_daemon(worker, receipt["worker"]) == (docker_host, daemon_identity)
                    and not docker("ps", "--all", "--quiet"), "owned cleanup unconfirmed; discard the dedicated worker")
        except (OSError, subprocess.SubprocessError) as error:
            raise Refusal("owned cleanup unconfirmed; discard the dedicated worker") from error
    require(not temp.exists(), "lane scratch cleanup was not confirmed")
    write_once(evidence / "crypto.trx", trx)
    write_once(evidence / "execution-receipt.json", canonical({
        "authorizationSha256": args.expected_approval_sha256, "buildManifestSha256": receipt["buildManifestSha256"],
        "testAssemblySha256": receipt["testAssemblySha256"], "resultsSha256": sha256(trx),
        "casesPassed": full_case_names(profile),
        "persistedProof": profile["execution"]["requiredPersistedProof"],
        "cleanup": {"remainingDedicatedContainers": 0, "testProcessGroupStopped": True, "laneScratchRemoved": True},
    }))


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    build = commands.add_parser("build", help="restore, compile and record hashes without running qualification")
    for name in ("review-inputs", "dotnet", "package-cache", "audit-cache", "evidence"):
        build.add_argument("--" + name, type=Path, required=True)
    execute = commands.add_parser("execute", help="requires separate, exact-subject execution authorization",
                                  description=APPROVAL_BOUNDARY,
                                  usage="python3 -I -S -B /absolute/path/" + SCRIPT
                                        + " execute --approval PATH --expected-approval-sha256 SHA256"
                                          " --manifest PATH --bundle PATH --evidence PATH")
    for name in ("approval", "manifest", "bundle", "evidence"):
        execute.add_argument("--" + name, type=Path)
    execute.add_argument("--expected-approval-sha256", help="digest obtained independently from the authenticated later decision")
    args = parser.parse_args(argv)
    try:
        if args.command == "execute":
            # Missing approval refuses before reading any worker input or starting a process.
            require(all(getattr(args, name) for name in ("approval", "expected_approval_sha256", "manifest", "bundle", "evidence")),
                    REFUSAL)
        require(platform.system() == "Linux" and platform.machine() == "x86_64", "build requires Linux amd64")
        parent = private_parent()
        profile = load_profile()
        evidence = args.evidence.absolute()
        require(evidence.parent.resolve(strict=True) == evidence.parent
                and not evidence.is_relative_to(ROOT) and not evidence.is_relative_to(parent),
                "evidence must be a new directory outside the checkout and disposable workspace")
        evidence.mkdir(mode=0o700)
        if args.command == "build":
            for name in ("review_inputs", "dotnet", "package_cache", "audit_cache"):
                setattr(args, name, getattr(args, name).resolve(strict=True))
            prepare(ROOT, profile, args, parent, evidence)
        else:
            for name in ("approval", "manifest", "bundle", "evidence"):
                setattr(args, name, getattr(args, name).absolute())
            execute_candidate(args, parent, profile, evidence)
        return 0
    except (OSError, ValueError, KeyError, TypeError, ET.ParseError, zipfile.BadZipFile, subprocess.SubprocessError) as error:
        print(f"Refused: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
