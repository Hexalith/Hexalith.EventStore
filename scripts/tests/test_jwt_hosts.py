"""Behavior checks for receiver discovery and startup fingerprint verification."""

import json
import runpy
import tempfile
import unittest
from pathlib import Path

checker = runpy.run_path(str(Path(__file__).resolve().parents[1] / "verify-jwt-hosts.py"))


class HostDiscoveryTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)

    def test_new_web_host_even_without_controllers_is_rejected(self):
        project = self.root / "applications" / "future" / "nested"
        project.mkdir(parents=True)
        (project / "Future.csproj").write_text('<Project Sdk="Microsoft.NET.Sdk.Web"/>')
        (project / "Program.cs").write_text('// services.AddEventStoreHumanBearer();')
        hosts, errors = checker["discover"](self.root)
        self.assertEqual({"Future"}, hosts)
        self.assertEqual(["Future has no shared JWT registration"], errors)

    def test_worker_binding_jwt_and_local_validator_are_detected(self):
        (self.root / "Worker.csproj").write_text('<Project><PropertyGroup><OutputType>Exe</OutputType></PropertyGroup></Project>')
        (self.root / "Receiver.cs").write_text("services.AddAuthentication().AddJwtBearer();")
        self.assertEqual(({"Worker"}, ["Worker has no shared JWT registration"]), checker["discover"](self.root))
        (self.root / "Receiver.cs").write_text("services.AddEventStoreHumanBearer(); handler.ValidateTokenAsync(token, options);")
        self.assertEqual(({"Worker"}, ["Receiver.cs contains an unregistered JWT validator"]), checker["discover"](self.root))

    def test_indirect_workload_registrations_are_discovered(self):
        (self.root / "Worker.csproj").write_text('<Project><PropertyGroup><OutputType>Exe</OutputType></PropertyGroup></Project>')
        for method in ("AddEventStoreWorkloadScheme", "AddEventStoreRouteCatalog"):
            (self.root / "Receiver.cs").write_text(f"services.{method}();")
            self.assertIn("Worker", checker["discover"](self.root)[0])

    def test_emitted_controller_host_discovery_does_not_depend_on_file_name(self):
        project = self.root / "tests" / "NewFixture"
        project.mkdir(parents=True)
        (project / "NewFixture.csproj").write_text("<Project />")
        (project / "Bootstrap.cs").write_text("services.AddControllers().AddApplicationPart(emitted.Assembly); await app.StartAsync();")
        self.assertEqual(({"NewFixture"}, ["Bootstrap.cs does not install the shared JWT receiver"]),
                         checker["generated_fixtures"](self.root))

    def test_workers_using_inventory_and_custom_web_hosts_are_discovered(self):
        (self.root / "Worker.csproj").write_text('<Project><PropertyGroup><OutputType>Exe</OutputType></PropertyGroup></Project>')
        for method in ("AddEventStoreJwtInventory", "ConfigureWebHost", "UseHttpSys"):
            (self.root / "Receiver.cs").write_text(f"services.{method}();")
            self.assertIn("Worker", checker["discover"](self.root)[0])

    def test_actual_generated_hosts_have_shared_receivers(self):
        fixtures, failures = checker["generated_fixtures"](checker["ROOT"])
        self.assertEqual([], failures)
        expected = {name for name in json.loads(checker["INVENTORY"].read_text())["hosts"] if name.endswith(".Tests")}
        self.assertEqual(expected, fixtures)

    def test_missing_and_mismatched_runtime_profiles_fail(self):
        inventory = json.loads(checker["INVENTORY"].read_text())
        inventory["hosts"] = {"Example": ["human-bearer"]}
        policy = inventory["profiles"]["human-bearer"]
        line = f'JWT host Example mode Development-symmetric contract v1 {inventory["contract"]} scheme/profile Bearer/human-bearer profile/config {policy}/{"a" * 64}'
        pins = {"Example/Development-symmetric/Bearer/human-bearer": "a" * 64}
        self.assertEqual([], checker["verify_reports"]([line], inventory, pins))
        for change in (line[:-1] + "b", line.replace("Bearer", "Other"), line.replace("Development", "Staging")):
            self.assertTrue(checker["verify_reports"]([line, change], inventory, pins))
        for lines in ([], [line.replace(policy, "other")], [line.replace("v1", "v2")], [line[:-1]], [line, line.replace("Example", "Missing")]):
            self.assertTrue(checker["verify_reports"](lines, inventory, pins))

    def test_actual_eventstore_receivers_match_the_catalog(self):
        hosts, failures = checker["discover"](checker["ROOT"])
        catalog = json.loads(checker["INVENTORY"].read_text())["hosts"]
        self.assertEqual([], failures)
        expected = {name for name in catalog if name.startswith("Hexalith.EventStore") and not name.endswith(".Tests")}
        self.assertEqual(expected, hosts)


if __name__ == "__main__":
    unittest.main()
