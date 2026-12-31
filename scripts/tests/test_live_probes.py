"""Verify exact Tenants inventories across source and package-backed hosts."""

import json
import unittest
from unittest.mock import patch

from scripts import verify_live_probes as probes


def numbered(count):
    return {f"dependency-{i}" for i in range(1, count + 1)}


class LiveProbes(unittest.TestCase):
    def test_package_flags_are_mutually_exclusive(self):
        with patch("sys.argv", ["verify_live_probes.py", "--tenants-76", "--tenants-81"]), \
                patch("sys.stderr"), patch.object(probes.subprocess, "check_output") as describe:
            with self.assertRaises(SystemExit) as error:
                probes.main()
            self.assertEqual(error.exception.code, 2)
            describe.assert_not_called()

    def check_host(self, name, sdk, ready, overall):
        app = {
            "urls": [{"name": scheme, "url": f"{scheme}://localhost:5000"} for scheme in ("http", "https")],
            "healthReports": {f"{name}_http_/ready_200_check": {}},
            "healthStatus": "Unhealthy",
        }

        def report(keys):
            entry = {"status": "Unhealthy", "reason": "unavailable", "duration": "00:00:00"}
            return 503, json.dumps({"status": "Unhealthy", "results": dict.fromkeys(keys, entry)}).encode()

        responses = [(200, b"Healthy"), report(ready), report(overall), (401, b"")]
        with patch.object(probes, "verify_sidecar"), patch.object(probes, "request", side_effect=responses), \
                patch("builtins.print"):
            probes.verify(name, {name: app}, None, False, sdk)

    def test_exact_package_inventories(self):
        for sdk, name, count in (("8.1.0", "tenants", 4), ("8.1.0", "tenants-api", 2),
                                 ("7.6.0", "tenants", 3), ("7.6.0", "tenants-api", 1)):
            with self.subTest(sdk=sdk, name=name):
                self.check_host(name, sdk, numbered(count), numbered(count + 1))
                with self.assertRaisesRegex(ValueError, "dependency inventory"):
                    self.check_host(name, sdk, numbered(count + 1), numbered(count + 1))
                with self.assertRaisesRegex(ValueError, "dependency inventory"):
                    self.check_host(name, sdk, numbered(count), numbered(count))
                with self.assertRaisesRegex(ValueError, "dependency inventory"):
                    self.check_host(name, sdk, numbered(count - 1) | {"unknown"}, numbered(count + 1))

    def test_source_and_package_checks_are_distinct(self):
        ready = {"jwt-contract", "dependency-1"}
        self.check_host("tenants-api", None, ready, ready | {"self"})
        with self.assertRaisesRegex(ValueError, "dependency inventory"):
            self.check_host("tenants-api", None, numbered(2), numbered(3))
        with self.assertRaisesRegex(ValueError, "dependency inventory"):
            self.check_host("tenants-api", "8.1.0", ready, ready | {"self"})
