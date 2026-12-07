"""Focused packet boundary tests requiring no running services."""

import json
from pathlib import Path
import tempfile
import unittest
import xml.etree.ElementTree as ET

import retain


class RetentionTests(unittest.TestCase):
    def test_case_retains_identity_and_inventory_but_not_raw_values(self):
        raw = {
            "Error": "System.InvalidOperationException: must not leave the private workspace",
            "Measurements": {
                "activation-refusal": "{}",
                "inventory:tenant-a:counter:fixture": "{}",
                "signed-query#2": "sensitive signature",
                "http-get:http://127.0.0.1:123/route": "body",
            },
        }
        kept = retain.safe_case(raw)
        self.assertEqual(set(kept["Measurements"]), {"activation-refusal", "inventory:tenant-a:counter:fixture"})
        self.assertTrue(kept["Error"].startswith("System.InvalidOperationException [sha256:"))
        self.assertNotIn("must not leave", kept["Error"])

    def test_native_report_structure_and_catalog_files_only(self):
        with tempfile.TemporaryDirectory() as directory:
            base = Path(directory)
            scratch = base / "scratch"
            invocation = scratch / "invocations/p1r-abc"
            catalog = invocation / "catalog/abc"
            catalog.mkdir(parents=True)
            out = base / "receipt"
            out.mkdir()
            (scratch / "native.xml").write_text(
                '<assemblies><assembly name="/scratch/probe.dll" total="1" failed="1" skipped="0" not-run="0" user="other">'
                '<collection total="1" failed="1"><test method="fixture" result="Fail"><failure exception-type="Error">'
                '<message>token-or-raw-body</message></failure></test></collection></assembly></assemblies>',
                encoding="utf-8",
            )
            (catalog / "persisted-readback.json").write_text("{}", encoding="utf-8")
            (catalog / "custom.json").write_text("raw-secret", encoding="utf-8")
            (invocation / "source-invocation.json").write_text(json.dumps({"observations": []}), encoding="utf-8")
            retain.retain(scratch, out)
            parsed = ET.parse(out / "native.xml")
            assembly = parsed.find("assembly")
            self.assertEqual(assembly.attrib, {"name": "probe.dll", "total": "1", "failed": "1", "skipped": "0", "not-run": "0"})
            self.assertNotIn("token-or-raw-body", (out / "native.xml").read_text())
            self.assertTrue((out / "invocations/p1r-abc/catalog/abc/persisted-readback.json").is_file())
            self.assertFalse((out / "invocations/p1r-abc/catalog/abc/custom.json").exists())
