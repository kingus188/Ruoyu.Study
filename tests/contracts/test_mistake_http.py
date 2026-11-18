#!/usr/bin/env python3
"""Independent mutation regressions for the compatibility gate."""
import copy
import json
import subprocess
import sys
import tempfile
from pathlib import Path
import unittest
import check_mistake_http as gate

class ContractDriftTests(unittest.TestCase):
    def setUp(self):
        self.base = json.loads(gate.ARTIFACT.read_text())
        self.changed = copy.deepcopy(self.base)
    def rejected(self):
        self.assertTrue(gate.differences(self.base, self.changed))
        with tempfile.TemporaryDirectory() as directory:
            baseline, mutation = Path(directory) / 'baseline.json', Path(directory) / 'mutation.json'
            baseline.write_text(json.dumps(self.base))
            mutation.write_text(json.dumps(self.changed))
            result = subprocess.run([sys.executable, str(Path(gate.__file__)), '--baseline', str(baseline), '--artifact', str(mutation)], capture_output=True, text=True)
            self.assertEqual(1, result.returncode, result.stdout + result.stderr)
            self.assertEqual('FAIL', json.loads(result.stdout)['result'])
    def test_current_vocabulary_and_no_drift(self):
        self.assertEqual([], gate.check(self.base))
        self.assertEqual([], gate.differences(self.base, self.base))
    def test_intake_anonymous_security_is_rejected_without_a_baseline(self):
        for path in (path for path in self.base['paths'] if path.startswith('/api/mistakes/intakes/')):
            with self.subTest(path=path), tempfile.TemporaryDirectory() as directory:
                mutation = copy.deepcopy(self.base)
                operation = next(iter(mutation['paths'][path].values()))
                operation['security'].insert(0, {})
                artifact = Path(directory) / 'mutation.json'
                artifact.write_text(json.dumps(mutation))
                result = subprocess.run([sys.executable, str(Path(gate.__file__)), '--artifact', str(artifact)], capture_output=True, text=True)
                self.assertEqual(1, result.returncode, result.stdout + result.stderr)
                self.assertIn('always require', result.stdout)

    def test_added_route(self):
        self.changed['paths']['/api/mistakes/future'] = {'get':copy.deepcopy(self.base['paths']['/api/mistakes']['get'])}
        self.rejected()
    def test_removed_route(self):
        del self.changed['paths']['/api/mistakes']['post']
        self.rejected()
    def test_required_field_removed(self):
        self.changed['components']['schemas']['MistakeItemDto']['required'].remove('id')
        self.rejected()
    def test_required_request_field_added(self):
        self.changed['components']['schemas']['SubmitMistakeUploadRequest']['required'].append('studentId')
        self.rejected()
    def test_field_type_changed(self):
        self.changed['components']['schemas']['PageMetaDto']['properties']['totalCount']['type']='string'
        self.rejected()
    def test_enum_narrowed(self):
        self.changed['components']['schemas']['ReanalyzeJobDto']['properties']['status']['enum'].remove(2)
        self.rejected()
    def test_security_condition_narrowed(self):
        self.changed['paths']['/api/mistakes']['get']['x-ruoyu']['authorization']['compatibility']='always Bearer'
        self.rejected()
    def test_error_removed(self):
        del self.changed['paths']['/api/mistakes']['get']['responses']['409']
        self.rejected()
    def test_optional_response_addition_is_explicitly_additive(self):
        self.changed['components']['schemas']['MistakeItemDto']['properties']['future']={'type':'string'}
        drift=gate.differences(self.base,self.changed)
        self.assertTrue(drift)
        self.assertTrue(all(not entry['breaking'] for entry in drift))
    def test_optional_request_semantics_only_add_with_new_optional_input(self):
        operation = self.changed['paths']['/api/mistakes/upload']['post']
        operation['x-ruoyu']['semantics']['future'] = {'absentOrNull': 'Baseline unchanged', 'nonNull': 'New input'}
        self.assertTrue(any(entry['breaking'] for entry in gate.differences(self.base, self.changed)))
        request = self.changed['components']['schemas']['SubmitMistakeUploadRequest']
        request['properties']['future'] = {'type': 'string'}
        self.assertTrue(all(not entry['breaking'] for entry in gate.differences(self.base, self.changed)))
        request['required'].append('future')
        self.assertTrue(any(entry['breaking'] for entry in gate.differences(self.base, self.changed)))

    def test_optional_input_cannot_hide_existing_semantic_or_security_change(self):
        request = self.changed['components']['schemas']['SubmitMistakeUploadRequest']
        request['properties']['future'] = {'type': 'string'}
        operation = self.changed['paths']['/api/mistakes/upload']['post']
        operation['x-ruoyu']['semantics']['future'] = 'New input'
        operation['x-ruoyu']['semantics']['replay'] = 'Unverified replacement'
        self.assertTrue(any(entry['breaking'] for entry in gate.differences(self.base, self.changed)))
        self.rejected()

    def test_unknown_vocabulary_is_rejected_until_validator_updated(self):
        self.changed['components']['schemas']['PageMetaDto']['minimum']=1
        self.assertTrue(gate.check(self.changed))

    def test_new_version_only_allows_registered_review_and_state_changes(self):
        previous = json.loads(gate.ARTIFACT.with_name('mistake-http-v2.json').read_text())
        with tempfile.TemporaryDirectory() as directory:
            baseline, mutation = Path(directory) / 'baseline.json', Path(directory) / 'mutation.json'
            baseline.write_text(json.dumps(previous))
            def run():
                mutation.write_text(json.dumps(self.changed))
                return subprocess.run([sys.executable,str(Path(gate.__file__)),'--baseline',str(baseline),'--artifact',str(mutation),'--allow-additive'],capture_output=True,text=True)
            self.assertEqual(0, run().returncode)
            self.changed['paths']['/api/mistakes']['get']['security'] = []
            self.assertEqual(1, run().returncode)
            self.changed['x-ruoyu']['versionChange']['changedLocations'].append('get /api/mistakes')
            self.assertEqual(1, run().returncode)

    def test_version_change_cannot_lie_about_previous_version_or_remove_decision(self):
        previous = json.loads(gate.ARTIFACT.with_name('mistake-http-v2.json').read_text())
        for field,value in [('previousVersion','unreleased'),('reason',''),('previousArtifact','missing.json')]:
            with self.subTest(field=field), tempfile.TemporaryDirectory() as directory:
                baseline, mutation = Path(directory) / 'baseline.json', Path(directory) / 'mutation.json'
                baseline.write_text(json.dumps(previous)); changed=copy.deepcopy(self.base)
                changed['x-ruoyu']['versionChange'][field]=value;mutation.write_text(json.dumps(changed))
                result=subprocess.run([sys.executable,str(Path(gate.__file__)),'--baseline',str(baseline),'--artifact',str(mutation)],capture_output=True,text=True)
                self.assertEqual(1,result.returncode,result.stdout+result.stderr)


    def test_v3_transition_cannot_hide_drift_inside_the_review_operation(self):
        previous = json.loads(gate.ARTIFACT.with_name('mistake-http-v2.json').read_text())
        changes = [lambda j: j['paths']['/api/mistakes/{id}/review']['post']['x-ruoyu']['semantics'].update(input='changed'),
            lambda j: j['paths']['/api/mistakes/{id}/review']['post'].update(security=[]),
            lambda j: j['components']['schemas']['ReviewMistakeItemResponse']['properties']['success'].update(type='string'),
            lambda j: j['components']['schemas']['SourceReturnView']['properties']['state']['enum'].append('Other'),
            lambda j: j['paths']['/api/mistakes/{id}/review']['post']['responses'].pop('409'),
            lambda j: j['paths']['/api/mistakes/{id}/review']['post']['x-ruoyu']['semantics'].update(completion='arbitrary success'),
            lambda j: j['components']['securitySchemes']['Bearer'].update(scheme='basic')]
        for change in changes:
            self.changed = copy.deepcopy(self.base)
            change(self.changed)
            with tempfile.TemporaryDirectory() as directory:
                baseline, mutation = Path(directory)/'base.json', Path(directory)/'new.json'
                baseline.write_text(json.dumps(previous)); mutation.write_text(json.dumps(self.changed))
                result = subprocess.run([sys.executable, str(Path(gate.__file__)), '--baseline', str(baseline), '--artifact', str(mutation)], capture_output=True, text=True)
                self.assertEqual(1, result.returncode, result.stdout + result.stderr)

    def test_historical_v1_to_v2_transition_is_still_supported(self):
        with tempfile.TemporaryDirectory() as directory:
            result = subprocess.run([sys.executable, str(Path(gate.__file__)), '--baseline', str(gate.ARTIFACT.with_name('mistake-http-v1.json')), '--artifact', str(gate.ARTIFACT.with_name('mistake-http-v2.json'))], capture_output=True, text=True)
            self.assertEqual(0, result.returncode, result.stdout + result.stderr)


class ConversationV5ContractTests(unittest.TestCase):
    def setUp(self):
        self.baseline = json.loads(gate.V4_ARTIFACT.read_text())
        self.current = json.loads(gate.V5_ARTIFACT.read_text())

    def test_explicit_v5_vocabulary_and_historical_core_preservation(self):
        self.assertEqual([], gate.check(self.current))
        self.assertFalse(gate.conversation_v5_transition_rejected(self.baseline, self.current))
        self.assertEqual('mistake-http-v3', json.loads(gate.ARTIFACT.read_text())['info']['version'])

    def test_conversation_cannot_drop_either_independent_credential(self):
        operation = self.current['paths']['/api/mistakes/conversation-collections']['post']
        for security in [[{'EmendaApiKey': []}], [{'QuestionCollectionKey': []}], [{}]]:
            operation['security'] = security
            self.assertTrue(gate.check(self.current))
            self.assertTrue(gate.conversation_v5_transition_rejected(self.baseline, self.current))

    def test_v5_cannot_hide_old_schema_security_or_structured_analysis_drift(self):
        mutations = [
            lambda value: value['paths']['/api/mistakes']['get'].update(security=[]),
            lambda value: value['components']['schemas']['PageMetaDto']['properties']['totalCount'].update(type='string'),
            lambda value: value['paths']['/api/mistakes/{id}/analysis']['get']['responses'].pop('409'),
            lambda value: value['components']['securitySchemes']['Bearer'].update(scheme='basic'),
        ]
        for mutate in mutations:
            changed = copy.deepcopy(self.current)
            mutate(changed)
            self.assertTrue(gate.conversation_v5_transition_rejected(self.baseline, changed))

    def test_bounds_are_executable_and_cannot_change_silently(self):
        changed = copy.deepcopy(self.current)
        changed['components']['schemas']['ConversationQuestionSnapshot']['properties']['statement']['maxLength'] = 7
        self.assertTrue(any(entry['breaking'] for entry in gate.differences(self.current, changed)))
        changed['components']['schemas']['ConversationQuestionSnapshot']['properties']['statement']['exclusiveMinimum'] = 1
        self.assertTrue(gate.check(changed))

if __name__ == '__main__':
    unittest.main()
