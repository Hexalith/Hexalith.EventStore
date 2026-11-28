"""Validate readiness producer output and malformed variants with the existing Draft 2020-12 development tool."""

import copy
import json
import unittest

from jsonschema import Draft202012Validator
import test_phase_4_transition as T


class ReadinessSchemaTests(unittest.TestCase):
    def test_gate_keys_and_passing_decision_assurance(self):
        fixture = T.TransitionTests()
        self.addCleanup(fixture.doCleanups)
        fixture.setUp()
        fixture.prepare_readiness()
        fixture.install_synthetic_owners()
        schema = json.loads((T.ROOT / 'tools/phase-4-transition.schema.json').read_text())
        Draft202012Validator.check_schema(schema)
        validator = Draft202012Validator(schema)
        candidate = fixture.readiness_cli()
        fixture.artifact(candidate)
        ready = fixture.readiness_cli('consume')
        for document in (fixture.request, candidate, ready):
            validator.validate(document)
        boundary = copy.deepcopy(candidate)
        files = boundary['binding']['inputs']
        for i in range(len(files), 212):
            files.append({'path': f'boundary/{i}', 'sha256': 'a' * 64})
        validator.validate(boundary)
        files.append({'path': 'boundary/overflow', 'sha256': 'b' * 64})
        self.assertFalse(validator.is_valid(boundary))
        missing_owner = copy.deepcopy(fixture.request)
        del missing_owner['readiness']['gates']['G-STATUS-ID']['owner_request']
        self.assertFalse(validator.is_valid(missing_owner))
        wrong_owner = copy.deepcopy(fixture.request)
        wrong_owner['readiness']['gates']['G-STATUS-ID']['owner_request'] = wrong_owner['readiness']['gates']['G-TENANT']['owner_request']
        self.assertFalse(validator.is_valid(wrong_owner))
        for source in (candidate, ready):
            wrong_gate = copy.deepcopy(source)
            wrong_gate['binding']['readiness']['gates']['G-BASELINE']['gate'] = 'G-NFR18'
            self.assertFalse(validator.is_valid(wrong_gate))
        for key in ('required_level', 'achieved_level', 'downstream_minimum'):
            with self.subTest(key=key):
                self.assertFalse(validator.is_valid(dict(ready, **{key: 'none'})))
                self.assertFalse(validator.is_valid(dict(ready, **{key: 'independent'})))

    def test_status_link_claim_and_authenticated_result_are_closed(self):
        import phase_4_status_id_fixture as F
        import phase_4_gate_decision as D
        fixture = T.TransitionTests()
        self.addCleanup(fixture.doCleanups)
        fixture.setUp()
        F.Qualification(fixture)
        validator = Draft202012Validator(json.loads((T.ROOT / 'tools/phase-4-transition.schema.json').read_text()))
        candidate = fixture.assert_pass()
        fixture.artifact(candidate)
        decision = D.report(fixture.assert_pass('consume'), 'G-STATUS-ID')
        for doc in (fixture.request, candidate, decision):
            validator.validate(doc)
        for report in decision['binding']['status_qualification']['reports']:
            bad = copy.deepcopy(decision)
            cases = bad['binding']['status_qualification']['reports'][report]['passing_cases']
            cases[0] = 'a different case'
            self.assertFalse(validator.is_valid(bad))
            del cases[:]
            cases.append(decision['binding']['status_qualification']['reports'][report]['passing_cases'][0])
            self.assertFalse(validator.is_valid(bad))
        bad = copy.deepcopy(fixture.request)
        del bad['status_qualification']['run']['artifacts']['contracts-test-results']
        self.assertFalse(validator.is_valid(bad))
        for field in ('producers', 'reports'):
            bad = copy.deepcopy(decision)
            bad['binding']['status_qualification'][field]['invented'] = {}
            self.assertFalse(validator.is_valid(bad))
        bad = copy.deepcopy(decision)
        del bad['binding']['status_qualification']
        self.assertFalse(validator.is_valid(bad))
        self.assertFalse(validator.is_valid(dict(decision, gate='G-OQ8')))

    def test_story_2_18_documents_and_standalone_evidence_are_closed(self):
        import os
        from unittest import mock
        import phase_4_story_2_18 as A
        import phase_4_story_completion as S
        import phase_4_transition as C
        import phase_4_transport_fixture as HTTP
        import test_phase_4_story_2_18 as Story218

        schema = json.loads((T.ROOT / 'tools/phase-4-transition.schema.json').read_text())
        Draft202012Validator.check_schema(schema)
        validator = Draft202012Validator(schema)

        harness = Story218.GuardedCompletionRefusals(methodName='runTest')
        harness.setUp()
        self.addCleanup(harness.doCleanups)
        harness.select('spec')

        tree = 'c' * 40
        builds_head = 'b' * 40
        manifest = {'head': T.HEAD, 'root_tree': tree, 'submodules': [{'commit': builds_head}]}
        execution = {
            'dotnet_sdk': '11.0.100',
            'packages_sha256': 'a' * 64,
            'runtime': {
                'version': A.RUNTIME,
                'daprd_sha256': A.CANDIDATE_IDENTITIES['binarySha256'],
                'images': {
                    'placement': A.CANDIDATE_IDENTITIES['images']['placement'],
                    'scheduler': A.CANDIDATE_IDENTITIES['images']['scheduler'],
                    'redis': A.REDIS_IMAGE,
                },
            },
            'cases': [
                {'component': component, 'declarative': declarative, 'legacy_finite': legacy, 'result': 'PASS'}
                for component, declarative, legacy in A.CASES
            ],
        }
        with mock.patch.dict(os.environ, harness.writer.environment()), \
             mock.patch('urllib.request.build_opener', return_value=HTTP.Transport()), \
             mock.patch.object(A, 'inventory', return_value=manifest), \
             mock.patch.object(A, 'run', return_value=execution), \
             mock.patch.object(A, 'assert_stable'):
            candidate = C.Control(harness.fixture.root, harness.fixture.request, C.GitHub()).evaluate()
            harness.fixture.artifact(candidate=candidate)
            harness.fixture.state_path.write_text(json.dumps(harness.fixture.state))
            consumed = C.Control(harness.fixture.root, harness.fixture.request, C.GitHub()).consume(7, 2)
            completion = {
                'schema': S.SCHEMA,
                'codes': [],
                **S.complete(harness.fixture.root, A.SPEC, 'spec', harness.fixture.request, 7, 2, write=False, api=C.GitHub()),
            }

        evidence = candidate['story_evidence']
        for document in (harness.fixture.request, candidate, consumed, completion, evidence):
            validator.validate(document)

        # Standalone and embedded Story 2.18 evidence reject malformed fields.
        bad_evidence_cases = [
            lambda doc: doc.update(result='FAIL'),
            lambda doc: doc.update(http_status_sequence=[200, 200, 200]),
            lambda doc: doc.update(selector='Other.Selector'),
            lambda doc: doc.update(test_source='tests/Other.cs'),
            lambda doc: doc.update(extra='unexpected'),
            lambda doc: doc['binding'].pop('builds_gitlink'),
            lambda doc: doc['binding'].update(extra='unexpected'),
            lambda doc: doc['runtime'].update(version='1.19.0'),
            lambda doc: doc['runtime']['images'].update(redis='redis:latest'),
            lambda doc: doc['runtime']['images'].update(extra='x@sha256:' + 'a' * 64),
            lambda doc: doc['cases'][0].update(component='pubsub'),
            lambda doc: doc['cases'].pop(),
        ]
        for index, mutate in enumerate(bad_evidence_cases):
            with self.subTest(evidence_case=index):
                bad_standalone = copy.deepcopy(evidence)
                mutate(bad_standalone)
                self.assertFalse(validator.is_valid(bad_standalone))

                bad_candidate = copy.deepcopy(candidate)
                mutate(bad_candidate['story_evidence'])
                self.assertFalse(validator.is_valid(bad_candidate))

                bad_completion = copy.deepcopy(completion)
                mutate(bad_completion['story_evidence'])
                self.assertFalse(validator.is_valid(bad_completion))

        bad_binding = copy.deepcopy(consumed)
        bad_binding['binding']['story_adapter']['extra'] = 'unexpected'
        self.assertFalse(validator.is_valid(bad_binding))


if __name__ == '__main__':
    unittest.main()
