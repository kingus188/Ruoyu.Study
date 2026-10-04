import copy
import pathlib
import sys
import unittest
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from enabled_runtime_probe import Failure, restart_facts
import json

class RestartFactsTests(unittest.TestCase):
    def setUp(self):
        self.row = {'id': 'fixture-record', 'status': 2, 'version': 4, 'content_revision': 'fixed-revision', 'image_paths': 'fixed-paths', 'updated_at': '2026-10-03T00:00:00+00:00', 'processing_entered_at': '2026-10-03T00:00:00+00:00'}
        self.before = {'student': {'image_upload_record': [json.dumps(self.row)], 'source_handoff_receipt': ['{"id":"receipt","result":"Completed"}']}, 'mistake': {'source_intake': ['{"id":"intake"}']}}
        self.after = copy.deepcopy(self.before)
        self.changed = dict(self.row, version=7, updated_at='2026-10-03T00:01:02+00:00', processing_entered_at='2026-10-03T00:01:01+00:00')
        self.after['student']['image_upload_record'] = [json.dumps(self.changed)]
        self.window = [1790985660, 1790985670]
        self.log = 'Reset 1 stale Processing records back to Pending\nEnqueued 1 Pending records for classification\nUpload record fixture-record: classified 1 image(s) as mistake'
    def check(self):
        return restart_facts(self.before, self.after, 'student', self.window, self.log)
    def test_actual_recovery_requires_causal_log_and_bounded_metadata(self):
        self.assertEqual(1, len(self.check()))
        self.log = ''
        with self.assertRaises(Failure): self.check()
    def test_revision_or_source_change_cannot_be_hidden_as_metadata(self):
        for key in ['content_revision', 'image_paths', 'status']:
            with self.subTest(key=key):
                bad = dict(self.changed); bad[key] = 'changed'
                self.after['student']['image_upload_record'] = [json.dumps(bad)]
                with self.assertRaises(Failure): self.check()
    def test_receipt_and_row_set_remain_exact(self):
        self.after['student']['source_handoff_receipt'] = []
        with self.assertRaises(Failure): self.check()
        self.after = copy.deepcopy(self.before); self.after['student']['image_upload_record'] = []
        with self.assertRaises(Failure): self.check()
    def test_wrong_version_or_outside_window_rejected(self):
        for bad in [dict(self.changed, version=8), dict(self.changed, updated_at='2026-10-03T01:00:00+00:00')]:
            self.after['student']['image_upload_record'] = [json.dumps(bad)]
            with self.assertRaises(Failure): self.check()

if __name__ == '__main__': unittest.main()
