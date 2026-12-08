"""Loop 8 verifier boundaries. These do not execute a role or a native container."""
import importlib.util
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch

SPEC = importlib.util.spec_from_file_location('ext_protection_1_loop8', Path(__file__).parents[1] / 'ext_protection_1.py')
v = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(v)
ROOT = Path(__file__).parents[2]


class Loop8VerifierTests(unittest.TestCase):
    def test_role_credential_matches_the_http_authorization_limit(self):
        accepted = 'A' * 8185
        self.assertEqual(accepted, v.validate_role_credential(accepted))
        self.assertEqual(8192, len(('Bearer' + ' ') + accepted))
        for rejected in ('A' * 8186, 'bad\nvalue', 'has space', 'café'):
            with self.subTest(rejected=rejected[:12]), self.assertRaisesRegex(v.Blocked, 'CREDENTIAL_REFERENCE_NOT_INSTALLED'):
                v.validate_role_credential(rejected)

    def test_executed_producer_original_requires_the_emitted_safe_request(self):
        original = json.loads((Path(__file__).parent / 'fixtures' / 'p36-operation-producer-original.json').read_text())
        vector = ROOT.parent / 'platform' / 'docs' / 'implementation' / 'ext-protection-1-loop7' / 'verification' / 'recovery-vectors' / 'P36.json'
        if vector.is_file():
            self.assertEqual(original, json.loads(vector.read_text())['observation']['operationProducerOriginals'][0])
        expected = {'operationId': original['OperationId'], 'requestSha256': original['RequestSha256']}
        v.require_executed_operation_producer(original, expected, original['BindingDigest'], original['AttemptId'], original['Producer'])
        missing = {key: value for key, value in original.items() if key != 'SafeRequest'}
        with self.assertRaisesRegex(v.Failed, 'OPERATION_PRODUCER_ORIGINAL_SCHEMA_INVALID'):
            v.require_executed_operation_producer(missing, expected, original['BindingDigest'], original['AttemptId'], original['Producer'])

    def test_qualification_platform_root_prefers_the_declared_submodule(self):
        self.assertEqual((ROOT / 'references' / 'Hexalith.Platform').resolve(), v.qualification_platform_root(ROOT).resolve())
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory) / 'eventstore'
            sibling = Path(directory) / 'platform' / 'src' / 'Hexalith.Platform.Protection.Qualification.Executor'
            sibling.mkdir(parents=True)
            (sibling / 'Hexalith.Platform.Protection.Qualification.Executor.csproj').write_text('<Project />')
            self.assertEqual((Path(directory) / 'platform').resolve(), v.qualification_platform_root(root).resolve())
            (sibling / 'Hexalith.Platform.Protection.Qualification.Executor.csproj').unlink()
            with self.assertRaisesRegex(v.Blocked, 'QUALIFICATION_PLATFORM_CHECKOUT_MISSING'):
                v.qualification_platform_root(root)

    def test_bounded_subprocess_rejects_oversized_stdout_and_stderr_before_completion(self):
        exact = v.bounded_subprocess_run(
            [sys.executable, '-c', 'import sys; sys.stdout.buffer.write(b"a" * 16); sys.stderr.buffer.write(b"b" * 16)'],
            timeout=5, max_stdout=16, max_stderr=16,
        )
        self.assertEqual(b'a' * 16, exact.stdout)
        self.assertEqual(b'b' * 16, exact.stderr)

        for stream, code in (
            ('stdout', 'import sys; sys.stdout.buffer.write(b"a" * 1024)'),
            ('stderr', 'import sys; sys.stderr.buffer.write(b"b" * 1024)'),
        ):
            with self.subTest(stream=stream), self.assertRaisesRegex(v.SubprocessOutputExceeded, stream):
                v.bounded_subprocess_run([sys.executable, '-c', code], timeout=5, max_stdout=64, max_stderr=64)

        with tempfile.TemporaryDirectory() as directory:
            temp = Path(directory)
            executable = temp / 'role'
            executable.write_text('#!/bin/sh\nexit 0\n', encoding='utf-8')
            anchor = temp / 'anchor.pem'
            anchor.write_text('anchor', encoding='utf-8')
            manifest = temp / 'manifest.json'
            manifest.write_bytes(v.canonical({'dotnetHost': '/usr/bin/dotnet'}))
            config = {
                'executable': str(executable), 'executableSha256': v.digest(executable.read_bytes()),
                'publicAnchorFile': str(anchor), 'publicAnchorSha256': v.digest(anchor.read_bytes()),
                'credentialReference': 'env:EXT_PROTECTION_ROLE_TEST', 'identity': 'role-id',
                'installationManifest': str(manifest), 'installationManifestSha256': v.digest(manifest.read_bytes()),
            }
            role = v.Role('executor', config, 'binding', temp, {'path': str(executable), 'sha256': config['executableSha256']}, [], {}, trust_snapshot=type('Trust', (), {'recheck_pins': lambda self, budget: None})())
            with patch.dict(os.environ, {'EXT_PROTECTION_ROLE_TEST': 'secret-value'}), \
                 patch.object(v, 'pinned_file', return_value=executable), \
                 patch.object(v, 'revalidate_installation', return_value={str(temp / 'protection-role.executor.json'): '0' * 64}), \
                 patch.object(v, 'bounded_subprocess_run', side_effect=v.SubprocessOutputExceeded('stderr')), \
                 self.assertRaisesRegex(v.Blocked, 'ROLE_RESULT_UNCERTAIN'):
                role.request({'operationId': 'op-1'})


if __name__ == '__main__':
    unittest.main()
