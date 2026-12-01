"""Component fixtures preserve local defaults and the workflow's Release/package policy."""
import importlib
from contextlib import ExitStack
import os
from pathlib import Path
import subprocess
import unittest
import xml.etree.ElementTree as ET
from unittest.mock import patch

if __package__:
    from .ext_protection_component_build import build_settings
else:
    from ext_protection_component_build import build_settings

ROOT = Path(__file__).resolve().parents[2]
CASES = (
    ('source_p13', 'SourceContainmentEvidenceTests'),
    ('source_p34', 'SourcePostActivationEvidenceTests'),
    ('source_snapshot', 'SourceSnapshotEmissionTests'),
    ('producer_originals', 'ProducerOriginalTests'),
    ('loop7_recovery', 'ActualNativeRecoveryEvidenceTests'),
    ('loop7_installation', 'ShippedRoleClosureTests'),
)


class ComponentBuildPolicyTests(unittest.TestCase):
    def fixture(self, module_name, class_name):
        name = 'test_ext_protection_1_' + module_name
        module = importlib.import_module('.' + name, __package__) if __package__ else importlib.import_module(name)
        return getattr(module, class_name)

    def component_paths(self, fixture):
        stack = ExitStack()
        if fixture.__name__ == 'ShippedRoleClosureTests':
            verifier = fixture.setUpClass.__func__.__globals__['v']
            stack.enter_context(patch.object(verifier, 'qualification_platform_root', return_value=ROOT / 'references/Hexalith.Platform'))
            stack.enter_context(patch('shutil.which', return_value='/test/dotnet'))
            stack.enter_context(patch.object(Path, 'glob', return_value=[Path('/test/packs/Microsoft.NETCore.App.Host.linux-x64/11.0.100/runtimes/linux-x64/native/apphost')]))
        return stack

    def assert_component_build(self, environment, configuration, references):
        for module_name, class_name in CASES:
            fixture = self.fixture(module_name, class_name)
            with self.subTest(component=module_name), self.component_paths(fixture), patch.dict(os.environ, environment, clear=True), \
                 patch('subprocess.run', return_value=subprocess.CompletedProcess([], 1, 'captured-build', '')) as run:
                try:
                    with self.assertRaisesRegex(AssertionError, 'captured-build'):
                        fixture.setUpClass()
                    args = run.call_args.args[0]
                    self.assertEqual(args[args.index('-c') + 1], configuration)
                    self.assertIn('-p:UseHexalithProjectReferences=' + references, args)
                    runtime_props = '-p:CustomAfterMicrosoftCommonProps=' + str(ROOT / 'tools/tests/ext_protection_component_runtime.props')
                    self.assertEqual(runtime_props in args, references == 'false')
                    self.assertEqual(run.call_args.kwargs['env'], environment)
                finally:
                    fixture.doClassCleanups()

    def test_all_components_honor_release_package_policy_without_scrubbing_ci(self):
        explicit = {'EXT_PROTECTION_INTEROP_CONFIGURATION': 'Release',
                    'EXT_PROTECTION_INTEROP_PROJECT_REFERENCES': 'false'}
        for overrides in ({}, {'EXT_PROTECTION_INTEROP_CONFIGURATION': 'Release'},
                          {'EXT_PROTECTION_INTEROP_PROJECT_REFERENCES': 'false'}, explicit):
            with self.subTest(overrides=overrides):
                self.assert_component_build({'CI': 'true', **overrides}, 'Release', 'false')

    def test_ci_flag_handles_msbuild_normalization_and_collisions(self):
        for environment in (
            {'ci': 'true'},
            {'CI': ' TrUe '},
            {'CI': 'false', 'ci': 'true'},
            {'CI': 'true', 'ci': 'false'},
        ):
            with self.subTest(environment=environment), patch.object(os, 'environ', environment):
                self.assertEqual(build_settings(), ('Release', 'false', environment))

    def test_local_source_debug_defaults_are_preserved(self):
        self.assert_component_build({}, 'Debug', 'true')
        self.assert_component_build({'CI': 'false'}, 'Debug', 'true')

    def test_local_explicit_release_package_selection_is_preserved(self):
        self.assert_component_build({'EXT_PROTECTION_INTEROP_CONFIGURATION': 'Release',
                                     'EXT_PROTECTION_INTEROP_PROJECT_REFERENCES': 'false'}, 'Release', 'false')

    def test_target_path_query_retains_configuration_and_every_effective_build_property(self):
        for module_name, class_name in (CASES[2], CASES[3]):
            fixture = self.fixture(module_name, class_name)
            with self.subTest(component=module_name), patch.dict(os.environ, {
                'CI': 'true', 'EXT_PROTECTION_INTEROP_CONFIGURATION': 'Release',
                'EXT_PROTECTION_INTEROP_PROJECT_REFERENCES': 'false',
                'HexalithCommonsRoot': '/owner path/commons', 'HexalithTenantsBasePath': '/owner path/tenants'}, clear=True), \
                 patch('subprocess.run', side_effect=[subprocess.CompletedProcess([], 0, '', ''),
                    subprocess.CompletedProcess([], 0, '/missing-component.dll', '')]) as run:
                try:
                    with self.assertRaisesRegex(AssertionError, 'Owning component project must report its built TargetPath'):
                        fixture.setUpClass()
                    build, query = (call.args[0] for call in run.call_args_list)
                    self.assertIn('-p:Configuration=Release', query)
                    self.assertIn('-getProperty:TargetPath', query)
                    for argument in build:
                        if argument.startswith('-p:'):
                            self.assertIn(argument, query)
                    self.assertEqual(run.call_args_list[0].kwargs['env'], run.call_args_list[1].kwargs['env'])
                finally:
                    fixture.doClassCleanups()

    def test_package_probe_runtime_matches_current_role_verifier(self):
        fixture = self.fixture(*CASES[-1])
        verifier = fixture.setUpClass.__func__.__globals__['v']
        framework = ET.parse(ROOT / 'tools/tests/ext_protection_component_runtime.props').findtext('PropertyGroup/TargetFramework')
        self.assertEqual(framework, f'net{verifier.ROLE_RUNTIME_MAJOR}.0')

    def test_invalid_component_policy_fails_before_building(self):
        for module_name, class_name in CASES:
            for configuration, references in (('Checked', 'false'), ('Release', 'yes')):
                fixture = self.fixture(module_name, class_name)
                with self.subTest(component=module_name, configuration=configuration, references=references), \
                     patch.dict(os.environ, {'EXT_PROTECTION_INTEROP_CONFIGURATION': configuration,
                         'EXT_PROTECTION_INTEROP_PROJECT_REFERENCES': references}, clear=True), patch('subprocess.run') as run:
                    try:
                        with self.assertRaisesRegex(ValueError, 'Invalid offline interop build configuration'):
                            fixture.setUpClass()
                        run.assert_not_called()
                    finally:
                        fixture.doClassCleanups()

    def test_ci_rejects_debug_or_source_overrides_before_building(self):
        for module_name, class_name in CASES:
            fixture = self.fixture(module_name, class_name)
            for overrides in ({'EXT_PROTECTION_INTEROP_CONFIGURATION': 'Debug'},
                              {'EXT_PROTECTION_INTEROP_PROJECT_REFERENCES': 'true'}):
                with self.subTest(component=module_name, overrides=overrides), \
                     patch.dict(os.environ, {'CI': 'true', **overrides}, clear=True), patch('subprocess.run') as run:
                    try:
                        with self.assertRaisesRegex(ValueError, 'CI requires Release assets and package references'):
                            fixture.setUpClass()
                        run.assert_not_called()
                    finally:
                        fixture.doClassCleanups()


if __name__ == '__main__':
    unittest.main()
