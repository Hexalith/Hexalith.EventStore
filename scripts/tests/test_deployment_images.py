"""Comprehensive governance and overlay tests for Story 7.9 immutable production images."""

from __future__ import annotations

from copy import deepcopy
import hashlib
import io
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tarfile
import tempfile
import unittest

import yaml

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT))
sys.path.insert(0, str(ROOT / "references/Hexalith.Builds/Github/lib"))

import deploy.images as images  # noqa: E402
import oci_archive  # noqa: E402


SOURCE_SHA = "1111111111111111111111111111111111111111"
PRIOR_SOURCE_SHA = "2222222222222222222222222222222222222222"
WORKFLOW_REV = "3333333333333333333333333333333333333333"
BUILDS_SHA = "4444444444444444444444444444444444444444"
VERIFIER_SHA = "a" * 64
AUTH_SHA = "b" * 64
CONFIG_DIGEST = "c" * 64
DOWNGRADE_SHA = "d" * 64
CREATED_UTC = "2026-12-31T12:00:00Z"


def _sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def _sha256_digest(data: bytes) -> str:
    return "sha256:" + _sha256_bytes(data)


def _canonical(obj: object) -> bytes:
    return json.dumps(obj, sort_keys=True, separators=(",", ":"), ensure_ascii=True, allow_nan=False).encode("ascii")


def _load_manifest_package_ids() -> list[str]:
    doc = json.loads((ROOT / "tools/release-packages.json").read_text(encoding="utf-8"))
    return [item["id"] for item in doc["packages"]]


def build_synthetic_evidence(
    target_dir: Path,
    *,
    workload_id: str = "eventstore",
    repository: str = "registry.hexalith.com/eventstore",
    version: str = "8.2.0",
    source_sha: str = SOURCE_SHA,
    created: str = CREATED_UTC,
    lifecycle_state: str = "externally_authorized",
    codec_id: str = "hexalith.builds.release-evidence-codec.v1",
    resolved_from_tag: bool = False,
    release_status: str = "passed",
    release_rejected: bool = False,
    include_arm64: bool = True,
    extra_platform: str | None = None,
    override_config_labels: dict[str, dict[str, str]] | None = None,
    override_smoke: dict[str, dict[str, object]] | None = None,
) -> dict:
    """Write a complete raw-byte OCI graph + canonical ReleaseIdentity into target_dir."""
    oci_dir = target_dir / "oci"
    oci_dir.mkdir(parents=True, exist_ok=True)
    pkg_manifest_raw = (ROOT / "tools/release-packages.json").read_bytes()
    pkg_ids = _load_manifest_package_ids()

    platforms = ["linux/amd64"]
    if include_arm64:
        platforms.append("linux/arm64")
    if extra_platform:
        platforms.append(extra_platform)

    index_descriptors: list[dict] = []
    children_meta: dict[str, dict] = {}
    recorded_child_digests: dict[str, str] = {}
    recorded_config_digests: dict[str, str] = {}

    for plat in platforms:
        os_name, arch = plat.split("/", 1)
        labels = {
            "org.opencontainers.image.source": "https://github.com/Hexalith/Hexalith.EventStore",
            "org.opencontainers.image.url": f"https://github.com/Hexalith/Hexalith.EventStore/releases/tag/v{version}",
            "org.opencontainers.image.documentation": f"https://github.com/Hexalith/Hexalith.EventStore/blob/{source_sha}/README.md",
            "org.opencontainers.image.revision": source_sha,
            "org.opencontainers.image.version": version,
            "org.opencontainers.image.created": created,
            "org.opencontainers.artifact.created": created,
        }
        if override_config_labels and plat in override_config_labels:
            labels.update(override_config_labels[plat])

        cfg_doc = {
            "os": os_name,
            "architecture": arch,
            "config": {"Labels": labels, "User": "app", "ExposedPorts": {"8080/tcp": {}}},
            "rootfs": {"type": "layers", "diff_ids": [_sha256_digest(f"layer-{version}-{plat}".encode())]},
        }
        cfg_bytes = _canonical(cfg_doc)
        cfg_digest = _sha256_digest(cfg_bytes)
        cfg_rel = f"oci/config-{os_name}-{arch}.json"
        (target_dir / cfg_rel).write_bytes(cfg_bytes)

        layer_bytes = f"synthetic-layer-{version}-{plat}".encode()
        man_doc = {
            "schemaVersion": 2,
            "mediaType": images.OCI_MANIFEST_MEDIA_TYPE,
            "config": {
                "mediaType": images.OCI_CONFIG_MEDIA_TYPE,
                "digest": cfg_digest,
                "size": len(cfg_bytes),
            },
            "layers": [
                {
                    "mediaType": "application/vnd.oci.image.layer.v1.tar+gzip",
                    "digest": _sha256_digest(layer_bytes),
                    "size": len(layer_bytes),
                }
            ],
        }
        man_bytes = _canonical(man_doc)
        man_digest = _sha256_digest(man_bytes)
        man_rel = f"oci/manifest-{os_name}-{arch}.json"
        (target_dir / man_rel).write_bytes(man_bytes)

        index_descriptors.append({
            "mediaType": images.OCI_MANIFEST_MEDIA_TYPE,
            "digest": man_digest,
            "size": len(man_bytes),
            "platform": {"os": os_name, "architecture": arch},
        })

        smoke = {
            "digest": man_digest,
            "endpoint": "/alive",
            "httpStatus": 200,
            "status": "passed",
            "startedAt": "2026-12-31T12:01:00Z",
            "endedAt": "2026-12-31T12:01:12Z",
        }
        if override_smoke and plat in override_smoke:
            smoke.update(override_smoke[plat])

        children_meta[plat] = {
            "manifest": {
                "digest": man_digest,
                "size": len(man_bytes),
                "mediaType": images.OCI_MANIFEST_MEDIA_TYPE,
                "rawPath": man_rel,
            },
            "config": {
                "digest": cfg_digest,
                "size": len(cfg_bytes),
                "mediaType": images.OCI_CONFIG_MEDIA_TYPE,
                "rawPath": cfg_rel,
            },
            "smoke": smoke,
        }
        recorded_child_digests[plat] = man_digest
        recorded_config_digests[plat] = cfg_digest

    index_doc = {
        "schemaVersion": 2,
        "mediaType": images.OCI_INDEX_MEDIA_TYPE,
        "manifests": index_descriptors,
    }
    index_bytes = _canonical(index_doc)
    index_digest = _sha256_digest(index_bytes)
    index_rel = "oci/index.json"
    (target_dir / index_rel).write_bytes(index_bytes)

    ext_auth = None
    if lifecycle_state != "prepared":
        ext_auth = {
            "id": f"auth-release-{version}",
            "sha256": AUTH_SHA,
            "issuer": "github:release-owner",
            "approvedAt": "2026-12-31T12:05:00Z",
        }

    identity = {
        "schema": "hexalith.eventstore.release-identity.v1",
        "schemaVersion": 1,
        "codec": {
            "id": codec_id,
            "schemaVersion": 1,
            "verifierSha256": VERIFIER_SHA,
        },
        "lifecycle": {
            "state": lifecycle_state,
            "externalAuthorization": ext_auth,
        },
        "release": {
            "repository": "Hexalith/Hexalith.EventStore",
            "version": version,
            "tag": f"v{version}",
            "sourceSha": source_sha,
            "status": release_status,
            "rejected": release_rejected,
        },
        "workflow": {
            "repository": "Hexalith/Hexalith.EventStore",
            "workflowPath": ".github/workflows/release.yml",
            "workflowRevision": WORKFLOW_REV,
            "runId": 52492910452,
            "runAttempt": 1,
            "buildsCommitSha": BUILDS_SHA,
            "authorityStatus": "verified" if lifecycle_state != "prepared" else "prepared-local",
        },
        "packages": {
            "manifestPath": "tools/release-packages.json",
            "manifestSha256": _sha256_bytes(pkg_manifest_raw),
            "items": [
                {
                    "id": pkg_id,
                    "version": version,
                    "sha256": _sha256_bytes(f"{pkg_id}:{version}".encode()),
                }
                for pkg_id in pkg_ids
            ],
        },
        "image": {
            "workloadId": workload_id,
            "repository": repository,
            "resolvedFromTag": resolved_from_tag,
            "index": {
                "digest": index_digest,
                "size": len(index_bytes),
                "mediaType": images.OCI_INDEX_MEDIA_TYPE,
                "rawPath": index_rel,
            },
            "children": children_meta,
        },
    }
    raw_identity = _canonical(identity)
    (target_dir / "release-identity.json").write_bytes(raw_identity)
    return {
        "indexDigest": index_digest,
        "immutableReference": f"{repository}@{index_digest}",
        "childDigests": recorded_child_digests,
        "configDigests": recorded_config_digests,
        "releaseIdentitySha256": _sha256_bytes(raw_identity),
        "identity": identity,
    }


def _write_single_platform_oci_tar(path: Path, *, arch: str, version: str, source_sha: str, created: str) -> None:
    """Create a genuine single-platform OCI archive consumable by Hexalith.Builds oci_archive.combine_archives."""
    layer_bytes = f"tar-layer-{arch}-{version}".encode()
    layer_digest = _sha256_digest(layer_bytes)
    cfg = {
        "os": "linux",
        "architecture": arch,
        "config": {
            "User": "app",
            "Labels": {
                "org.opencontainers.image.source": "https://github.com/Hexalith/Hexalith.EventStore",
                "org.opencontainers.image.url": f"https://github.com/Hexalith/Hexalith.EventStore/releases/tag/v{version}",
                "org.opencontainers.image.documentation": f"https://github.com/Hexalith/Hexalith.EventStore/blob/{source_sha}/README.md",
                "org.opencontainers.image.revision": source_sha,
                "org.opencontainers.image.version": version,
                "org.opencontainers.image.created": created,
                "org.opencontainers.artifact.created": created,
            },
        },
        "rootfs": {"type": "layers", "diff_ids": [layer_digest]},
    }
    cfg_bytes = _canonical(cfg)
    cfg_digest = _sha256_digest(cfg_bytes)
    manifest = {
        "schemaVersion": 2,
        "mediaType": images.OCI_MANIFEST_MEDIA_TYPE,
        "config": {"mediaType": images.OCI_CONFIG_MEDIA_TYPE, "digest": cfg_digest, "size": len(cfg_bytes)},
        "layers": [{"mediaType": "application/vnd.oci.image.layer.v1.tar+gzip", "digest": layer_digest, "size": len(layer_bytes)}],
    }
    man_bytes = _canonical(manifest)
    man_digest = _sha256_digest(man_bytes)
    index_json = _canonical({
        "schemaVersion": 2,
        "manifests": [{"mediaType": images.OCI_MANIFEST_MEDIA_TYPE, "digest": man_digest, "size": len(man_bytes)}],
    })
    members = {
        "oci-layout": b'{"imageLayoutVersion":"1.0.0"}',
        "index.json": index_json,
        f"blobs/sha256/{layer_digest[7:]}": layer_bytes,
        f"blobs/sha256/{cfg_digest[7:]}": cfg_bytes,
        f"blobs/sha256/{man_digest[7:]}": man_bytes,
    }
    with tarfile.open(path, "w", format=tarfile.USTAR_FORMAT) as archive:
        for name, data in sorted(members.items()):
            info = tarfile.TarInfo(name)
            info.size = len(data)
            archive.addfile(info, io.BytesIO(data))


class ImmutableProductionImagesTests(unittest.TestCase):
    def setUp(self) -> None:
        self.matrix = images.load_matrix(images.DEFAULT_MATRIX)
        self.approved_registries = set(self.matrix["policy"]["approvedRegistries"])
        self.rejected_releases = set(self.matrix["policy"]["rejectedEventStoreReleases"])

    # --- AC1: Image Matrix Inventory & Validation ---

    def test_ac1_matrix_validates_against_live_repository(self) -> None:
        summary = images.validate_matrix_against_repo(images.DEFAULT_MATRIX, ROOT)
        self.assertEqual(summary["status"], "valid")
        self.assertEqual(summary["releasedEventStoreWorkloads"], ["eventstore"])
        self.assertIn("eventstore-admin-ui", summary["blockedUnreleasedWorkloads"])
        self.assertIn("eventstore-admin", summary["blockedUnreleasedWorkloads"])
        self.assertIn("eventstore-operations", summary["blockedUnreleasedWorkloads"])
        self.assertIn("daprd", summary["pinnedThirdPartyWorkloads"])
        self.assertIn("openbao", summary["pinnedThirdPartyWorkloads"])
        self.assertIn("postgresql", summary["pinnedThirdPartyWorkloads"])
        self.assertIn("kafka", summary["pinnedThirdPartyWorkloads"])
        self.assertIn("tenants", summary["externalizedWorkloads"])
        self.assertIn("docker-dashboard", summary["excludedNonProductionWorkloads"])
        self.assertIn("k8s-dashboard", summary["excludedNonProductionWorkloads"])
        self.assertFalse(summary["productionAuthorityGranted"])

    def test_ac1_matrix_rejects_drift_and_unreleased_promotion(self) -> None:
        base_doc = yaml.safe_load(images.DEFAULT_MATRIX.read_text(encoding="utf-8"))
        with tempfile.TemporaryDirectory() as tmp:
            # 1. Missing workload fails.
            broken = deepcopy(base_doc)
            broken["workloads"] = [w for w in broken["workloads"] if w["id"] != "openbao"]
            path = Path(tmp) / "missing.yaml"
            path.write_text(yaml.safe_dump(broken), encoding="utf-8")
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.validate_matrix_against_repo(path, ROOT)
            self.assertEqual(ctx.exception.resource, "openbao")

            # 2. Promoting eventstore-admin-ui in matrix without csproj HexalithPublishContainer fails.
            promoted = deepcopy(base_doc)
            for w in promoted["workloads"]:
                if w["id"] == "eventstore-admin-ui":
                    w["hexalithPublishContainer"] = True
                    w["ad22IdentityMapping"] = "registry.hexalith.com/eventstore-admin-ui"
                    w["productionPosture"] = "release-identity-digest-required"
                    w["requiredProductionDigest"] = "from-validated-release-identity"
            path2 = Path(tmp) / "promoted-ui.yaml"
            path2.write_text(yaml.safe_dump(promoted), encoding="utf-8")
            with self.assertRaises(images.ImagePolicyError) as ctx2:
                images.validate_matrix_against_repo(path2, ROOT)
            self.assertEqual(ctx2.exception.category, "release-ownership")
            self.assertEqual(ctx2.exception.resource, "eventstore-admin-ui")

            # 3. Third-party mutable version tag in matrix fails schema validation.
            bad_tp = deepcopy(base_doc)
            for w in bad_tp["workloads"]:
                if w["id"] == "daprd":
                    w["requiredProductionDigest"] = "ghcr.io/dapr/daprd:1.19.3"
            path3 = Path(tmp) / "bad-tp.yaml"
            path3.write_text(yaml.safe_dump(bad_tp), encoding="utf-8")
            with self.assertRaises(images.ImagePolicyError) as ctx3:
                images.load_matrix(path3)
            self.assertEqual(ctx3.exception.category, "mutable-or-tag-reference")

    # --- AC2 & AC6: EventStore Image Reference Grammar & Negative Cases ---

    def test_ac2_ac6_production_image_reference_accepts_strict_digest_and_rejects_all_forbidden_forms(self) -> None:
        valid = "registry.hexalith.com/eventstore@sha256:" + "0" * 64
        repo, digest = images.parse_production_image_reference(
            valid,
            resource="eventstore",
            approved_registries=self.approved_registries,
            expected_repository="registry.hexalith.com/eventstore",
            rejected_releases=self.rejected_releases,
        )
        self.assertEqual(repo, "registry.hexalith.com/eventstore")
        self.assertEqual(digest, "sha256:" + "0" * 64)

        invalid_cases = [
            (None, "variable-missing"),
            ("", "variable-missing"),
            ("   ", "variable-missing"),
            ("${EVENTSTORE_IMAGE}", "variable-unresolved"),
            ("{{ .Values.parameters.eventstore.eventstore_image }}", "variable-unresolved"),
            ("$(EVENTSTORE_IMAGE)", "variable-unresolved"),
            ("{env:EVENTSTORE_IMAGE}", "variable-unresolved"),
            ("registry.hexalith.com/eventstore@sha256:<digest>", "variable-unresolved"),
            ("registry.hexalith.com/eventstore:latest", "mutable-or-tag-reference"),
            ("registry.hexalith.com/eventstore:staging-latest", "mutable-or-tag-reference"),
            ("registry.hexalith.com/eventstore:8.2.0", "mutable-or-tag-reference"),
            ("registry.hexalith.com/eventstore:v8.2.0", "mutable-or-tag-reference"),
            ("registry.hexalith.com/eventstore:sha-111111111111", "mutable-or-tag-reference"),
            ("registry.hexalith.com/eventstore:" + SOURCE_SHA, "mutable-or-tag-reference"),
            ("registry.hexalith.com/eventstore:main", "mutable-or-tag-reference"),
            ("registry.hexalith.com/eventstore:stable", "mutable-or-tag-reference"),
            ("eventstore:8.2.0", "mutable-or-tag-reference"),
            ("eventstore@sha256:" + "0" * 64, "local-or-unqualified-image"),
            ("registry.hexalith.com/eventstore:8.2.0@sha256:" + "0" * 64, "tag-qualified-digest-forbidden"),
            ("registry.hexalith.com/eventstore@sha256:" + "A" * 64, "digest-malformed"),
            ("registry.hexalith.com/eventstore@sha256:" + "a" * 63, "digest-malformed"),
            ("registry.hexalith.com/eventstore@sha256:" + "a" * 64 + "\n", "digest-malformed"),
            ("untrusted.example.com/eventstore@sha256:" + "0" * 64, "repository-not-approved"),
            ("registry.hexalith.com/wrong@sha256:" + "0" * 64, "repository-not-approved"),
            ("registry.hexalith.com/eventstore:v3.94.1", "rejected-release"),
            ("registry.hexalith.com/eventstore:3.94.1", "rejected-release"),
            ("registry.hexalith.com/eventstore:3.75.0", "rejected-release"),
        ]
        for candidate, expected_category in invalid_cases:
            with self.subTest(candidate=candidate):
                with self.assertRaises(images.ImagePolicyError) as ctx:
                    images.parse_production_image_reference(
                        candidate,
                        resource="eventstore",
                        approved_registries=self.approved_registries,
                        expected_repository="registry.hexalith.com/eventstore",
                        rejected_releases=self.rejected_releases,
                    )
                self.assertEqual(ctx.exception.resource, "eventstore")
                self.assertEqual(ctx.exception.category, expected_category)

    # --- AC3: Retained Raw-Byte Provenance Verification ---

    def test_ac3_provenance_positive_prepared_and_externally_authorized(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            prep_dir = Path(tmp) / "prepared"
            prep_info = build_synthetic_evidence(prep_dir, lifecycle_state="prepared")
            res_prep = images.verify_provenance(
                prep_dir,
                matrix=self.matrix,
                repo_root=ROOT,
                expected_digest=prep_info["indexDigest"],
                expected_release_identity_sha256=prep_info["releaseIdentitySha256"],
            )
            self.assertEqual(res_prep["lifecycleState"], "prepared")
            self.assertIsNone(res_prep["externalAuthorization"])
            self.assertFalse(res_prep["productionAuthorityGranted"])

            auth_dir = Path(tmp) / "authorized"
            auth_info = build_synthetic_evidence(auth_dir, lifecycle_state="externally_authorized")
            res_auth = images.verify_provenance(
                auth_dir,
                matrix=self.matrix,
                repo_root=ROOT,
                expected_digest=auth_info["indexDigest"],
            )
            self.assertEqual(res_auth["lifecycleState"], "externally_authorized")
            self.assertEqual(res_auth["externalAuthorization"]["id"], "auth-release-8.2.0")
            self.assertFalse(res_auth["productionAuthorityGranted"])

    def test_ac3_provenance_rejects_child_config_foreign_and_tampered_evidence(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            good_dir = Path(tmp) / "good"
            info = build_synthetic_evidence(good_dir)

            # Child manifest digest as workload digest -> forbidden.
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.verify_provenance(good_dir, matrix=self.matrix, repo_root=ROOT, expected_digest=info["childDigests"]["linux/amd64"])
            self.assertEqual(ctx.exception.category, "child-manifest-digest-forbidden")

            # Config digest as workload digest -> forbidden.
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.verify_provenance(good_dir, matrix=self.matrix, repo_root=ROOT, expected_digest=info["configDigests"]["linux/arm64"])
            self.assertEqual(ctx.exception.category, "config-digest-forbidden")

            # Foreign digest outside chain -> digest-mismatch.
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.verify_provenance(good_dir, matrix=self.matrix, repo_root=ROOT, expected_digest="sha256:" + "f" * 64)
            self.assertEqual(ctx.exception.category, "digest-mismatch")

            # Rejected release v3.94.1 -> rejected-release.
            rej_dir = Path(tmp) / "v3941"
            build_synthetic_evidence(rej_dir, version="3.94.1")
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.verify_provenance(rej_dir, matrix=self.matrix, repo_root=ROOT)
            self.assertEqual(ctx.exception.category, "rejected-release")

            # Alternate codec -> alternate-codec-forbidden.
            codec_dir = Path(tmp) / "alt-codec"
            build_synthetic_evidence(codec_dir, codec_id="custom.unapproved.codec.v9")
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.verify_provenance(codec_dir, matrix=self.matrix, repo_root=ROOT)
            self.assertEqual(ctx.exception.category, "alternate-codec-forbidden")

            # Tag re-resolution -> tag-reresolution-forbidden.
            tag_dir = Path(tmp) / "tag-reresolve"
            build_synthetic_evidence(tag_dir, resolved_from_tag=True)
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.verify_provenance(tag_dir, matrix=self.matrix, repo_root=ROOT)
            self.assertEqual(ctx.exception.category, "tag-reresolution-forbidden")

            # Nonconforming index shape (missing arm64).
            one_arch = Path(tmp) / "one-arch"
            build_synthetic_evidence(one_arch, include_arm64=False)
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.verify_provenance(one_arch, matrix=self.matrix, repo_root=ROOT)
            self.assertEqual(ctx.exception.category, "nonconforming-index-shape")

            # Truncated https source label (v3.94.1 regression class).
            bad_lbl = Path(tmp) / "bad-label"
            build_synthetic_evidence(bad_lbl, override_config_labels={"linux/arm64": {"org.opencontainers.image.source": "https"}})
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.verify_provenance(bad_lbl, matrix=self.matrix, repo_root=ROOT)
            self.assertEqual(ctx.exception.category, "provenance-label-mismatch")

            # Mixed created timestamps between amd64 and arm64.
            mixed_time = Path(tmp) / "mixed-time"
            build_synthetic_evidence(
                mixed_time,
                override_config_labels={
                    "linux/arm64": {
                        "org.opencontainers.image.created": "2026-12-31T12:00:01Z",
                        "org.opencontainers.artifact.created": "2026-12-31T12:00:01Z",
                    }
                },
            )
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.verify_provenance(mixed_time, matrix=self.matrix, repo_root=ROOT)
            self.assertEqual(ctx.exception.category, "mixed-lineage")

            # Failed immutable-child health smoke.
            bad_smoke = Path(tmp) / "bad-smoke"
            build_synthetic_evidence(bad_smoke, override_smoke={"linux/arm64": {"status": "failed", "httpStatus": 503}})
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.verify_provenance(bad_smoke, matrix=self.matrix, repo_root=ROOT)
            self.assertEqual(ctx.exception.category, "smoke-evidence-failed")

            # Tampered raw OCI index bytes without digest match.
            tamper_dir = Path(tmp) / "tamper"
            shutil.copytree(good_dir, tamper_dir)
            (tamper_dir / "oci/index.json").write_bytes((tamper_dir / "oci/index.json").read_bytes() + b" ")
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.verify_provenance(tamper_dir, matrix=self.matrix, repo_root=ROOT)
            self.assertEqual(ctx.exception.category, "oci-index-invalid")

            # Noncanonical pretty-printed release-identity.json.
            pretty_dir = Path(tmp) / "pretty"
            shutil.copytree(good_dir, pretty_dir)
            parsed = json.loads((pretty_dir / "release-identity.json").read_text(encoding="utf-8"))
            (pretty_dir / "release-identity.json").write_text(json.dumps(parsed, indent=2), encoding="utf-8")
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.verify_provenance(pretty_dir, matrix=self.matrix, repo_root=ROOT)
            self.assertEqual(ctx.exception.category, "release-identity-noncanonical")

            # Missing raw config file.
            missing_dir = Path(tmp) / "missing-cfg"
            shutil.copytree(good_dir, missing_dir)
            (missing_dir / "oci/config-linux-arm64.json").unlink()
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.verify_provenance(missing_dir, matrix=self.matrix, repo_root=ROOT)
            self.assertEqual(ctx.exception.category, "oci-evidence-missing")

    # --- AC4: Release Ownership Gate for Unreleased EventStore Images ---

    def test_ac4_eventstore_admin_ui_blocked_without_release_ownership(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            ui_dir = Path(tmp) / "ui-ev"
            build_synthetic_evidence(
                ui_dir,
                workload_id="eventstore-admin-ui",
                repository="registry.hexalith.com/eventstore-admin-ui",
            )
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.verify_provenance(ui_dir, matrix=self.matrix, repo_root=ROOT)
            self.assertEqual(ctx.exception.resource, "eventstore-admin-ui")
            self.assertEqual(ctx.exception.category, "release-ownership")

            # Even with a valid eventstore provenance, adding eventstore-admin-ui with a sha256 digest to k8s/docker/aca fails.
            ev_dir = Path(tmp) / "ev"
            ev_info = build_synthetic_evidence(ev_dir)
            prov = images.verify_provenance(ev_dir, matrix=self.matrix, repo_root=ROOT)
            k8s_docs = [
                {
                    "apiVersion": "apps/v1",
                    "kind": "Deployment",
                    "metadata": {"name": "eventstore-deployment"},
                    "spec": {"template": {"spec": {"containers": [{"name": "eventstore", "image": ev_info["immutableReference"]}]}}},
                },
                {
                    "apiVersion": "apps/v1",
                    "kind": "Deployment",
                    "metadata": {"name": "eventstore-admin-ui-deployment"},
                    "spec": {"template": {"spec": {"containers": [{"name": "eventstore-admin-ui", "image": "registry.hexalith.com/eventstore-admin-ui@sha256:" + "5" * 64}]}}},
                },
            ]
            with self.assertRaises(images.ImagePolicyError) as ctx2:
                images.process_kubernetes_manifests(k8s_docs, matrix=self.matrix, provenance_by_workload={"eventstore": prov}, apply_mode=False)
            self.assertEqual(ctx2.exception.category, "release-ownership")

    # --- AC5 & AC6: Third-Party Pins, Overlays (Docker/K8s/ACA), Support-Safe Diagnostics ---

    def test_ac5_ac6_overlays_round_trip_and_reject_mutable_third_party_tags(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            ev_dir = Path(tmp) / "ev"
            ev_info = build_synthetic_evidence(ev_dir)
            prov = images.verify_provenance(ev_dir, matrix=self.matrix, repo_root=ROOT)
            prov_map = {"eventstore": prov}

            # Raw Aspire Compose output with dev dashboard, unreleased workloads, and mutable sidecar tags.
            raw_compose = [
                {
                    "services": {
                        "docker-dashboard": {"image": "mcr.microsoft.com/aspire/dashboard:17.0"},
                        "eventstore": {"image": "${EVENTSTORE_IMAGE}"},
                        "eventstore-dapr": {"image": "daprio/daprd:1.18.0"},
                        "eventstore-admin": {"image": "${EVENTSTORE_ADMIN_IMAGE}"},
                        "eventstore-admin-ui": {"image": "${EVENTSTORE_ADMIN_UI_IMAGE}"},
                        "sample": {"image": "${SAMPLE_IMAGE}"},
                        "placement": {"image": "daprio/placement:1.19.3"},
                        "redis": {"image": "redis:7-alpine"},
                    }
                }
            ]
            # Unmodified Aspire output fails check before mutation.
            with self.assertRaises(images.ImagePolicyError):
                images.process_docker_compose(raw_compose, matrix=self.matrix, provenance_by_workload=prov_map, apply_mode=False)

            # Apply produces clean digest-pinned production overlay and strips non-production workloads (including dev-only redis).
            rendered_compose, verified = images.process_docker_compose(
                raw_compose, matrix=self.matrix, provenance_by_workload=prov_map, apply_mode=True
            )
            svc_names = set(rendered_compose[0]["services"].keys())
            self.assertEqual(svc_names, {"eventstore", "eventstore-dapr", "placement"})
            self.assertEqual(rendered_compose[0]["services"]["eventstore"]["image"], ev_info["immutableReference"])
            self.assertEqual(len(verified), 3)
            # Round-trip check succeeds and includes lifecycleState.
            _, checked_items = images.process_docker_compose(rendered_compose, matrix=self.matrix, provenance_by_workload=prov_map, apply_mode=False)
            self.assertEqual(checked_items[0]["lifecycleState"], "externally_authorized")

            # AD-26 rejects redis and rabbitmq inside production overlays.
            for dev_only_svc, img_ref in (
                ("redis", "docker.io/library/redis@sha256:c35b83ce044bb6d148c484d36e059ad28e02d5714ba6731fb55b6421e2ed0ccf"),
                ("rabbitmq", "docker.io/library/rabbitmq@sha256:54cb013d76cd1fd6c0a0708f34062ad61c452bb6f016b434c6c33f1a765d2b58"),
            ):
                with_dev = deepcopy(rendered_compose)
                with_dev[0]["services"][dev_only_svc] = {"image": img_ref}
                with self.subTest(dev_only_svc=dev_only_svc):
                    with self.assertRaises(images.ImagePolicyError) as ctx_dev:
                        images.process_docker_compose(with_dev, matrix=self.matrix, provenance_by_workload=prov_map, apply_mode=False)
                    self.assertEqual(ctx_dev.exception.category, "non-production-workload")

            # Unmapped (rogue-dapr) and externalized (tenants-dapr) sidecars fail closed in both apply and check.
            for bad_sidecar, expected_cat in (("rogue-dapr", "unmapped-workload"), ("tenants-dapr", "externalized-workload")):
                for apply_mode in (True, False):
                    mutated = deepcopy(rendered_compose)
                    mutated[0]["services"][bad_sidecar] = {"image": "ghcr.io/dapr/daprd@sha256:7ee4d4f85557d1fc516b160d7f45b10da6a2a494ff10eda514b0f3d191c6d25f"}
                    with self.subTest(bad_sidecar=bad_sidecar, apply_mode=apply_mode):
                        with self.assertRaises(images.ImagePolicyError) as ctx_sc:
                            images.process_docker_compose(mutated, matrix=self.matrix, provenance_by_workload=prov_map, apply_mode=apply_mode)
                        self.assertEqual(ctx_sc.exception.category, expected_cat)

            # K8s unmapped initContainer/sidecar inside eventstore-deployment must fail closed (never be overwritten)
            # and externalized tenants-deployment must fail closed even with a valid daprd container.
            k8s_init = [
                {
                    "apiVersion": "apps/v1",
                    "kind": "Deployment",
                    "metadata": {"name": "eventstore-deployment"},
                    "spec": {
                        "template": {
                            "spec": {
                                "initContainers": [{"name": "wait-for-db", "image": "busybox:1.36"}],
                                "containers": [{"name": "eventstore", "image": ev_info["immutableReference"]}],
                            }
                        }
                    },
                }
            ]
            for apply_mode in (True, False):
                with self.subTest(case="k8s-unmapped-init", apply_mode=apply_mode):
                    with self.assertRaises(images.ImagePolicyError) as ctx_init:
                        images.process_kubernetes_manifests(k8s_init, matrix=self.matrix, provenance_by_workload=prov_map, apply_mode=apply_mode)
                    self.assertEqual(ctx_init.exception.resource, "wait-for-db")
                    self.assertEqual(ctx_init.exception.category, "unmapped-workload")

            k8s_ext = [
                {
                    "apiVersion": "apps/v1",
                    "kind": "Deployment",
                    "metadata": {"name": "eventstore-deployment"},
                    "spec": {"template": {"spec": {"containers": [{"name": "eventstore", "image": ev_info["immutableReference"]}]}}},
                },
                {
                    "apiVersion": "apps/v1",
                    "kind": "Deployment",
                    "metadata": {"name": "tenants-deployment"},
                    "spec": {
                        "template": {
                            "spec": {
                                "containers": [
                                    {
                                        "name": "daprd",
                                        "image": "ghcr.io/dapr/daprd@sha256:7ee4d4f85557d1fc516b160d7f45b10da6a2a494ff10eda514b0f3d191c6d25f",
                                    }
                                ]
                            }
                        }
                    },
                },
            ]
            with self.assertRaises(images.ImagePolicyError) as ctx_ext:
                images.process_kubernetes_manifests(k8s_ext, matrix=self.matrix, provenance_by_workload=prov_map, apply_mode=False)
            self.assertEqual(ctx_ext.exception.category, "externalized-workload")

            # Mutating any third-party image to a version-looking tag fails closed.
            for svc, bad_img, expected_cat in (
                ("eventstore-dapr", "ghcr.io/dapr/daprd:1.18.0", "mutable-or-tag-reference"),
                ("placement", "ghcr.io/dapr/placement:stable", "mutable-or-tag-reference"),
                ("eventstore-dapr", "ghcr.io/dapr/daprd@sha256:" + "9" * 64, "third-party-pin-mismatch"),
            ):
                mutated = deepcopy(rendered_compose)
                mutated[0]["services"][svc]["image"] = bad_img
                with self.subTest(svc=svc, bad_img=bad_img):
                    with self.assertRaises(images.ImagePolicyError) as ctx:
                        images.process_docker_compose(mutated, matrix=self.matrix, provenance_by_workload=prov_map, apply_mode=False)
                    self.assertEqual(ctx.exception.resource, svc)
                    self.assertEqual(ctx.exception.category, expected_cat)

            # ACA bicepparam parser: strips /* */ block comments, handles multi-line params, catches sibling keys.
            commented_only = f"/* param eventstore_containerimage = '{ev_info['immutableReference']}' */\nparam location = 'eastus'\n"
            with self.assertRaises(images.ImagePolicyError) as ctx_bc:
                images.check_aca_parameters(images.parse_bicepparam(commented_only), matrix=self.matrix, provenance_by_workload=prov_map)
            self.assertEqual(ctx_bc.exception.category, "variable-missing")

            multiline_bad = (
                f"param eventstore_containerimage = '{ev_info['immutableReference']}'\n"
                "param eventstore_admin_ui_containerimage =\n"
                "  'registry.hexalith.com/eventstore-admin-ui:latest'\n"
            )
            with self.assertRaises(images.ImagePolicyError) as ctx_ml:
                images.check_aca_parameters(images.parse_bicepparam(multiline_bad), matrix=self.matrix, provenance_by_workload=prov_map)
            self.assertEqual(ctx_ml.exception.category, "release-ownership")

            sibling_bad = {
                "eventstore_containerimage": ev_info["immutableReference"],
                "eventstore_image_tag": "1.0.0",
            }
            with self.assertRaises(images.ImagePolicyError) as ctx_sib:
                images.check_aca_parameters(sibling_bad, matrix=self.matrix, provenance_by_workload=prov_map)
            self.assertEqual(ctx_sib.exception.category, "mutable-or-tag-reference")

            # Helm values: Aspire default :latest fails; digest-only passes.
            with self.assertRaises(images.ImagePolicyError) as ctx_hv:
                images.check_helm_values(
                    "parameters:\n  eventstore:\n    eventstore_image: 'eventstore:latest'\n",
                    matrix=self.matrix,
                    provenance_by_workload=prov_map,
                )
            self.assertEqual(ctx_hv.exception.category, "mutable-or-tag-reference")
            checked_hv = images.check_helm_values(
                f"parameters:\n  eventstore:\n    eventstore_image: '{ev_info['immutableReference']}'\n",
                matrix=self.matrix,
                provenance_by_workload=prov_map,
            )
            self.assertEqual(len(checked_hv), 1)

            # Docker .env: empty fails; digest-only passes.
            with self.assertRaises(images.ImagePolicyError) as ctx_env:
                images.check_docker_env("EVENTSTORE_IMAGE=\n", matrix=self.matrix, provenance_by_workload=prov_map)
            self.assertEqual(ctx_env.exception.category, "variable-missing")
            images.check_docker_env(f"EVENTSTORE_IMAGE={ev_info['immutableReference']}\n", matrix=self.matrix, provenance_by_workload=prov_map)

            # ACA bicepparam: mutable ImageTag fails; digest containerimage passes.
            with self.assertRaises(images.ImagePolicyError) as ctx_aca:
                images.check_aca_parameters({"commandapiImageTag": "latest"}, matrix=self.matrix, provenance_by_workload=prov_map)
            self.assertEqual(ctx_aca.exception.category, "mutable-or-tag-reference")
            checked_aca = images.check_aca_parameters(
                {"location": "eastus", "eventstore_containerimage": ev_info["immutableReference"]},
                matrix=self.matrix,
                provenance_by_workload=prov_map,
            )
            self.assertEqual(len(checked_aca), 1)

    def test_ac5_combined_probes_then_images_pipeline_k8s_and_docker(self) -> None:
        """Proves deploy/probes.py -> deploy/images.py apply -> deploy/images.py check composes cleanly."""
        with tempfile.TemporaryDirectory() as tmp:
            ev_dir = Path(tmp) / "ev"
            ev_info = build_synthetic_evidence(ev_dir)
            six_apps = [
                "eventstore",
                "eventstore-admin",
                "sample",
                "eventstore-admin-ui",
                "sample-api",
                "sample-blazor-ui",
            ]

            # 1. Kubernetes: 6-project Aspire-shaped chart + k8s-dashboard -> probes.py -> images.py apply -> images.py check.
            k8s_docs = [
                {
                    "apiVersion": "apps/v1",
                    "kind": "Deployment",
                    "metadata": {"name": f"{name}-deployment"},
                    "spec": {
                        "template": {
                            "metadata": {"annotations": {}},
                            "spec": {
                                "containers": [
                                    {
                                        "name": name,
                                        "image": f"{name}:latest",
                                        "ports": [{"containerPort": 8080, "protocol": "TCP"}],
                                    }
                                ]
                            },
                        }
                    },
                }
                for name in six_apps
            ]
            k8s_docs.append(
                {
                    "apiVersion": "apps/v1",
                    "kind": "Deployment",
                    "metadata": {"name": "k8s-dashboard-deployment"},
                    "spec": {
                        "template": {
                            "metadata": {},
                            "spec": {"containers": [{"name": "k8s-dashboard", "image": "mcr.microsoft.com/aspire/dashboard:17.0"}]},
                        }
                    },
                }
            )
            k8s_raw = yaml.safe_dump_all(k8s_docs, sort_keys=False)

            k8s_probed = subprocess.run(
                [sys.executable, "-B", str(ROOT / "deploy/probes.py"), "k8s"],
                input=k8s_raw,
                capture_output=True,
                text=True,
                check=True,
            ).stdout
            subprocess.run(
                [sys.executable, "-B", str(ROOT / "deploy/probes.py"), "k8s", "--check"],
                input=k8s_probed,
                capture_output=True,
                text=True,
                check=True,
            )
            k8s_prod = subprocess.run(
                [sys.executable, "-B", str(ROOT / "deploy/images.py"), "apply", "k8s", "--evidence-dir", str(ev_dir)],
                input=k8s_probed,
                capture_output=True,
                text=True,
                check=True,
            ).stdout
            k8s_check = subprocess.run(
                [sys.executable, "-B", str(ROOT / "deploy/images.py"), "check", "k8s", "--evidence-dir", str(ev_dir)],
                input=k8s_prod,
                capture_output=True,
                text=True,
                check=True,
            )
            self.assertEqual(json.loads(k8s_check.stdout)["status"], "valid")

            prod_docs = list(yaml.safe_load_all(k8s_prod))
            self.assertEqual(len(prod_docs), 1)
            ev_pod = prod_docs[0]["spec"]["template"]
            self.assertEqual(ev_pod["metadata"]["annotations"]["dapr.io/app-health-check-path"], "/alive")
            ev_container = ev_pod["spec"]["containers"][0]
            self.assertEqual(ev_container["image"], ev_info["immutableReference"])
            self.assertEqual(ev_container["readinessProbe"]["httpGet"]["path"], "/ready")
            self.assertEqual(ev_container["livenessProbe"]["httpGet"]["path"], "/alive")

            # 2. Docker Compose: 6-project Aspire-shaped compose + sidecars + docker-dashboard + redis -> probes.py -> images.py.
            compose_services = {}
            for name in six_apps:
                peer = "eventstore-admin" if name == "eventstore-admin-ui" else "eventstore" if name.startswith("sample") else None
                svc = {"image": f"{name}:latest", "environment": {"ASPNETCORE_HTTP_PORTS": "8080"}}
                if peer:
                    svc["depends_on"] = {peer: {"condition": "service_started", "required": True}}
                compose_services[name] = svc
                compose_services[f"{name}-dapr"] = {
                    "image": "daprio/daprd:1.14.4",
                    "network_mode": f"service:{name}",
                    "depends_on": {name: {"condition": "service_started", "required": True}},
                    "command": ["./daprd", "--app-id", name, "--app-port", "8080", "--app-protocol", "http"],
                }
            compose_services["docker-dashboard"] = {"image": "mcr.microsoft.com/aspire/dashboard:17.0"}
            compose_services["redis"] = {"image": "redis:7-alpine"}
            compose_raw = yaml.safe_dump({"services": compose_services}, sort_keys=False)

            compose_probed = subprocess.run(
                [sys.executable, "-B", str(ROOT / "deploy/probes.py"), "docker"],
                input=compose_raw,
                capture_output=True,
                text=True,
                check=True,
            ).stdout
            subprocess.run(
                [sys.executable, "-B", str(ROOT / "deploy/probes.py"), "docker", "--check"],
                input=compose_probed,
                capture_output=True,
                text=True,
                check=True,
            )
            compose_prod = subprocess.run(
                [sys.executable, "-B", str(ROOT / "deploy/images.py"), "apply", "docker", "--evidence-dir", str(ev_dir)],
                input=compose_probed,
                capture_output=True,
                text=True,
                check=True,
            ).stdout
            compose_check = subprocess.run(
                [sys.executable, "-B", str(ROOT / "deploy/images.py"), "check", "docker", "--evidence-dir", str(ev_dir)],
                input=compose_prod,
                capture_output=True,
                text=True,
                check=True,
            )
            self.assertEqual(json.loads(compose_check.stdout)["status"], "valid")

            prod_compose = yaml.safe_load(compose_prod)
            self.assertEqual(sorted(prod_compose["services"].keys()), ["eventstore", "eventstore-dapr"])
            self.assertEqual(prod_compose["services"]["eventstore"]["image"], ev_info["immutableReference"])
            self.assertIn("http://127.0.0.1:8080/ready", prod_compose["services"]["eventstore"]["healthcheck"]["test"])
            self.assertIn("--app-health-check-path", prod_compose["services"]["eventstore-dapr"]["command"])

    def test_ac6_diagnostics_are_support_safe_and_cli_has_no_bypass_flags(self) -> None:
        raw_err = images.ImagePolicyError(
            "eventstore",
            "variable-missing",
            "failed with Bearer eyJhbGciOiJSUzI1NiJ9.eyJzdWIiOiIxMjM0NTY3ODkwIn0.signature12345 and hvs.SECRETTOKENVALUE",
        )
        rendered = str(raw_err)
        self.assertNotIn("eyJhbGci", rendered)
        self.assertNotIn("hvs.SECRETTOKENVALUE", rendered)
        self.assertIn("<redacted>", rendered)

        for flag in ("--allow-mutable", "--skip-validation", "--force"):
            proc = subprocess.run(
                [sys.executable, "-B", str(ROOT / "deploy/images.py"), "validate-matrix", flag],
                capture_output=True,
                text=True,
                check=False,
            )
            self.assertNotEqual(proc.returncode, 0)

    # --- AC7: Runtime Conformance Inspection & Discrepancy Detection ---

    def test_ac7_runtime_conformance_verifies_index_and_recorded_children_and_detects_discrepancies(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            ev_dir = Path(tmp) / "ev"
            ev_info = build_synthetic_evidence(ev_dir)
            prov = images.verify_provenance(ev_dir, matrix=self.matrix, repo_root=ROOT)
            prov_map = {"eventstore": prov}
            daprd_entry = next(w for w in self.matrix["workloads"] if w["id"] == "daprd")

            def make_obs(
                *,
                platform: str = "linux/amd64",
                observed_image_id: str | None = None,
                requested_image: str | None = None,
                ready: bool = True,
                observed_gen: int = 3,
                updated_replicas: int = 2,
            ) -> dict:
                return {
                    "deploymentRecord": {
                        "recordId": "dep-2026-12-31-01",
                        "environment": "prod-eu-west-1",
                        "timestamp": "2026-12-31T12:15:00Z",
                        "authorizedDeploymentRecord": {
                            "id": "deploy-auth-01",
                            "sha256": AUTH_SHA,
                            "issuer": "github:deployment-owner",
                            "approvedAt": "2026-12-31T12:10:00Z",
                        },
                        "lifecycleState": "deployed",
                        "supersededRecordId": None,
                    },
                    "workloads": [
                        {
                            "workload": "eventstore",
                            "platform": platform,
                            "requestedImage": requested_image or ev_info["immutableReference"],
                            "controllerStatus": {
                                "ready": ready,
                                "phase": "Running",
                                "observedGeneration": observed_gen,
                                "generation": 3,
                                "updatedReplicas": updated_replicas,
                                "replicas": 2,
                            },
                            "observedImageId": observed_image_id or f"docker-pullable://{ev_info['immutableReference']}",
                        },
                        {
                            "workload": "daprd",
                            "platform": platform,
                            "requestedImage": daprd_entry["requiredProductionDigest"],
                            "controllerStatus": {
                                "ready": True,
                                "phase": "Running",
                                "observedGeneration": 3,
                                "generation": 3,
                                "updatedReplicas": 2,
                                "replicas": 2,
                            },
                            "observedImageId": f"ghcr.io/dapr/daprd@{daprd_entry['pinnedChildren'][platform]}",
                        },
                    ],
                }

            # 1. Exact index digest passes.
            res_idx = images.verify_runtime_conformance(make_obs(), matrix=self.matrix, provenance_by_workload=prov_map)
            self.assertEqual(res_idx["lifecycleState"], "verified")
            self.assertEqual(res_idx["workloads"][0]["matchedAs"], "index")
            self.assertEqual(res_idx["workloads"][1]["matchedAs"], "recorded-child:linux/amd64")

            # 2. Exact recorded platform child passes (amd64 and arm64).
            for plat in ("linux/amd64", "linux/arm64"):
                obs = make_obs(
                    platform=plat,
                    observed_image_id=f"docker-pullable://registry.hexalith.com/eventstore@{ev_info['childDigests'][plat]}",
                )
                res = images.verify_runtime_conformance(obs, matrix=self.matrix, provenance_by_workload=prov_map)
                self.assertEqual(res["workloads"][0]["matchedAs"], f"recorded-child:{plat}")

            # 3. Wrong platform child (amd64 running arm64 child) fails.
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.verify_runtime_conformance(
                    make_obs(platform="linux/amd64", observed_image_id=f"registry.hexalith.com/eventstore@{ev_info['childDigests']['linux/arm64']}"),
                    matrix=self.matrix,
                    provenance_by_workload=prov_map,
                )
            self.assertEqual(ctx.exception.category, "runtime-platform-child-mismatch")

            # 4. Config digest observed at runtime fails.
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.verify_runtime_conformance(
                    make_obs(observed_image_id=f"registry.hexalith.com/eventstore@{ev_info['configDigests']['linux/amd64']}"),
                    matrix=self.matrix,
                    provenance_by_workload=prov_map,
                )
            self.assertEqual(ctx.exception.category, "config-digest-forbidden")

            # 5. Foreign runtime digest (manifest text says valid, runtime actually runs another image) fails.
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.verify_runtime_conformance(
                    make_obs(observed_image_id="registry.hexalith.com/eventstore@sha256:" + "e" * 64),
                    matrix=self.matrix,
                    provenance_by_workload=prov_map,
                )
            self.assertEqual(ctx.exception.category, "runtime-identity-discrepancy")

            # 6. Controller status not converged (stale generation / unready) fails.
            for kwargs in ({"ready": False}, {"observed_gen": 2}, {"updated_replicas": 1}):
                with self.assertRaises(images.ImagePolicyError) as ctx:
                    images.verify_runtime_conformance(make_obs(**kwargs), matrix=self.matrix, provenance_by_workload=prov_map)
                self.assertEqual(ctx.exception.category, "controller-status-discrepancy")

            # 7. Omitting the provenance workload (observing only daprd) fails closed.
            only_daprd = make_obs()
            only_daprd["workloads"] = [w for w in only_daprd["workloads"] if w["workload"] != "eventstore"]
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.verify_runtime_conformance(only_daprd, matrix=self.matrix, provenance_by_workload=prov_map)
            self.assertEqual(ctx.exception.category, "workload-missing")

            # 8. Prepared-only (externally unauthorized) ReleaseIdentity cannot be promoted to verified runtime state.
            prep_dir = Path(tmp) / "prep-ev"
            prep_info = build_synthetic_evidence(prep_dir, lifecycle_state="prepared")
            prep_prov = images.verify_provenance(prep_dir, matrix=self.matrix, repo_root=ROOT)
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.verify_runtime_conformance(
                    make_obs(
                        requested_image=prep_info["immutableReference"],
                        observed_image_id=f"docker-pullable://{prep_info['immutableReference']}",
                    ),
                    matrix=self.matrix,
                    provenance_by_workload={"eventstore": prep_prov},
                )
            self.assertEqual(ctx.exception.category, "authority-missing")

    # --- AC8: Immutable Rollback Rehearsal ---

    def test_ac8_rollback_rehearsal_and_negative_guards(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            prior_dir = Path(tmp) / "v810"
            prior_info = build_synthetic_evidence(prior_dir, version="8.1.0", source_sha=PRIOR_SOURCE_SHA)
            prior_prov = images.verify_provenance(prior_dir, matrix=self.matrix, repo_root=ROOT)

            base_req = {
                "newDeploymentRecordId": "dep-2026-12-31-02-rollback",
                "supersededDeploymentRecordId": "dep-2026-12-31-01",
                "environment": "prod-eu-west-1",
                "workload": "eventstore",
                "targetImage": prior_info["immutableReference"],
                "operator": "github:deployment-owner",
                "reason": "Revert regression observed after 8.2.0 rollout",
                "timestamp": "2026-12-31T12:30:00Z",
                "authorizedDeploymentRecord": {
                    "id": "rollback-auth-02",
                    "sha256": AUTH_SHA,
                    "issuer": "github:deployment-owner",
                    "approvedAt": "2026-12-31T12:28:00Z",
                },
                "tagMutationAttempted": False,
                "compatibilityPosture": {
                    "configurationDigest": CONFIG_DIGEST,
                    "migrationPosture": "Append-only event envelope compatible; zero destructive migration between 8.2.0 and 8.1.0",
                    "schemaDowngradeEvidence": {
                        "status": "compatible-no-schema-change",
                        "evidenceReference": "docs/guides/upgrade-path.md#rollback-strategy",
                        "evidenceSha256": DOWNGRADE_SHA,
                    },
                },
            }

            post_obs = {
                "deploymentRecord": {
                    "recordId": "dep-2026-12-31-02-rollback",
                    "environment": "prod-eu-west-1",
                    "timestamp": "2026-12-31T12:35:00Z",
                    "authorizedDeploymentRecord": base_req["authorizedDeploymentRecord"],
                    "lifecycleState": "deployed",
                    "supersededRecordId": "dep-2026-12-31-01",
                },
                "workloads": [
                    {
                        "workload": "eventstore",
                        "platform": "linux/arm64",
                        "requestedImage": prior_info["immutableReference"],
                        "controllerStatus": {
                            "ready": True,
                            "phase": "Running",
                            "observedGeneration": 4,
                            "generation": 4,
                            "updatedReplicas": 2,
                            "replicas": 2,
                        },
                        "observedImageId": f"docker-pullable://registry.hexalith.com/eventstore@{prior_info['childDigests']['linux/arm64']}",
                    }
                ],
            }

            # 1. Pre-rollout rollback validation yields externally_authorized with new record.
            pre_res = images.validate_rollback(base_req, matrix=self.matrix, target_provenance=prior_prov)
            self.assertEqual(pre_res["lifecycleState"], "externally_authorized")
            self.assertEqual(pre_res["deploymentRecord"]["recordId"], "dep-2026-12-31-02-rollback")
            self.assertEqual(pre_res["deploymentRecord"]["supersededRecordId"], "dep-2026-12-31-01")
            self.assertFalse(pre_res["productionAuthorityGranted"])

            # 2. Post-rollout runtime verification transitions to verified.
            post_res = images.validate_rollback(
                base_req,
                matrix=self.matrix,
                target_provenance=prior_prov,
                post_rollout_observation=post_obs,
            )
            self.assertEqual(post_res["lifecycleState"], "verified")
            self.assertEqual(post_res["runtimeVerification"]["workloads"][0]["matchedAs"], "recorded-child:linux/arm64")

            # 3. Missing/unproven schema/downgrade evidence blocks rollback.
            no_compat = deepcopy(base_req)
            no_compat["compatibilityPosture"]["schemaDowngradeEvidence"]["status"] = "absent"
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.validate_rollback(no_compat, matrix=self.matrix, target_provenance=prior_prov)
            self.assertEqual(ctx.exception.category, "rollback-compatibility-evidence-missing")

            # 4. Historical tag mutation attempt blocks rollback.
            retag = deepcopy(base_req)
            retag["tagMutationAttempted"] = True
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.validate_rollback(retag, matrix=self.matrix, target_provenance=prior_prov)
            self.assertEqual(ctx.exception.category, "historical-tag-mutation-forbidden")

            # 5. Reusing superseded deployment record ID fails.
            same_rec = deepcopy(base_req)
            same_rec["newDeploymentRecordId"] = same_rec["supersededDeploymentRecordId"]
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.validate_rollback(same_rec, matrix=self.matrix, target_provenance=prior_prov)
            self.assertEqual(ctx.exception.category, "deployment-record-invalid")

            # 6. Tag-only rollback target fails.
            tag_target = deepcopy(base_req)
            tag_target["targetImage"] = "registry.hexalith.com/eventstore:8.1.0"
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.validate_rollback(tag_target, matrix=self.matrix, target_provenance=prior_prov)
            self.assertEqual(ctx.exception.category, "mutable-or-tag-reference")

            # 7. Prepared-only (externally unauthorized) target provenance fails rollback.
            prep_prior_dir = Path(tmp) / "v810-prepared"
            prep_prior_info = build_synthetic_evidence(prep_prior_dir, version="8.1.0", source_sha=PRIOR_SOURCE_SHA, lifecycle_state="prepared")
            prep_prior_prov = images.verify_provenance(prep_prior_dir, matrix=self.matrix, repo_root=ROOT)
            prep_req = deepcopy(base_req)
            prep_req["targetImage"] = prep_prior_info["immutableReference"]
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.validate_rollback(prep_req, matrix=self.matrix, target_provenance=prep_prior_prov)
            self.assertEqual(ctx.exception.category, "authority-missing")

            # 8. Rollback request workload mismatching target_provenance fails.
            wrong_wl = deepcopy(base_req)
            wrong_wl["workload"] = "daprd"
            wrong_wl["targetImage"] = "ghcr.io/dapr/daprd@sha256:7ee4d4f85557d1fc516b160d7f45b10da6a2a494ff10eda514b0f3d191c6d25f"
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.validate_rollback(wrong_wl, matrix=self.matrix, target_provenance=prior_prov)
            self.assertEqual(ctx.exception.category, "mixed-lineage")

            # 9. Post-rollout observation omitting target workload or mismatching authorization fails.
            bad_auth_obs = deepcopy(post_obs)
            bad_auth_obs["deploymentRecord"]["authorizedDeploymentRecord"]["id"] = "other-auth-99"
            with self.assertRaises(images.ImagePolicyError) as ctx:
                images.validate_rollback(base_req, matrix=self.matrix, target_provenance=prior_prov, post_rollout_observation=bad_auth_obs)
            self.assertEqual(ctx.exception.category, "deployment-record-invalid")

    # --- AC9: Documentation Scanner ---

    def test_ac9_scan_docs_passes_live_repo_and_catches_regressions(self) -> None:
        live = images.scan_documentation(ROOT)
        self.assertEqual(live["status"], "valid")
        self.assertEqual(live["violationCount"], 0)

        with tempfile.TemporaryDirectory() as tmp:
            temp_root = Path(tmp)
            for rel in images.DOC_SCAN_TARGETS:
                dest = temp_root / rel
                dest.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(ROOT / rel, dest)

            # Positive control on copy.
            self.assertEqual(images.scan_documentation(temp_root)["violationCount"], 0)

            # In-place regressions inside ACTUAL live production blocks (proving no silent fence_staging exemption).
            inplace_regressions = [
                (
                    "samples/deploy/azure/main.parameters.bicepparam",
                    "registry.hexalith.com/eventstore@sha256:<validated-release-identity-index-digest>",
                    "registry.hexalith.com/eventstore:1.0.0",
                    "unpinned-bicep-image-in-production-block",
                ),
                (
                    "docs/guides/deployment-docker-compose.md",
                    "EVENTSTORE_IMAGE=registry.hexalith.com/eventstore@sha256:<validated-release-identity-index-digest>",
                    "EVENTSTORE_IMAGE=registry.hexalith.com/eventstore:1.0.0",
                    "unpinned-env-image-in-production-block",
                ),
                (
                    "docs/guides/deployment-kubernetes.md",
                    'eventstore_image: "registry.hexalith.com/eventstore@sha256:<validated-release-identity-index-digest>"',
                    'eventstore_image: "registry.hexalith.com/eventstore:1.0.0"',
                    "unpinned-image-in-production-block",
                ),
                (
                    "docs/operations/immutable-production-images.md",
                    "python3 deploy/images.py check k8s --evidence-dir /path/to/release-evidence < prod-k8s.yaml",
                    "docker pull registry.hexalith.com/eventstore:1.0.0",
                    "unpinned-command-in-production-block",
                ),
            ]
            for rel, old_text, new_text, expected_cat in inplace_regressions:
                with self.subTest(inplace=rel, expected_cat=expected_cat):
                    target = temp_root / rel
                    original = target.read_text(encoding="utf-8")
                    self.assertIn(old_text, original)
                    try:
                        target.write_text(original.replace(old_text, new_text, 1), encoding="utf-8")
                        with self.assertRaises(images.ImagePolicyError) as ctx:
                            images.scan_documentation(temp_root)
                        self.assertEqual(ctx.exception.category, expected_cat)
                    finally:
                        target.write_text(original, encoding="utf-8")

            regressions = [
                ("samples/deploy/azure/main.parameters.bicepparam", "param commandapiImageTag = 'latest'\n", "latest-tag-in-command"),
                ("deploy/README.md", "\n```bash\ndocker push registry.hexalith.com/eventstore:staging-latest\n```\n", "staging-latest-in-command"),
                ("docs/guides/deployment-kubernetes.md", "\n```yaml\nimage: registry.hexalith.com/eventstore:v3.94.1\n```\n", "rejected-release-in-command"),
                ("docs/guides/deployment-kubernetes.md", "\n```yaml\nimage: registry.hexalith.com/eventstore:v3.75.0\n```\n", "rejected-release-in-command"),
                ("docs/guides/deployment-docker-compose.md", "\n```yaml\nservices:\n  redis:\n    image: \"redis:7-alpine\"\n```\n", "unpinned-image-in-production-block"),
                ("deploy/README.md", "\nFor production, use either a SemVer tag or a digest.\n", "mutable-tag-promoted-as-production"),
            ]
            for rel, injection, expected_cat in regressions:
                with self.subTest(rel=rel, expected_cat=expected_cat):
                    target = temp_root / rel
                    original = target.read_text(encoding="utf-8")
                    try:
                        target.write_text(original + injection, encoding="utf-8")
                        with self.assertRaises(images.ImagePolicyError) as ctx:
                            images.scan_documentation(temp_root)
                        self.assertEqual(ctx.exception.category, expected_cat)
                    finally:
                        target.write_text(original, encoding="utf-8")

    # --- AC10: Real Hexalith.Builds oci_archive.py Dual-Arch Integration ---

    def test_ac10_builds_oci_archive_combine_and_provenance_verifier_agree(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            work = Path(tmp)
            amd64_tar = work / "amd64.tar"
            arm64_tar = work / "arm64.tar"
            combined_tar = work / "eventstore-8.2.0.oci.tar"
            _write_single_platform_oci_tar(amd64_tar, arch="amd64", version="8.2.0", source_sha=SOURCE_SHA, created=CREATED_UTC)
            _write_single_platform_oci_tar(arm64_tar, arch="arm64", version="8.2.0", source_sha=SOURCE_SHA, created=CREATED_UTC)

            graph = oci_archive.combine_archives(
                [
                    (amd64_tar, {"os": "linux", "architecture": "amd64"}),
                    (arm64_tar, {"os": "linux", "architecture": "arm64"}),
                ],
                combined_tar,
                revision=SOURCE_SHA,
                version="8.2.0",
                repository="Hexalith/Hexalith.EventStore",
                name="eventstore",
                created=CREATED_UTC,
            )
            inspected = oci_archive.inspect_archive(
                combined_tar,
                revision=SOURCE_SHA,
                version="8.2.0",
                repository="Hexalith/Hexalith.EventStore",
                name="eventstore",
                platforms=["linux/amd64", "linux/arm64"],
                created=CREATED_UTC,
            )
            self.assertEqual(inspected["root"], graph["root"])

            # Extract the real combined OCI archive blobs into an evidence dir and verify via deploy/images.py.
            raw_files = oci_archive.archive_files(combined_tar)
            ev_dir = work / "from-oci-archive"
            (ev_dir / "oci").mkdir(parents=True)
            index_bytes = raw_files["blobs/sha256/" + graph["root"][7:]]
            (ev_dir / "oci/index.json").write_bytes(index_bytes)
            index_doc = json.loads(index_bytes)
            children_meta = {}
            for desc in index_doc["manifests"]:
                plat = f"{desc['platform']['os']}/{desc['platform']['architecture']}"
                man_bytes = raw_files["blobs/sha256/" + desc["digest"][7:]]
                man_doc = json.loads(man_bytes)
                cfg_desc = man_doc["config"]
                cfg_bytes = raw_files["blobs/sha256/" + cfg_desc["digest"][7:]]
                man_rel = f"oci/manifest-{desc['platform']['architecture']}.json"
                cfg_rel = f"oci/config-{desc['platform']['architecture']}.json"
                (ev_dir / man_rel).write_bytes(man_bytes)
                (ev_dir / cfg_rel).write_bytes(cfg_bytes)
                children_meta[plat] = {
                    "manifest": {"digest": desc["digest"], "size": len(man_bytes), "mediaType": images.OCI_MANIFEST_MEDIA_TYPE, "rawPath": man_rel},
                    "config": {"digest": cfg_desc["digest"], "size": len(cfg_bytes), "mediaType": images.OCI_CONFIG_MEDIA_TYPE, "rawPath": cfg_rel},
                    "smoke": {
                        "digest": desc["digest"],
                        "endpoint": "/alive",
                        "httpStatus": 200,
                        "status": "passed",
                        "startedAt": "2026-12-31T12:01:00Z",
                        "endedAt": "2026-12-31T12:01:05Z",
                    },
                }

            pkg_manifest_raw = (ROOT / "tools/release-packages.json").read_bytes()
            identity = {
                "schema": "hexalith.eventstore.release-identity.v1",
                "schemaVersion": 1,
                "codec": {"id": "hexalith.builds.release-evidence-codec.v1", "schemaVersion": 1, "verifierSha256": VERIFIER_SHA},
                "lifecycle": {"state": "prepared", "externalAuthorization": None},
                "release": {"repository": "Hexalith/Hexalith.EventStore", "version": "8.2.0", "tag": "v8.2.0", "sourceSha": SOURCE_SHA, "status": "passed", "rejected": False},
                "workflow": {"repository": "Hexalith/Hexalith.EventStore", "workflowPath": ".github/workflows/release.yml", "workflowRevision": WORKFLOW_REV, "runId": 1001, "runAttempt": 1, "buildsCommitSha": BUILDS_SHA, "authorityStatus": "prepared-local"},
                "packages": {
                    "manifestPath": "tools/release-packages.json",
                    "manifestSha256": _sha256_bytes(pkg_manifest_raw),
                    "items": [{"id": pid, "version": "8.2.0", "sha256": _sha256_bytes(pid.encode())} for pid in _load_manifest_package_ids()],
                },
                "image": {
                    "workloadId": "eventstore",
                    "repository": "registry.hexalith.com/eventstore",
                    "resolvedFromTag": False,
                    "index": {"digest": graph["root"], "size": len(index_bytes), "mediaType": images.OCI_INDEX_MEDIA_TYPE, "rawPath": "oci/index.json"},
                    "children": children_meta,
                },
            }
            (ev_dir / "release-identity.json").write_bytes(_canonical(identity))

            verified = images.verify_provenance(ev_dir, matrix=self.matrix, repo_root=ROOT, expected_digest=graph["root"])
            self.assertEqual(verified["indexDigest"], graph["root"])
            self.assertEqual(sorted(verified["childDigests"].values()), sorted(graph["children"]))
            self.assertEqual(verified["lifecycleState"], "prepared")


if __name__ == "__main__":
    unittest.main()
