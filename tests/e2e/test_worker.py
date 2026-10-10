"""Real loopback HTTP exercises the case entrypoints; not provider evidence."""
import contextlib
import hashlib
import importlib.util
import io
import json
import os
import tempfile
import threading
import unittest
import uuid
from pathlib import Path
from unittest.mock import patch
from urllib.parse import parse_qs, urlsplit

from tests.e2e.test_admin_session import WireServer
from tests.e2e.lib.worker import WorkerClient, WorkerError, encode, returned_digest


def new_id():
    return str(uuid.uuid4())


def load_case(filename):
    spec = importlib.util.spec_from_file_location('worker_case_' + filename[:2], Path(__file__).parent / 'cases' / filename)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


class Scenario:
    """A consumer-contract double with independently constructed wire facts."""
    def __init__(self, wire, student, count=1, rejected=False, mixed=False):
        self.wire, self.student = wire, student
        self.source, self.revision, self.snapshot, self.item, self.receipt_id, self.record = [new_id() for _ in range(6)]
        self.old_returned_record = {'id': new_id(), 'studentId': student, 'status': 5, 'imageEntries': [{'path': 'uploads/old-unrelated.jpg', 'type': 'mistake'}]}
        self.reviewed, self.return_reads = False, 0
        self.rejected, self.count, self.mixed = rejected, count, mixed
        self.result_revision = new_id()
        self.bytes = {f'uploads/image-{i}.png': b'actual-image-' + bytes([i]) for i in range(count)}
        self.images = [{'path': p, 'type': 'mistake', 'length': len(b), 'sha256': hashlib.sha256(b).hexdigest()} for p, b in self.bytes.items()]
        self.targets = [{'sourcePath': i['path'], 'state': 'Verified', 'targetKey': f'mistakes/source-targets/{self.source}/{self.revision}/{new_id()}/original'} for i in self.images]
        self.return_images = [{'path': f'uploads/mistake-returns/{self.item}/{new_id()}/original.jpg', 'type': 'mistake'} for _ in self.images]
        self.objects = dict(self.bytes)
        for image, target, returned in zip(self.images, self.targets, self.return_images):
            self.objects[target['targetKey']] = self.bytes[image['path']]
            self.objects[returned['path']] = self.bytes[image['path']]
        self.manifest = {'snapshotId': self.snapshot, 'sourceUploadId': self.source, 'studentId': student, 'contentRevision': self.revision, 'acquiredAt': '2026-10-10T00:00:00Z', 'acquiredBy': 'mistake-service', 'images': self.images + ([{'path': 'uploads/homework.jpg', 'type': 'homework', 'length': 3, 'sha256': hashlib.sha256(b'hw!').hexdigest()}] if mixed else []), 'imageRotations': []}
        self.groups_digest = hashlib.sha256(b'fixed-provider-groups').hexdigest()
        encoded_targets = encode(*(encode(i['path'], t['targetKey'], str(i['length']), i['sha256']) for i, t in zip(self.images, self.targets)))
        canonical = encode('source-handoff-v1', 'mistake-handoff:' + self.snapshot, self.source, self.revision, self.snapshot, self.student, self.groups_digest, encoded_targets)
        self.handoff = {'receiptId': self.receipt_id, 'operationId': 'mistake-handoff:' + self.snapshot, 'sourceUploadId': self.source, 'contentRevision': self.revision, 'snapshotId': self.snapshot, 'studentId': student, 'groupsDigest': self.groups_digest, 'payloadDigest': hashlib.sha256(canonical.encode()).hexdigest(), 'digestVersion': 'source-handoff-v1', 'committedAt': '2026-10-10T00:00:02Z', 'recordDeleted': not mixed, 'remainingImageCount': 1 if mixed else 0, 'resultingContentRevision': self.result_revision if mixed else None}
        self.return_receipt = {'operationId': 'mistake-return:' + self.item, 'studentId': student, 'uploadRecordId': self.record, 'createdAt': '2026-10-10T00:00:01.000Z', 'payloadDigest': returned_digest(student, 'Rejected', 'E2E rejection', self.return_images), 'digestVersion': 'returned-payload-v1'}
        self.mutate = lambda path, value: value
        self.override = None
        self.pending_later_page = self.rejected_later_page = False
        wire.response = self.respond

    def item_dto(self, item_id=None):
        return {'id': item_id or self.item, 'studentId': self.student, 'subject': 1, 'grade': 7, 'sourceUploadId': self.source, 'reviewStatus': (3 if self.rejected else 2) if self.reviewed else 1, 'sourceRegions': [{'sourceImagePath': i['path'], 'boundingBox': None} for i in self.images], 'reviewerId': 'teacher-account' if self.reviewed else '', 'reviewedAt': '2026-10-10T00:00:01Z' if self.reviewed else '', 'rootCause': '', 'questionId': '', 'createdAt': '2026-10-10T00:00:00Z', 'updatedAt': '2026-10-10T00:00:01Z'}

    def respond(self, method, path):
        if self.override:
            overridden = self.override(method, path)
            if overridden is not None:
                return overridden
        status = 200
        if path == '/api/auth/me':
            bearer = self.wire.requests[-1][2]['Authorization']
            is_teacher = bearer.endswith('teacher')
            value = {'success': True, 'isTeacher': is_teacher, 'userInfo': {'userId': 'teacher-account' if is_teacher else 'student-account', 'subjects': [1] if is_teacher else []}}
        elif path.endswith('/accounts'):
            value = {'success': True, 'data': {'accountIds': ['student-account']}}
        elif path.startswith('/api/mistake/pending-reviews'):
            query = parse_qs(urlsplit(path).query)
            if set(query) != {'page', 'pageSize', 'subjects'} or query['pageSize'] != ['50'] or query['subjects'] != ['1']:
                return 400, {'success': False}, {}
            page, size = int(query['page'][0]), int(query['pageSize'][0])
            row = {'sourceUploadId': self.source, 'studentId': self.student, 'subject': 1, 'subjectName': 'English', 'grade': 7, 'gradeName': 'Grade 7', 'pendingCount': 1, 'totalCount': 1, 'earliestCreatedAt': '2026-10-10T00:00:00Z'}
            rows = [dict(row, sourceUploadId=new_id()) for _ in range(50)] + [row] if self.pending_later_page else [row]
            value = {'success': True, 'message': '', 'data': rows[(page-1)*size:page*size], 'page': page, 'pageSize': size, 'total': len(rows), 'totalPages': (len(rows)+size-1)//size}
        elif path.startswith('/api/mistake/review-detail/'):
            item = self.item_dto()
            del item['questionId'], item['updatedAt']
            value = {'success': True, 'message': '', 'sourceUploadId': self.source, 'items': [dict(item, subjectName='English', gradeName='Grade 7', reviewStatusName='PendingReview')]}
        elif path == '/api/image/upload-part':
            value = {'partId': new_id()}
        elif path == '/api/image/upload':
            value = {'uploadRecordId': self.source}
        elif path == '/api/mistake/review-item':
            self.reviewed = True
            status = 202 if self.rejected else 200
            value = {'success': False, 'errorKind': 'return_pending'} if self.rejected else {'success': True}
        elif path.startswith('/api/mistakes/intakes/'):
            returned = []
            if self.reviewed and self.rejected:
                self.return_reads += 1
                returned = [{'itemId': self.item, 'operationId': 'mistake-return:' + self.item, 'state': 'Sending' if self.return_reads == 1 else 'Completed', 'confirmedRecordId': self.record, 'completedAt': '2026-10-10T00:00:02Z', 'errorKind': None}]
            value = {'success': True, 'data': {'manifest': self.manifest, 'mode': 'Automatic', 'fence': 1, 'materialized': True, 'sourceState': 'SourceRetained', 'itemIds': [self.item], 'targets': self.targets, 'targetReady': True, 'handoffCompleted': self.reviewed and not self.rejected, 'returns': returned, 'handoff': {'operationId': 'mistake-handoff:' + self.snapshot, 'state': 'Completed', 'receiptId': self.receipt_id, 'completedAt': '2026-10-10T00:00:02Z', 'errorKind': None, 'sealed': True} if self.reviewed and not self.rejected else None}}
        elif path.endswith('/handoff'):
            value = self.handoff
        elif path.startswith('/api/integrations/mistake/returns/'):
            value = {'success': True, 'data': self.return_receipt}
        elif '/snapshots/' in path:
            value = self.manifest
        elif path.startswith('/api/students/') and path.endswith('/uploads'):
            value = {'success': True, 'data': {'items': [self.old_returned_record]}}
        elif path.startswith('/api/students/') and '/uploads/' in path:
            record = path.rsplit('/', 1)[1]
            if record == self.source and self.reviewed and not self.rejected and self.mixed:
                value = {'success': True, 'data': {'id': self.source, 'studentId': self.student, 'contentRevision': self.result_revision, 'imageEntries': [{'path': 'uploads/homework.jpg', 'type': 'homework'}], 'imageRotations': []}}
            elif record == self.source and self.reviewed and not self.rejected:
                status, value = 404, {'success': False, 'errorKind': 'not_found'}
            elif record == self.source:
                value = {'success': True, 'data': {'id': self.source, 'studentId': self.student, 'contentRevision': self.revision, 'status': 2, 'imageEntries': [{'path': i['path'], 'type': i['type']} for i in self.images]}}
            elif record == self.record:
                value = {'success': True, 'data': {'id': self.record, 'studentId': self.student, 'contentRevision': new_id(), 'status': 5, 'imageEntries': self.return_images, 'comments': 'Rejected', 'returnReason': 'E2E rejection'}}
            else:
                status, value = 404, {}
        elif path.startswith('/api/mistakes?'):
            query = parse_qs(urlsplit(path).query)
            if set(query) != {'studentId', 'subject', 'grade', 'reviewStatus', 'page', 'size'} or any(len(v) != 1 for v in query.values()) or query['studentId'] != [self.student] or query['subject'] != ['1'] or query['grade'] != ['7'] or query['reviewStatus'] != ['3'] or query['size'] != ['100']:
                return 400, {'success': False}, {}
            page, size = int(query['page'][0]), int(query['size'][0])
            rows = [self.item_dto(new_id()) for _ in range(100)] + [self.item_dto()] if self.rejected_later_page else [self.item_dto()]
            value = {'success': True, 'data': {'items': rows[(page-1)*size:page*size], 'pageMeta': {'page': page, 'size': size, 'totalCount': len(rows), 'totalPages': (len(rows)+size-1)//size}}}
        elif path.startswith('/api/mistakes/') and path not in {'/api/mistakes/presigned-url'}:
            value = {'success': True, 'data': self.item_dto()}
        elif path.endswith('/presigned-url'):
            body = json.loads(self.wire.requests[-1][3])
            key = body['objectPath']
            value = {'success': True, 'data': {'url': self.wire.origin + '/object/' + str(list(self.objects).index(key)) + '?signature=secret-signed'}}
        elif path.startswith('/object/'):
            index = int(path.split('/object/')[1].split('?')[0])
            value = list(self.objects.values())[index]
        else:
            raise AssertionError('Unexpected test route')
        value = self.mutate(path, json.loads(json.dumps(value)) if not isinstance(value, bytes) else value)
        return status, value, {}


class WorkerTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.wire = WireServer()
        self.addCleanup(self.wire.close)
        self.student = new_id()
        self.path = Path(self.tmp.name) / 'identity.json'
        self.input = {'version': 1, 'origins': {k: self.wire.origin for k in ['user', 'teacher', 'student', 'mistake']}, 'identity': {'studentId': self.student, 'studentAccountId': 'student-account', 'teacherAccountId': 'teacher-account'}, 'tokens': {k: 'secret-token-' + k for k in ['user', 'teacher', 'admin', 'snapshot', 'handoff', 'return']}}
        self.write_input()
        for name in ['test_image.png', 'test_image_1.png', 'test_image_2.png']:
            (Path(self.tmp.name) / name).write_bytes(b'image-fixture')
        self.env = patch.dict(os.environ, {'E2E_WORKER_IDENTITY_FILE': str(self.path), 'E2E_FIXTURE_DIR': self.tmp.name, 'E2E_HTTP_TIMEOUT': '0.1', 'E2E_MISTAKE_TIMEOUT': '0.02', 'E2E_POLL_INTERVAL': '0'}, clear=True)
        self.env.start(); self.addCleanup(self.env.stop)

    def write_input(self):
        self.path.write_text(json.dumps(self.input)); self.path.chmod(0o600)

    def run_case(self, name='01-upload-worker-approve.py', count=1, rejected=False, mutate=None):
        scenario = Scenario(self.wire, self.student, count, rejected)
        if mutate:
            scenario.mutate = mutate
        client = WorkerClient()
        out, err = io.StringIO(), io.StringIO()
        with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
            result = load_case(name).main(client)
        combined = out.getvalue() + err.getvalue()
        for secret in ['secret-token', 'secret-signed', 'signature=', 'secret-body', 'private-cookie']:
            self.assertNotIn(secret, combined)
        self.assertFalse(any(m == 'DELETE' or 'reset-status' in p for m, p, _, _ in self.wire.requests))
        return result, scenario, combined

    def test_all_three_case_entrypoints_pass_with_exact_results(self):
        for name, count, rejected in [('01-upload-worker-approve.py', 1, False), ('02-upload-worker-reject.py', 1, True), ('03-multi-image-review.py', 3, False)]:
            with self.subTest(name=name):
                self.wire.requests.clear()
                result, scenario, output = self.run_case(name, count, rejected)
                self.assertEqual(result, 0, output)
                reviews = [r for r in self.wire.requests if r[1] == '/api/mistake/review-item']
                self.assertEqual(len(reviews), 1)
                self.assertFalse(any('/login' in p or p.endswith('/uploads') for _, p, _, _ in self.wire.requests))
                for _, path, headers, _ in self.wire.requests:
                    if path.startswith('/object/'):
                        self.assertNotIn('Authorization', headers); self.assertNotIn('Cookie', headers)
                    else:
                        expected = ('teacher' if headers['Authorization'].endswith('teacher') else 'user') if path == '/api/auth/me' else 'snapshot' if '/snapshots/' in path else 'return' if '/returns/' in path else 'teacher' if path.startswith('/api/mistake/') else 'user' if path.startswith('/api/image/') else 'admin'
                        if path.endswith('/handoff'): expected = 'handoff'
                        self.assertEqual(headers['Authorization'], 'Bearer secret-token-' + expected)

    def test_server_verified_identity_and_teacher_subject_must_match(self):
        for field in ['user', 'teacher', 'subjects']:
            def mutate(path, value):
                if path == '/api/auth/me':
                    if field == 'subjects': value['userInfo']['subjects'] = []
                    else: value['userInfo']['userId'] = 'somebody-else'
                return value
            self.assertEqual(self.run_case(mutate=mutate)[0], 1)
        self.assertFalse(any(p == '/api/image/upload' for _, p, _, _ in self.wire.requests))

    def test_actual_account_response_rejects_wrong_binding_and_bad_field(self):
        for accounts in [[], ['another-account'], 'student-account', [True], [None], ['student-account', None]]:
            def mutate(path, value):
                if path.endswith('/accounts'): value['data']['accountIds'] = accounts
                return value
            self.wire.requests.clear()
            result, _, output = self.run_case(mutate=mutate)
            self.assertEqual(result, 1, output)
            self.assertFalse(any(p == '/api/image/upload' for _, p, _, _ in self.wire.requests))
        for bad_data in [['student-account'], {}, {'accountIds': None}]:
            def mutate(path, value):
                if path.endswith('/accounts'): value['data'] = bad_data
                return value
            self.assertEqual(self.run_case(mutate=mutate)[0], 1)

    def test_pending_source_summary_and_teacher_detail_must_match_exact_item(self):
        for field, bad in [('sourceUploadId', new_id()), ('studentId', new_id()), ('subject', 2), ('grade', 8), ('pendingCount', 0)]:
            def mutate(path, value):
                if path.startswith('/api/mistake/pending-reviews'): value['data'][0][field] = bad
                return value
            self.wire.requests.clear()
            result, _, output = self.run_case(mutate=mutate)
            self.assertEqual(result, 1, output)
            self.assertFalse(any(p == '/api/mistake/review-item' for _, p, _, _ in self.wire.requests))
        for field, bad in [('id', new_id()), ('studentId', new_id()), ('sourceUploadId', new_id()), ('subject', 2), ('grade', 8), ('reviewStatus', 2), ('sourceRegions', [])]:
            def mutate(path, value):
                if path.startswith('/api/mistake/review-detail/'): value['items'][0][field] = bad
                return value
            self.assertEqual(self.run_case(mutate=mutate)[0], 1, field)

    def test_real_pagination_finds_exact_source_and_rejected_item_on_later_page(self):
        scenario = Scenario(self.wire, self.student, rejected=True)
        scenario.pending_later_page = scenario.rejected_later_page = True
        with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
            self.assertEqual(load_case('02-upload-worker-reject.py').main(WorkerClient()), 0)
        pending = [parse_qs(urlsplit(p).query) for _, p, _, _ in self.wire.requests if p.startswith('/api/mistake/pending-reviews')]
        rejected = [parse_qs(urlsplit(p).query) for _, p, _, _ in self.wire.requests if p.startswith('/api/mistakes?')]
        self.assertEqual([q['page'] for q in pending], [['1'], ['1'], ['2']])
        self.assertEqual([q['page'] for q in rejected], [['1'], ['2']])
        self.assertEqual(len([p for _, p, _, _ in self.wire.requests if p == '/api/mistake/review-item']), 1)

    def test_explicit_rejected_history_rejects_wrong_item_association_and_metadata(self):
        for field, bad in [('id', new_id()), ('studentId', new_id()), ('sourceUploadId', new_id()), ('subject', 2), ('grade', 8), ('reviewStatus', 1), ('sourceRegions', [])]:
            def mutate(path, value):
                if path.startswith('/api/mistakes?'): value['data']['items'][0][field] = bad
                return value
            result, _, output = self.run_case('02-upload-worker-reject.py', rejected=True, mutate=mutate)
            self.assertEqual(result, 1, output)
        for field, bad in [('page', 2), ('size', 50), ('totalCount', -1), ('totalPages', 2)]:
            def mutate(path, value):
                if path.startswith('/api/mistakes?'): value['data']['pageMeta'][field] = bad
                return value
            self.assertEqual(self.run_case('02-upload-worker-reject.py', rejected=True, mutate=mutate)[0], 1, field)

    def test_loopback_rejects_the_original_incomplete_query_contract(self):
        Scenario(self.wire, self.student, rejected=True)
        with self.assertRaises(WorkerError) as exc:
            WorkerClient().call('mistake', 'GET', f'/api/mistakes?studentId={self.student}&reviewStatus=3&page=1&pageSize=100')
        self.assertEqual(exc.exception.status, 400)

    def test_mixed_source_receipt_allows_remaining_record_and_later_consumption(self):
        for later_deleted in [False, True]:
            scenario = Scenario(self.wire, self.student, mixed=True)
            if later_deleted:
                scenario.override = lambda method, path: (404, {}, {}) if scenario.reviewed and path.endswith('/uploads/' + scenario.source) else None
            with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
                self.assertEqual(load_case('01-upload-worker-approve.py').main(WorkerClient()), 0)
            self.assertEqual(scenario.handoff['remainingImageCount'], 1)
            self.assertFalse(scenario.handoff['recordDeleted'])

    def test_wrong_student_source_snapshot_revision_and_original_regions_fail(self):
        for field in ['studentId', 'sourceUploadId', 'snapshotId', 'contentRevision']:
            def mutate(path, value):
                if '/intakes/' in path:
                    value['data']['manifest'][field] = new_id()
                return value
            result, _, output = self.run_case(mutate=mutate)
            self.assertEqual(result, 1, output)
        def regions(path, value):
            if path.startswith('/api/mistakes/') and '/intakes/' not in path and not path.endswith('presigned-url'):
                value['data']['sourceRegions'][0]['sourceImagePath'] = 'mistakes/old.png'
            return value
        self.assertEqual(self.run_case(mutate=regions)[0], 1)

    def test_missing_target_wrong_bytes_and_unverified_target_fail(self):
        for mutation in ['missing', 'bytes', 'state', 'duplicate']:
            def mutate(path, value):
                if '/intakes/' in path:
                    if mutation == 'missing': value['data']['targets'].pop()
                    if mutation == 'state': value['data']['targets'][0]['state'] = 'Copied'
                    if mutation == 'duplicate': value['data']['targets'].append(value['data']['targets'][0])
                if path.startswith('/object/') and mutation == 'bytes': return b'wrong'
                return value
            self.assertEqual(self.run_case(count=3, name='03-multi-image-review.py', mutate=mutate)[0], 1)

    def test_handoff_receipt_identity_digest_time_and_projection_fail(self):
        for field, bad in [('operationId', 'mistake-handoff:' + new_id()), ('studentId', new_id()), ('sourceUploadId', new_id()), ('snapshotId', new_id()), ('contentRevision', new_id()), ('receiptId', str(uuid.UUID(int=0))), ('committedAt', 'bad'), ('payloadDigest', '0' * 64), ('digestVersion', 'v2'), ('remainingImageCount', 1), ('recordDeleted', False), ('resultingContentRevision', new_id())]:
            def mutate(path, value):
                if path.endswith('/handoff'): value[field] = bad
                return value
            self.assertEqual(self.run_case(mutate=mutate)[0], 1, field)

    def test_return_wrong_operation_record_student_digest_and_conflict_fail(self):
        for field, bad in [('operationId', 'mistake-return:' + new_id()), ('studentId', new_id()), ('uploadRecordId', new_id()), ('payloadDigest', '0' * 64), ('digestVersion', 'v2'), ('createdAt', 'bad')]:
            def mutate(path, value):
                if '/returns/' in path: value['data'][field] = bad
                return value
            self.assertEqual(self.run_case(name='02-upload-worker-reject.py', rejected=True, mutate=mutate)[0], 1, field)
        for field, bad in [('state', 'Conflict'), ('operationId', 'mistake-return:' + new_id()), ('itemId', new_id()), ('confirmedRecordId', new_id())]:
            def mutate(path, value):
                if '/intakes/' in path and value['data']['returns']:
                    value['data']['returns'][0][field] = bad
                return value
            self.assertEqual(self.run_case(name='02-upload-worker-reject.py', rejected=True, mutate=mutate)[0], 1, field)

    def test_old_status5_and_source404_cannot_prove_this_operation(self):
        def pending(path, value):
            if '/intakes/' in path:
                value['data']['returns'] = []
            return value
        result, scenario, output = self.run_case(name='02-upload-worker-reject.py', rejected=True, mutate=pending)
        self.assertEqual(scenario.old_returned_record['status'], 5)
        self.assertNotEqual(scenario.old_returned_record['id'], scenario.record)
        self.assertEqual(result, 1); self.assertIn('pending_timeout', output)
        self.assertFalse(any(p.endswith('/uploads') for _, p, _, _ in self.wire.requests))
        def no_handoff(path, value):
            if '/intakes/' in path:
                value['data']['handoff'] = None; value['data']['handoffCompleted'] = False
            return value
        self.assertEqual(self.run_case(mutate=no_handoff)[0], 1)

    def test_pending_and_unknown_state_fail_without_second_review(self):
        for state in ['Sending', 'Unknown']:
            def mutate(path, value):
                if '/intakes/' in path and value['data']['returns']:
                    value['data']['returns'][0]['state'] = state
                return value
            result, _, _ = self.run_case(name='02-upload-worker-reject.py', rejected=True, mutate=mutate)
            self.assertEqual(result, 1)
        self.assertEqual(len([r for r in self.wire.requests if r[1] == '/api/mistake/review-item']), 2)

    def test_http_errors_invalid_json_disconnect_and_redirect_single_send(self):
        scenario = Scenario(self.wire, self.student)
        client = WorkerClient()
        for status, body in [(401, {'token': 'secret-body'}), (403, {}), (503, {}), (0, b''), (200, b'private-cookie'), (200, b'{"x":1,"x":2}'), (302, {})]:
            before = len(self.wire.requests)
            scenario.override = lambda method, path: (status, body, {'Location': self.wire.origin + '/api/target'})
            with self.assertRaises(WorkerError) as exc:
                client.call('teacher', 'POST', '/api/mistake/review-item', {'id': new_id()})
            self.assertNotIn('secret', str(exc.exception)); self.assertNotIn('cookie', str(exc.exception))
            self.assertEqual(len(self.wire.requests), before + 1)

    def test_actual_socket_timeout_is_unknown_and_never_replays_write(self):
        scenario = Scenario(self.wire, self.student)
        release = threading.Event()
        def delayed(method, path):
            release.wait(1)
            return (0, b'', {})
        scenario.override = delayed
        try:
            with self.assertRaises(WorkerError) as exc:
                WorkerClient().call('teacher', 'POST', '/api/mistake/review-item', {'id': new_id()})
            self.assertEqual(exc.exception.kind, 'network_result_unknown')
            self.assertEqual(len(self.wire.requests), 1)
        finally:
            release.set()

    def test_return_payload_unobserved_or_changed_cannot_pass(self):
        for changed in [True, False]:
            def mutate(path, value):
                if '/uploads/' in path and isinstance(value, dict) and value.get('data', {}).get('status') == 5:
                    if changed: value['data']['returnReason'] = 'another-operation-reason'
                    else: value['data']['imageEntries'] = []
                return value
            self.assertEqual(self.run_case(name='02-upload-worker-reject.py', rejected=True, mutate=mutate)[0], 1)

    def test_fixture_permissions_schema_values_and_identity_change(self):
        original = self.path.read_text()
        for raw in ['secret-invalid-json', original.replace('"version": 1', '"version": true'), original.replace('"version": 1', '"version": 1,"version":1'), original.replace('secret-token-user', 'secret\\nvalue'), original.replace('"tokens":', '"password":"secret","tokens":'), original.replace(self.wire.origin, 'http://192.168.55.10:5005')]:
            self.path.write_text(raw)
            with self.assertRaises(WorkerError) as exc: WorkerClient()
            self.assertNotIn('secret', str(exc.exception))
        self.path.write_text(original)
        for mode in [0o644, 0o601, 0o620]:
            self.path.chmod(mode)
            with self.assertRaises(WorkerError): WorkerClient()
        self.path.chmod(0o600)
        link = Path(self.tmp.name) / 'link'; link.symlink_to(self.path)
        with self.assertRaises(WorkerError): WorkerClient(str(link))
        client = WorkerClient()
        self.input['identity']['studentId'] = new_id(); self.write_input()
        with self.assertRaises(WorkerError): client.call('student', 'GET', '/api/students/' + self.student)
        self.assertEqual(self.wire.requests, [])

    def test_short_token_replacement_and_safe_cleanup_after_failure(self):
        scenario = Scenario(self.wire, self.student)
        client = WorkerClient()
        self.input['tokens']['admin'] = 'new-short-service-token'; self.write_input()
        client.call('student', 'GET', '/api/students/' + self.student + '/accounts')
        self.assertEqual(self.wire.requests[-1][2]['Authorization'], 'Bearer new-short-service-token')
        client.created.add(scenario.source); client.protected.add(scenario.record)
        with contextlib.redirect_stdout(io.StringIO()): client.cleanup()
        self.assertEqual(len(self.wire.requests), 1)

    def test_returned_digest_published_utf16_vectors(self):
        self.assertEqual(returned_digest('s', None, None, [{'path': 'uploads/A', 'type': 'mistake'}]), '407a1f76d8e7719465e2149ae854c71fabbbea3da62ffacede9cde2356cdf80c')
        images = [{'path': 'uploads/猫😀:|.jpg', 'type': 'MiStAkE'}, {'path': 'uploads/a.jpg', 'type': 'mistake'}, {'path': 'uploads/猫😀:|.jpg', 'type': 'MiStAkE'}]
        self.assertEqual(returned_digest('学😀', '备注:|😀', '退回中文|:', images), '141ae46614cbe29dcd08b781eb417f749ab49822e12d7faa3f387ae14f919153')
        self.assertNotEqual(returned_digest('学😀', '备注:|😀', '退回中文|:', list(reversed(images[1:]))), returned_digest('学😀', '备注:|😀', '退回中文|:', images))


if __name__ == '__main__':
    unittest.main()
