"""Offline stdlib-only unit and negative-control tests for public-surface compatibility."""

from __future__ import annotations

import ast
import copy
import importlib.util
import json
import pathlib
import sys
import tempfile
import unittest
import zipfile


ROOT = pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))

import public_surface_compatibility as psc  # noqa: E402
from release_package_contract import load_release_manifest  # noqa: E402


def _load_consumer_validator():
    spec = importlib.util.spec_from_file_location(
        "validate_consumer_package_references",
        ROOT / "scripts/validate-consumer-package-references.py",
    )
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def _make_nupkg(
    path: pathlib.Path,
    package_id: str,
    version: str,
    *,
    tfm: str = "net11.0",
    package_types: tuple[str, ...] = (),
    deps: tuple[str, ...] = (),
    entries: tuple[tuple[str, bytes], ...] = (),
) -> pathlib.Path:
    dep_xml = ""
    if deps:
        items = "".join(f'<dependency id="{d}" version="1.0.0" />' for d in deps)
        dep_xml = f'<dependencies><group targetFramework="{tfm}">{items}</group></dependencies>'
    pt_xml = ""
    if package_types:
        items = "".join(f'<packageType name="{pt}" />' for pt in package_types)
        pt_xml = f"<packageTypes>{items}</packageTypes>"
    nuspec = (
        f'<?xml version="1.0" encoding="utf-8"?>'
        f"<package><metadata>"
        f"<id>{package_id}</id><version>{version}</version>"
        f"{pt_xml}{dep_xml}"
        f"</metadata></package>"
    )
    with zipfile.ZipFile(path, "w") as zf:
        zf.writestr(f"{package_id}.nuspec", nuspec)
        for name, data in entries:
            zf.writestr(name, data)
    return path


class PublicSurfaceCompatibilityTests(unittest.TestCase):
    def setUp(self) -> None:
        self.inventory = json.loads((ROOT / psc.INVENTORY_RELATIVE_PATH).read_text(encoding="utf-8"))
        self.baselines = psc.load_baselines(ROOT / psc.BASELINES_RELATIVE_DIR)
        self.ac4 = json.loads((ROOT / psc.AC4_CLASSIFICATION_RELATIVE_PATH).read_text(encoding="utf-8"))
        self.registry = json.loads((ROOT / psc.PROPOSAL_REGISTRY_RELATIVE_PATH).read_text(encoding="utf-8"))
        self.declared_ids = set(self.inventory["surface_ids"])

    # --- Stdlib-only guard (F11) ---

    def test_no_pyyaml_dependency_in_compatibility_tooling(self) -> None:
        for rel in (
            "tools/public_surface_compatibility.py",
            "tools/verify-release-api-compatibility.py",
            "tools/tests/test_public_surface_compatibility.py",
        ):
            tree = ast.parse((ROOT / rel).read_text(encoding="utf-8"), filename=rel)
            imported: set[str] = set()
            for node in ast.walk(tree):
                if isinstance(node, ast.Import):
                    imported.update(alias.name.split(".")[0] for alias in node.names)
                elif isinstance(node, ast.ImportFrom) and node.module:
                    imported.add(node.module.split(".")[0])
            self.assertNotIn("yaml", imported, f"{rel} must stay stdlib-only (no PyYAML)")

    # --- Complete manifest inventory & baseline evaluation ---

    def test_live_repo_passes_against_v8_baselines(self) -> None:
        report = psc.evaluate_compatibility(ROOT, "8.1.0")
        self.assertEqual(report["baselineTag"], "v8.0.0")
        self.assertEqual(report["baselineVersion"], "8.0.0")
        self.assertEqual(report["baselineCommit"], "2ecaf16cdea445be8310d0a1666528f8ddfd50a5")
        self.assertEqual(report["ac4"]["status"], "classified-blocked-unresolved")
        self.assertEqual(report["ac4"]["surfaces"]["ac4-admin-actor-lookup"], "migrated-approved")
        self.assertEqual(report["ac4"]["errors"], [], report["ac4"]["errors"])
        self.assertEqual(report["obsoleteSymbolCount"], 9)
        self.assertEqual(report["breakingChanges"], [])
        self.assertEqual(report["status"], "pass", report["errors"])
        self.assertEqual(report["authorizedProposals"], [])

    def test_version_floor_precedes_source_and_package_checks(self) -> None:
        for version in ("7.99.99", "8.0.0-rc.1"):
            with self.subTest(version=version), self.assertRaisesRegex(ValueError, "compatibility floor"):
                psc.evaluate_compatibility(ROOT / "nonexistent", version)
        for version in ("8.0.0", "8.0.0+build", "8.0.1-preview.1", "9.0.0"):
            psc.require_supported_version(version)

    def test_baseline_approval_cannot_authorize_new_actor_lookup_changes(self) -> None:
        sid = "ac4-admin-actor-lookup"
        changed = psc.extract_ac4_live_state(ROOT)
        changed[sid]["default_lookup_source"] = "UnapprovedLookup"
        report = psc.validate_ac4_classification(ROOT, self.ac4, self.registry, "8.1.0", live_state=changed)
        self.assertTrue(any(sid in error for error in report["errors"]), report)
        registry = copy.deepcopy(self.registry)
        registry["proposals"] = []
        report = psc.validate_ac4_classification(ROOT, self.ac4, registry, "8.1.0")
        self.assertTrue(any("BCP-2026-0506" in error for error in report["errors"]), report)

    def test_stale_registry_and_inventory_anchors_fail_closed(self) -> None:
        stale = dict(self.registry, baseline_commit="0" * 40)
        self.assertTrue(psc.validate_proposal_registry(stale, self.declared_ids, []))
        stale = dict(self.inventory, baseline_version="8.0.1")
        errors = psc.validate_inventory(ROOT, stale, self.baselines, self.baselines, self.ac4, self.registry)
        self.assertTrue(any("baseline anchor" in error for error in errors), errors)

    def test_inventory_omitted_package_and_surface_fail_closed(self) -> None:
        candidate = psc.extract_all_non_assembly_surfaces(ROOT)

        # Omit one package from inventory
        bad_inv = copy.deepcopy(self.inventory)
        bad_inv["packages"].pop()
        errors = psc.validate_inventory(ROOT, bad_inv, self.baselines, candidate, self.ac4, self.registry)
        self.assertTrue(any("omits manifest packages" in e for e in errors), errors)

        # Omit one canonical surface_id from inventory (F1)
        bad_inv2 = copy.deepcopy(self.inventory)
        bad_inv2["surface_ids"].remove("http:domain-service-probes")
        errors2 = psc.validate_inventory(ROOT, bad_inv2, self.baselines, candidate, self.ac4, self.registry)
        self.assertTrue(any("http:domain-service-probes" in e for e in errors2), errors2)

        # Uninventoried new surface in candidate fails closed (F1)
        bad_cand = copy.deepcopy(candidate)
        bad_cand["dapr-actors.json"]["surfaces"]["dapr:actor:INewUninventoriedActor"] = {
            "interface": "INewUninventoriedActor",
            "package_id": "Hexalith.EventStore.Server",
            "file": "src/Hexalith.EventStore.Server/Actors/INewUninventoriedActor.cs",
            "methods": [],
        }
        errors3 = psc.validate_inventory(ROOT, self.inventory, self.baselines, bad_cand, self.ac4, self.registry)
        self.assertTrue(any("INewUninventoriedActor" in e for e in errors3), errors3)

        # Phantom surface absent from both baseline and candidate fails closed
        phantom_inv = copy.deepcopy(self.inventory)
        phantom_inv["surface_ids"].append("dapr:actor:IPhantomActor")
        errors4 = psc.validate_inventory(ROOT, phantom_inv, self.baselines, candidate, self.ac4, self.registry)
        self.assertTrue(any("IPhantomActor" in e for e in errors4), errors4)

        # Inventoried compatible additive new IActor passes on a minor release (8.1.0)
        additive_inv = copy.deepcopy(self.inventory)
        additive_inv["surface_ids"].append("dapr:actor:INewUninventoriedActor")
        errors5 = psc.validate_inventory(ROOT, additive_inv, self.baselines, bad_cand, self.ac4, self.registry)
        self.assertEqual(errors5, [], errors5)
        add_changes = psc.compare_baselines(
            self.baselines, bad_cand, set(additive_inv["surface_ids"])
        )
        actor_breaking = [
            c
            for c in add_changes
            if c.classification == "breaking" and c.surface_id.startswith("dapr:actor:")
        ]
        self.assertEqual(actor_breaking, [])
        self.assertTrue(
            any(
                c.surface_id == "dapr:actor:INewUninventoriedActor" and c.classification == "additive"
                for c in add_changes
            ),
            add_changes,
        )
        _, minor_errs = psc.find_approved_proposals_for_surfaces(
            self.registry, "8.1.0", {c.surface_id for c in actor_breaking}
        )
        self.assertEqual(minor_errs, [])

        # Comparator refuses emitting a surface_id not in inventory (F1)
        with self.assertRaisesRegex(ValueError, "absent from inventory"):
            psc.compare_baselines(self.baselines, bad_cand, self.declared_ids)

    def test_proposal_unknown_surface_id_refused(self) -> None:
        bad_reg = copy.deepcopy(self.registry)
        bad_reg["proposals"].append(
            {
                "proposal_id": "BCP-2026-0001",
                "status": "approved",
                "target_major": 9,
                "affected_surface_ids": ["rest-generator:diagnostic:NONEXISTENT"],
                "migration_path": "Migrate callers.",
                "approval_pr_url": "https://github.com/Hexalith/Hexalith.EventStore/pull/9999",
                "preserves_inventory": True,
                "preserves_evidence": True,
            }
        )
        errors = psc.validate_proposal_registry(bad_reg, self.declared_ids, [])
        self.assertTrue(any("unknown affected_surface_ids" in e for e in errors), errors)

    # --- Real .nupkg extraction controls (F2) ---

    def test_nupkg_directory_mode_extracts_real_tfm_third_party_deps_and_tools_rid(self) -> None:
        manifest = load_release_manifest(ROOT / "tools/release-packages.json", ROOT)
        with tempfile.TemporaryDirectory(prefix="psc-nupkg-") as td:
            pkg_dir = pathlib.Path(td)
            for pkg in manifest:
                base_surf = self.baselines["nuget-packages.json"]["surfaces"][f"nuget:{pkg.package_id}"]
                tfm = base_surf["target_frameworks"][0]
                entries: list[tuple[str, bytes]] = [("buildTransitive/test.targets", b"<Project/>")]
                if pkg.package_id == psc.GENERATOR_PACKAGE_ID:
                    entries.append(
                        (
                            f"analyzers/dotnet/cs/{pkg.package_id}.dll",
                            b"fake-dll-.NETStandard,Version=v2.0-trailer",
                        )
                    )
                elif pkg.package_id == psc.TOOL_PACKAGE_ID:
                    entries.append((f"tools/{tfm}/any/{pkg.package_id}.dll", b"tool-dll"))
                else:
                    entries.append((f"lib/{tfm}/{pkg.package_id}.dll", b"lib-dll"))
                _make_nupkg(
                    pkg_dir / f"{pkg.package_id}.8.1.0.nupkg",
                    pkg.package_id,
                    "8.1.0",
                    tfm=tfm,
                    package_types=tuple(base_surf["package_types"]),
                    deps=tuple(base_surf["dependencies"]),
                    entries=tuple(entries),
                )

            extracted = psc.extract_nuget_packages(ROOT, package_directory=pkg_dir)
            self.assertEqual(
                extracted["nuget:Hexalith.EventStore.Testing.Integration"]["dependencies"],
                self.baselines["nuget-packages.json"]["surfaces"]["nuget:Hexalith.EventStore.Testing.Integration"]["dependencies"],
            )
            self.assertIn("StackExchange.Redis", extracted["nuget:Hexalith.EventStore.Testing.Integration"]["dependencies"])
            self.assertEqual(
                extracted["nuget:Hexalith.EventStore.RestApi.Generators"]["target_frameworks"],
                ["netstandard2.0"],
            )

            # 1. Changing TFM in archive must NOT be hidden by hardcoding
            _make_nupkg(
                pkg_dir / "Hexalith.EventStore.Contracts.8.1.0.nupkg",
                "Hexalith.EventStore.Contracts",
                "8.1.0",
                tfm="net10.0",
                deps=("Hexalith.Commons.UniqueIds",),
                entries=(("lib/net10.0/Hexalith.EventStore.Contracts.dll", b"lib"), ("buildTransitive/t.targets", b"<P/>")),
            )
            bad_tfm = psc.extract_nuget_packages(ROOT, package_directory=pkg_dir)
            self.assertEqual(bad_tfm["nuget:Hexalith.EventStore.Contracts"]["target_frameworks"], ["net10.0"])
            changes = psc._compare_nuget_surface(
                "nuget:Hexalith.EventStore.Contracts",
                self.baselines["nuget-packages.json"]["surfaces"]["nuget:Hexalith.EventStore.Contracts"],
                bad_tfm["nuget:Hexalith.EventStore.Contracts"],
            )
            self.assertTrue(any(c.classification == "breaking" and "target frameworks" in c.detail for c in changes))

            # 2. Removing third-party dep (StackExchange.Redis) detected as breaking
            _make_nupkg(
                pkg_dir / "Hexalith.EventStore.Testing.Integration.8.1.0.nupkg",
                "Hexalith.EventStore.Testing.Integration",
                "8.1.0",
                tfm="net11.0",
                deps=("Dapr.Actors.AspNetCore",),
                entries=(("lib/net11.0/Hexalith.EventStore.Testing.Integration.dll", b"lib"), ("buildTransitive/t.targets", b"<P/>")),
            )
            no_redis = psc.extract_nuget_packages(ROOT, package_directory=pkg_dir)
            dep_changes = psc._compare_nuget_surface(
                "nuget:Hexalith.EventStore.Testing.Integration",
                self.baselines["nuget-packages.json"]["surfaces"]["nuget:Hexalith.EventStore.Testing.Integration"],
                no_redis["nuget:Hexalith.EventStore.Testing.Integration"],
            )
            self.assertTrue(any(c.classification == "breaking" and "StackExchange.Redis" in c.detail for c in dep_changes))

            # 3. Changing tools/net11.0/any/ -> tools/net11.0/linux-x64/ preserved & detected
            _make_nupkg(
                pkg_dir / "Hexalith.EventStore.Admin.Cli.8.1.0.nupkg",
                "Hexalith.EventStore.Admin.Cli",
                "8.1.0",
                tfm="net11.0",
                package_types=("DotnetTool",),
                entries=(("tools/net11.0/linux-x64/Hexalith.EventStore.Admin.Cli.dll", b"tool"), ("buildTransitive/t.targets", b"<P/>")),
            )
            rid_changed = psc.extract_nuget_packages(ROOT, package_directory=pkg_dir)
            self.assertIn("tools/net11.0/linux-x64/", rid_changed["nuget:Hexalith.EventStore.Admin.Cli"]["asset_prefixes"])
            rid_changes = psc._compare_nuget_surface(
                "nuget:Hexalith.EventStore.Admin.Cli",
                self.baselines["nuget-packages.json"]["surfaces"]["nuget:Hexalith.EventStore.Admin.Cli"],
                rid_changed["nuget:Hexalith.EventStore.Admin.Cli"],
            )
            self.assertTrue(any(c.classification == "breaking" and "tools/net11.0/any/" in c.detail for c in rid_changes))

            # 4. Unexpected extra .nupkg archive fails closed
            _make_nupkg(
                pkg_dir / "Hexalith.EventStore.Unexpected.8.1.0.nupkg",
                "Hexalith.EventStore.Unexpected",
                "8.1.0",
                entries=(("lib/net11.0/Hexalith.EventStore.Unexpected.dll", b"x"),),
            )
            with self.assertRaisesRegex(ValueError, "Unexpected non-manifest"):
                psc.extract_nuget_packages(ROOT, package_directory=pkg_dir)

    def test_evaluate_compatibility_nuget_closure_with_and_without_baseline_package_directory(self) -> None:
        manifest = load_release_manifest(ROOT / "tools/release-packages.json", ROOT)
        with tempfile.TemporaryDirectory(prefix="psc-closure-") as td:
            base_dir = pathlib.Path(td) / "base"
            cand_dir = pathlib.Path(td) / "cand"
            base_dir.mkdir()
            cand_dir.mkdir()
            for pkg in manifest:
                base_surf = self.baselines["nuget-packages.json"]["surfaces"][f"nuget:{pkg.package_id}"]
                tfm = base_surf["target_frameworks"][0]
                entries: list[tuple[str, bytes]] = [("buildTransitive/test.targets", b"<Project/>")]
                if pkg.package_id == psc.GENERATOR_PACKAGE_ID:
                    entries.append(
                        (f"analyzers/dotnet/cs/{pkg.package_id}.dll", b"fake-.NETStandard,Version=v2.0")
                    )
                elif pkg.package_id == psc.TOOL_PACKAGE_ID:
                    entries.append((f"tools/{tfm}/any/{pkg.package_id}.dll", b"tool"))
                else:
                    entries.append((f"lib/{tfm}/{pkg.package_id}.dll", b"lib"))
                deps = tuple(base_surf["dependencies"])
                if pkg.package_id == "Hexalith.EventStore.Contracts":
                    # Simulate a CPM transitive pin emitted into .nuspec
                    deps = tuple(sorted(set(deps) | {"ByteAether.Ulid"}))
                _make_nupkg(
                    base_dir / f"{pkg.package_id}.8.0.0.nupkg",
                    pkg.package_id,
                    "8.0.0",
                    tfm=tfm,
                    package_types=tuple(base_surf["package_types"]),
                    deps=deps,
                    entries=tuple(entries),
                )
                _make_nupkg(
                    cand_dir / f"{pkg.package_id}.8.1.0.nupkg",
                    pkg.package_id,
                    "8.1.0",
                    tfm=tfm,
                    package_types=tuple(base_surf["package_types"]),
                    deps=deps,
                    entries=tuple(entries),
                )

            # 1. With baseline_package_directory: identical full .nuspec closures produce ZERO additive/breaking diffs
            rep_same = psc.evaluate_compatibility(
                ROOT, "8.1.0", package_directory=cand_dir, baseline_package_directory=base_dir
            )
            self.assertEqual(rep_same["status"], "pass", rep_same["errors"])
            self.assertEqual(
                [c for c in rep_same["additiveChanges"] if c["surfaceId"].startswith("nuget:")],
                [],
            )
            self.assertEqual(rep_same["breakingChanges"], [])

            # A directory supplied by a caller must contain the pinned baseline version.
            with self.assertRaisesRegex(ValueError, "does not match expected 8.0.0"):
                psc.evaluate_compatibility(ROOT, "8.1.0", package_directory=cand_dir, baseline_package_directory=cand_dir)
            with self.assertRaisesRegex(ValueError, "does not match expected 8.1.0"):
                psc.evaluate_compatibility(ROOT, "8.1.0", package_directory=base_dir)

            # 2. Without baseline_package_directory: CPM transitive pins are NOT emitted as spurious additive noise
            rep_no_base = psc.evaluate_compatibility(ROOT, "8.1.0", package_directory=cand_dir)
            self.assertEqual(rep_no_base["status"], "pass", rep_no_base["errors"])
            self.assertEqual(
                [c for c in rep_no_base["additiveChanges"] if c["surfaceId"].startswith("nuget:")],
                [],
            )

            # 3. With baseline_package_directory: removing a transitive-pinned dep (ByteAether.Ulid) is caught as breaking
            _make_nupkg(
                cand_dir / "Hexalith.EventStore.Contracts.8.1.0.nupkg",
                "Hexalith.EventStore.Contracts",
                "8.1.0",
                tfm="net11.0",
                deps=("Hexalith.Commons.UniqueIds",),
                entries=(
                    ("lib/net11.0/Hexalith.EventStore.Contracts.dll", b"lib"),
                    ("buildTransitive/test.targets", b"<Project/>"),
                ),
            )
            rep_removed_pin = psc.evaluate_compatibility(
                ROOT, "8.1.0", package_directory=cand_dir, baseline_package_directory=base_dir
            )
            self.assertEqual(rep_removed_pin["status"], "fail")
            self.assertTrue(
                any(
                    c["surfaceId"] == "nuget:Hexalith.EventStore.Contracts" and "ByteAether.Ulid" in c["detail"]
                    for c in rep_removed_pin["breakingChanges"]
                ),
                rep_removed_pin["breakingChanges"],
            )

    # --- Extraction completeness controls (F3, F4, F5, F6) ---

    def test_constant_gateway_route_headers_problems_nested_actors_and_pubsub_extracted(self) -> None:
        http = self.baselines["http-endpoints.json"]["surfaces"]
        gw_paths = {(r["method"], r["path"]) for r in http["http:gateway-routes"]}
        # F3: ProjectionDeliveryMaintenanceScopeCatalog.Route + nested Task<ActionResult<T>> Gateway routes
        self.assertIn(
            ("POST", "/api/v1/admin/projections/platform/global-administrators/delivery-reconciliation"),
            gw_paths,
        )
        for nested_route in (
            ("PUT", "/api/v1/admin/storage/snapshot-policy"),
            ("DELETE", "/api/v1/admin/storage/snapshot-policy"),
            ("POST", "/api/v1/admin/storage/snapshot"),
            ("POST", "/api/v1/identity-history/read"),
        ):
            self.assertIn(nested_route, gw_paths)

        # C# 12 primary constructors on REST attributes captured & modification detected as breaking
        rest_attrs = self.baselines["rest-generator.json"]["surfaces"]["rest-generator:attributes"]
        for attr_name in ("RestApiAttribute", "RestQueryBindingAttribute", "RestRouteAttribute"):
            self.assertTrue(rest_attrs[attr_name]["constructors"], f"{attr_name} missing primary constructor")
        mod_cand = psc.extract_all_non_assembly_surfaces(ROOT)
        mod_cand["rest-generator.json"]["surfaces"]["rest-generator:attributes"]["RestRouteAttribute"][
            "constructors"
        ] = ["RestVerb verb"]
        ctor_changes = psc.compare_baselines(self.baselines, mod_cand, self.declared_ids)
        self.assertTrue(
            any(
                c.surface_id == "rest-generator:attributes"
                and c.classification == "breaking"
                and "RestRouteAttribute" in c.detail
                for c in ctor_changes
            ),
            ctor_changes,
        )

        # F4: Contracts/Problems/ URIs & ServiceDefaults/Client/Server headers
        problems = set(http["http:problem-details"])
        for expected_uri in (
            "https://hexalith.io/problems/crypto-shredding-workflow-conflict",
            "https://hexalith.io/problems/restored-backup-admission-conflict",
            "https://hexalith.io/problems/unreadable-protected-data",
        ):
            self.assertIn(expected_uri, problems)
        headers = set(http["http:headers"]["custom_hexalith_headers"])
        self.assertIn("X-Hexalith-Workload-Assertion", headers)
        self.assertIn("X-Hexalith-Bound-Stream-Read-Proof", headers)
        self.assertIn("X-Hexalith-Route-Catalog-Binding", headers)
        self.assertIn("X-Hexalith-Command-Admission", headers)
        self.assertIn("X-Hexalith-Authorization-Denial", headers)

        # F5: IDeletionConsumptionActor nested generic methods & Operations excluded
        actors = self.baselines["dapr-actors.json"]["surfaces"]
        self.assertNotIn("dapr:actor:IDeadLetterDrainActor", actors)
        del_methods = {m["name"] for m in actors["dapr:actor:IDeletionConsumptionActor"]["methods"]}
        for expected_method in (
            "ReadRegistrationOriginalAsync",
            "ReadReservationOriginalAsync",
            "ReadBlockOriginalAsync",
            "ReadActivationOriginalAsync",
        ):
            self.assertIn(expected_method, del_methods)

        # F6: CloudEvents 1.0 + DAPR pub/sub topic contracts
        wire = self.baselines["wire-envelopes.json"]["surfaces"]
        self.assertEqual(wire["wire:cloudevents"]["spec_version"], "1.0")
        self.assertIn("EventTypeName", wire["wire:cloudevents"]["type_binding"])
        self.assertEqual(wire["wire:pubsub-topics"]["default_pubsub_name"], "pubsub")
        self.assertEqual(wire["wire:pubsub-topics"]["default_dead_letter_topic_prefix"], "deadletter")
        self.assertIn(".events", wire["wire:pubsub-topics"]["aggregate_identity_pubsub_topic_expression"])

    # --- Non-optional appended record parameter control (F7) ---

    def test_appended_non_optional_record_parameter_is_breaking_optional_is_additive(self) -> None:
        base = {
            "kind": "record",
            "name": "SampleEnvelope",
            "primary_constructor_parameters": [
                {"name": "Id", "type": "string", "has_default": False},
            ],
            "public_properties": [{"name": "Id", "type": "string"}],
        }
        non_optional = copy.deepcopy(base)
        non_optional["primary_constructor_parameters"].append(
            {"name": "RequiredNew", "type": "string", "has_default": False}
        )
        non_optional["public_properties"].append({"name": "RequiredNew", "type": "string"})
        changes = psc._compare_record_or_enum_surface("wire:envelope:CommandEnvelope", base, non_optional)
        self.assertTrue(any(c.classification == "breaking" and "non-optional" in c.detail for c in changes), changes)

        optional = copy.deepcopy(base)
        optional["primary_constructor_parameters"].append(
            {"name": "OptionalNew", "type": "string?", "has_default": True}
        )
        optional["public_properties"].append({"name": "OptionalNew", "type": "string?"})
        opt_changes = psc._compare_record_or_enum_surface("wire:envelope:CommandEnvelope", base, optional)
        self.assertTrue(all(c.classification == "additive" for c in opt_changes), opt_changes)

    # --- Linked <Compile Include> + enum/interface [Obsolete] scanner (F8) ---

    def test_obsolete_scanner_detects_linked_files_and_enum_and_interface_members(self) -> None:
        with tempfile.TemporaryDirectory(prefix="psc-obsolete-") as td:
            repo = pathlib.Path(td)
            (repo / "tools").mkdir()
            (repo / "src/Hexalith.EventStore.LinkedHost").mkdir(parents=True)
            (repo / "src/Hexalith.EventStore.Pkg").mkdir(parents=True)
            (repo / "tools/release-packages.json").write_text(
                json.dumps(
                    {
                        "packages": [
                            {
                                "id": "Hexalith.EventStore.Pkg",
                                "project": "src/Hexalith.EventStore.Pkg/Hexalith.EventStore.Pkg.csproj",
                            }
                        ]
                    }
                ),
                encoding="utf-8",
            )
            (repo / "src/Hexalith.EventStore.Pkg/Hexalith.EventStore.Pkg.csproj").write_text(
                '<Project Sdk="Microsoft.NET.Sdk"><ItemGroup>'
                '<Compile Include="../Hexalith.EventStore.LinkedHost/**/*.cs" />'
                "</ItemGroup></Project>",
                encoding="utf-8",
            )
            (repo / "src/Hexalith.EventStore.Pkg/Contracts.cs").write_text(
                "namespace Hexalith.EventStore.Pkg;\n"
                "public enum SampleEnum { [Obsolete(\"Use NewVal()\")] OldVal = 0, NewVal = 1 }\n"
                "public interface ISample {\n"
                "  [Obsolete(\"Use NewMethod()\", true), System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]\n"
                "  void OldMethod();\n"
                "}\n"
                "public class SampleHost {\n"
                "  [Obsolete(\"Use SampleHost(string)\")] public SampleHost() {}\n"
                "  [Obsolete(\"Use ChangedV2\")] public event EventHandler? Changed;\n"
                "}\n",
                encoding="utf-8",
            )
            (repo / "src/Hexalith.EventStore.LinkedHost/Linked.cs").write_text(
                "namespace Hexalith.EventStore.LinkedHost;\n"
                "[Obsolete(\"Use ReplacementType\")] public sealed class LegacyLinkedType {}\n",
                encoding="utf-8",
            )
            obs_items = psc.extract_obsolete_symbols(repo)
            found = {item["symbol"]: item for item in obs_items}
            self.assertIn("Hexalith.EventStore.Pkg.SampleEnum.OldVal", found)
            self.assertEqual(found["Hexalith.EventStore.Pkg.SampleEnum.OldVal"]["message"], "Use NewVal()")
            self.assertIn("Hexalith.EventStore.Pkg.ISample.OldMethod", found)
            self.assertTrue(found["Hexalith.EventStore.Pkg.ISample.OldMethod"]["is_error"])
            self.assertIn("Hexalith.EventStore.Pkg.SampleHost..ctor", found)
            self.assertIn("Hexalith.EventStore.Pkg.SampleHost.Changed", found)
            self.assertIn("Hexalith.EventStore.LinkedHost.LegacyLinkedType", found)

            # Registry validation refuses undocumented obsolete symbols
            reg = dict(self.registry, proposals=[], deprecations=[])
            errors = psc.validate_proposal_registry(reg, self.declared_ids, obs_items)
            self.assertEqual(len(errors), 5)
            self.assertTrue(all("missing from" in error for error in errors), errors)

        # Newly added [Obsolete(..., true)] is classified as breaking on api:<pkg> and refused on minor release
        cand = psc.extract_all_non_assembly_surfaces(ROOT)
        cand["obsolete-symbols.json"]["surfaces"]["obsolete-symbols"].append(
            {
                "symbol": "Hexalith.EventStore.Contracts.Events.ErrorObsoleteSymbol",
                "package_id": "Hexalith.EventStore.Contracts",
                "file": "src/Hexalith.EventStore.Contracts/Events/ErrorObsoleteSymbol.cs",
                "message": "Removed in v9",
                "is_error": True,
            }
        )
        obs_changes = psc.compare_baselines(self.baselines, cand, self.declared_ids)
        breaking_ids = {c.surface_id for c in obs_changes if c.classification == "breaking"}
        self.assertIn("api:Hexalith.EventStore.Contracts", breaking_ids)
        _, minor_errs = psc.find_approved_proposals_for_surfaces(self.registry, "8.1.0", breaking_ids)
        self.assertTrue(minor_errs)

    # --- SemVer / Proposal / Non-waiver policy engine ---

    def test_semver_breaking_policy_enforces_major_and_approved_proposal_without_waivers(self) -> None:
        # Patch/minor refused even if proposal exists
        approved_reg = copy.deepcopy(self.registry)
        approved_reg["proposals"].append(
            {
                "proposal_id": "BCP-2026-0007",
                "status": "approved",
                "target_major": 9,
                "affected_surface_ids": ["http:gateway-routes"],
                "migration_path": "Switch callers from legacy route to replacement route.",
                "approval_pr_url": "https://github.com/Hexalith/Hexalith.EventStore/pull/700",
                "preserves_inventory": True,
                "preserves_evidence": True,
            }
        )
        self.assertEqual(psc.validate_proposal_registry(approved_reg, self.declared_ids, []), [])

        _, minor_errs = psc.find_approved_proposals_for_surfaces(approved_reg, "8.2.0", {"http:gateway-routes"})
        self.assertTrue(minor_errs)

        _, unapproved_major_errs = psc.find_approved_proposals_for_surfaces(self.registry, "9.0.0", {"http:gateway-routes"})
        self.assertTrue(unapproved_major_errs)

        # Target major 9 authorizes 9.0.0 and subsequent 10.0.0 against v10.0.0 baseline (8 < 9 <= 10),
        # but must fail once baseline advances to 9.0.0 (9 < 9 is False).
        used, ok_errs = psc.find_approved_proposals_for_surfaces(approved_reg, "9.0.0", {"http:gateway-routes"})
        self.assertEqual(ok_errs, [])
        self.assertEqual(used, ["BCP-2026-0007"])

        used_v10, ok_v10_errs = psc.find_approved_proposals_for_surfaces(approved_reg, "10.0.0", {"http:gateway-routes"})
        self.assertEqual(ok_v10_errs, [])
        self.assertEqual(used_v10, ["BCP-2026-0007"])

        _, stale_baseline_errs = psc.find_approved_proposals_for_surfaces(
            approved_reg, "10.0.0", {"http:gateway-routes"}, baseline_version="9.0.0"
        )
        self.assertTrue(stale_baseline_errs)

        # Future-major (target_major=10) must NEVER authorize an earlier major (9.0.0).
        future_reg = copy.deepcopy(self.registry)
        future_reg["proposals"].append(
            {
                "proposal_id": "BCP-2026-0008",
                "status": "approved",
                "target_major": 10,
                "affected_surface_ids": ["http:gateway-routes"],
                "migration_path": "Switch callers in v10.",
                "approval_pr_url": "https://github.com/Hexalith/Hexalith.EventStore/pull/800",
                "preserves_inventory": True,
                "preserves_evidence": True,
            }
        )
        _, future_on_v9_errs = psc.find_approved_proposals_for_surfaces(future_reg, "9.0.0", {"http:gateway-routes"})
        self.assertTrue(future_on_v9_errs)
        used_future_v10, ok_future_v10_errs = psc.find_approved_proposals_for_surfaces(
            future_reg, "10.0.0", {"http:gateway-routes"}
        )
        self.assertEqual(ok_future_v10_errs, [])
        self.assertEqual(used_future_v10, ["BCP-2026-0008"])

        # Baseline-or-older (target_major=8) must NEVER authorize post-v8 breaking changes.
        old_reg = copy.deepcopy(self.registry)
        old_reg["proposals"].append(
            {
                "proposal_id": "BCP-2026-0006",
                "status": "approved",
                "target_major": 8,
                "affected_surface_ids": ["http:gateway-routes"],
                "migration_path": "Legacy v8 change.",
                "approval_pr_url": "https://github.com/Hexalith/Hexalith.EventStore/pull/600",
                "preserves_inventory": True,
                "preserves_evidence": True,
            }
        )
        _, old_major_errs = psc.find_approved_proposals_for_surfaces(old_reg, "9.0.0", {"http:gateway-routes"})
        self.assertTrue(old_major_errs)

        # Draft proposal (even with matching target_major) must fail closed.
        draft_reg = copy.deepcopy(future_reg)
        draft_reg["proposals"][-1]["status"] = "draft"
        _, draft_errs = psc.find_approved_proposals_for_surfaces(draft_reg, "10.0.0", {"http:gateway-routes"})
        self.assertTrue(draft_errs)

        # Proposal attempting waiver fails closed
        waiver_reg = copy.deepcopy(approved_reg)
        waiver_reg["proposals"][0]["waives_evidence"] = True
        waiver_errs = psc.validate_proposal_registry(waiver_reg, self.declared_ids, [])
        self.assertTrue(any("forbidden waiver" in e for e in waiver_errs), waiver_errs)

    # --- AC4 guards (F10) ---

    def test_ac4_guards_catch_silent_tcp_reinterpretation_unapproved_migrated_and_new_lookup_source(self) -> None:
        # 1. General LookupSource extraction detects arbitrary new literal
        sample_cs = (
            'return new DaprActorInstanceState(a, b, c, d, e, s, o, st, '
            'cond ? "CustomNewLookupSource" : "RemoteOwnerSidecarActorStateApi", msg);'
        )
        extracted_sources = psc._extract_lookup_source_literals(sample_cs)
        self.assertIn("CustomNewLookupSource", extracted_sources)
        self.assertIn("RemoteOwnerSidecarActorStateApi", extracted_sources)

        # 2. Silent tcp reinterpretation (endpoint_name == "tcp" & uses_stackexchange_redis == False) refused
        live_silent_tcp = copy.deepcopy(psc.extract_ac4_live_state(ROOT))
        live_silent_tcp["ac4-stream-reader"]["uses_stackexchange_redis"] = False
        live_silent_tcp["ac4-stream-reader"]["endpoint_name"] = "tcp"
        res_tcp = psc.validate_ac4_classification(ROOT, self.ac4, self.registry, "9.0.0", live_state=live_silent_tcp)
        self.assertEqual(res_tcp["status"], "fail")
        self.assertTrue(any("silent-endpoint-reinterpretation" in e for e in res_tcp["errors"]), res_tcp["errors"])

        # 3. migrated-approved with empty deltas MUST still fail without an approved SemVer-major proposal
        migrated_ac4 = copy.deepcopy(self.ac4)
        migrated_ac4["surfaces"]["ac4-stream-reader"]["status"] = "migrated-approved"
        res_mig = psc.validate_ac4_classification(ROOT, migrated_ac4, self.registry, "9.0.0")
        self.assertEqual(res_mig["status"], "fail")
        self.assertTrue(any("migrated-approved" in e for e in res_mig["errors"]), res_mig["errors"])

        # 3b. migrated-approved WITH an approved SemVer-major proposal MUST STILL refuse if forbidden legacy paths remain!
        approved_ac4_reg = copy.deepcopy(self.registry)
        approved_ac4_reg["proposals"].append(
            {
                "proposal_id": "BCP-2026-0711",
                "status": "approved",
                "target_major": 9,
                "affected_surface_ids": ["ac4-stream-reader", "ac4-admin-actor-lookup"],
                "migration_path": "Use owning-actor readback and remove Redis/private-key fallback.",
                "approval_pr_url": "https://github.com/Hexalith/Hexalith.EventStore/pull/711",
                "preserves_inventory": True,
                "preserves_evidence": True,
            }
        )
        res_sr_legacy = psc.validate_ac4_classification(ROOT, migrated_ac4, approved_ac4_reg, "9.0.0")
        self.assertEqual(res_sr_legacy["status"], "fail")
        self.assertTrue(
            any("uses_stackexchange_redis is still True" in e and "scans_actor_keys is still True" in e for e in res_sr_legacy["errors"]),
            res_sr_legacy["errors"],
        )

        migrated_admin_ac4 = copy.deepcopy(self.ac4)
        migrated_admin_ac4["surfaces"]["ac4-admin-actor-lookup"]["status"] = "migrated-approved"
        live_with_legacy_admin = copy.deepcopy(psc.extract_ac4_live_state(ROOT))
        live_with_legacy_admin["ac4-admin-actor-lookup"]["has_private_actor_key_fallback"] = True
        res_admin_legacy = psc.validate_ac4_classification(
            ROOT, migrated_admin_ac4, approved_ac4_reg, "9.0.0", live_state=live_with_legacy_admin
        )
        self.assertEqual(res_admin_legacy["status"], "fail")
        self.assertTrue(
            any("has_private_actor_key_fallback is still True" in e for e in res_admin_legacy["errors"]),
            res_admin_legacy["errors"],
        )

        # 3c. The approved baseline migration is retained. A v10 proposal cannot authorize a v9 change.
        res_v8_ac4 = psc.validate_ac4_classification(ROOT, self.ac4, self.registry, "8.0.0")
        self.assertEqual(res_v8_ac4["errors"], [], res_v8_ac4["errors"])
        self.assertEqual(res_v8_ac4["surfaces"]["ac4-admin-actor-lookup"], "migrated-approved")

        future_ac4_reg = copy.deepcopy(self.registry)
        future_ac4_reg["proposals"].append(
            {
                "proposal_id": "BCP-2026-0811",
                "status": "approved",
                "target_major": 10,
                "affected_surface_ids": ["ac4-stream-reader"],
                "migration_path": "Migrate stream reader in v10.",
                "approval_pr_url": "https://github.com/Hexalith/Hexalith.EventStore/pull/811",
                "preserves_inventory": True,
                "preserves_evidence": True,
            }
        )
        live_migrated_sr = copy.deepcopy(psc.extract_ac4_live_state(ROOT))
        live_migrated_sr["ac4-stream-reader"]["uses_stackexchange_redis"] = False
        live_migrated_sr["ac4-stream-reader"]["scans_actor_keys"] = False
        live_migrated_sr["ac4-stream-reader"]["endpoint_name"] = "eventstore-owner"
        res_future_ac4_v9 = psc.validate_ac4_classification(
            ROOT, migrated_ac4, future_ac4_reg, "9.0.0", live_state=live_migrated_sr
        )
        self.assertEqual(res_future_ac4_v9["status"], "fail")
        self.assertTrue(
            any("ac4-stream-reader" in e for e in res_future_ac4_v9["errors"]),
            res_future_ac4_v9["errors"],
        )

        # 4. AC4 descriptor bindings snapshot includes TestEnvironmentDescriptorReader & HXT101-HXT110
        desc_snap = self.ac4["surfaces"]["ac4-descriptor-bindings"]["baseline_snapshot"]
        self.assertEqual(desc_snap["descriptor_schema"], "hexalith.test-environment.v1")
        self.assertEqual(desc_snap["policy_id"], "hexalith.platform.candidate-and-attachment-policy.v1")
        for code in [f"HXT{n}" for n in range(101, 111)]:
            self.assertIn(code, desc_snap["error_codes"])
        self.assertTrue(any("TestEnvironmentDescriptorReader.ReadDescriptor" in m for m in desc_snap["public_methods"]))
        self.assertTrue(any("TestEnvironmentDescriptorReader.ReadFromEnvironment" in m for m in desc_snap["public_methods"]))

    # --- Admin.Cli --version / --help verification (F12) ---

    def test_admin_cli_version_mismatch_and_missing_command_refused(self) -> None:
        consumer_mod = _load_consumer_validator()
        full_help = (
            "Commands:\n"
            "  health      Check health\n"
            "  stream      Manage streams\n"
            "  projection  Manage projections\n"
            "  tenant      Manage tenants\n"
            "  snapshot    Manage snapshots\n"
            "  backup      Manage backups\n"
            "  config      Manage config\n"
        )
        consumer_mod.verify_admin_cli_output("8.1.0\n", full_help, "8.1.0")
        consumer_mod.verify_admin_cli_output("8.1.0+abcdef1234\n", full_help, "8.1.0")

        with self.assertRaisesRegex(ValueError, "reported '0.0.0'"):
            consumer_mod.verify_admin_cli_output("0.0.0\n", full_help, "8.1.0")

        with self.assertRaisesRegex(ValueError, "missing required subcommands: config"):
            consumer_mod.verify_admin_cli_output("8.1.0\n", full_help.replace("config", "other"), "8.1.0")

    def test_consumer_refuses_unsupported_transitive_eventstore_package(self) -> None:
        consumer = _load_consumer_validator()
        with tempfile.TemporaryDirectory() as td:
            root = pathlib.Path(td)
            (root / "obj").mkdir()
            (root / "packages/hexalith.eventstore.client/8.1.0").mkdir(parents=True)
            (root / "packages/hexalith.eventstore.contracts/8.0.0-preview.1").mkdir(parents=True)
            (root / "obj/project.assets.json").write_text(json.dumps({"libraries": {
                "Hexalith.EventStore.Client/8.1.0": {"type": "package"},
                "Hexalith.EventStore.Contracts/8.0.0-preview.1": {"type": "package"},
            }}), encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "compatibility floor"):
                consumer.assert_assets_use_packages(root / "App.csproj", "Hexalith.EventStore.Client", "8.1.0")

    def test_consumer_assets_guard_refuses_project_references_and_accepts_packages(self) -> None:
        consumer_mod = _load_consumer_validator()
        with tempfile.TemporaryDirectory(prefix="psc-consumer-assets-") as td:
            project_dir = pathlib.Path(td)
            obj_dir = project_dir / "obj"
            obj_dir.mkdir()
            project_path = project_dir / "PackageConsumer.csproj"
            assets_path = obj_dir / "project.assets.json"

            assets_path.write_text(
                json.dumps({"libraries": {"Hexalith.EventStore.Contracts/8.1.0": {"type": "package"}}}),
                encoding="utf-8",
            )
            with self.assertRaisesRegex(ValueError, "outside isolated consumer packages folder"):
                consumer_mod.assert_assets_use_packages(project_path, "Hexalith.EventStore.Contracts", "8.1.0")

            (project_dir / "packages" / "hexalith.eventstore.contracts" / "8.1.0").mkdir(parents=True)
            self.assertEqual(
                consumer_mod.assert_assets_use_packages(project_path, "Hexalith.EventStore.Contracts", "8.1.0"),
                0,
            )

            assets_path.write_text(
                json.dumps(
                    {
                        "libraries": {
                            "Hexalith.EventStore.Contracts/8.1.0": {"type": "package"},
                            "Hexalith.EventStore.Client/8.1.0": {"type": "project"},
                        }
                    }
                ),
                encoding="utf-8",
            )
            with self.assertRaisesRegex(ValueError, "project references instead of packages"):
                consumer_mod.assert_assets_use_packages(project_path, "Hexalith.EventStore.Contracts", "8.1.0")


if __name__ == "__main__":
    unittest.main()
