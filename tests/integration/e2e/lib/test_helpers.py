import subprocess
import json
import time
import os
import sys
import tempfile
import uuid
import sqlite3

SERVICES = {
    "mock_s3": "http://localhost:8333",
    "mock_identity": "http://localhost:5020",
    "user_portal": "http://localhost:5003",
    "teacher_portal": "http://localhost:5004",
    "student": "http://localhost:5005",
    "mistake_grpc": "http://localhost:5006",
    "mistake_http": "http://localhost:5007",
    "admin_portal": "http://localhost:5021",
}

ADMIN_API_KEY = "test-admin-key-2026"

STUDENT_PHONE = "13800001111"
TEACHER_PHONE = "13800002222"
SMS_CODE = "123456"  # MockIdentity 固定验证码

# Fixed GUIDs used as identity account IDs (Student service requires GUID format)
STUDENT_ACCOUNT_ID = "00000000-0000-0000-0000-000000000001"
TEACHER_ACCOUNT_ID = "00000000-0000-0000-0000-000000000002"

USER_TEL = STUDENT_PHONE
USER_PASSWORD = ""
TEACHER_USERNAME = "测试教师"
TEACHER_PASSWORD = ""

BASE_URL = SERVICES["student"]

FIXTURES_DIR = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(__file__))), "fixtures")


def run_cmd(cmd, check=False):
    result = subprocess.run(cmd, shell=True, capture_output=True, text=True)
    if check and result.returncode != 0:
        raise RuntimeError(f"Command failed: {cmd}\nstderr: {result.stderr}")
    return result.returncode, result.stdout, result.stderr


def curl(method, url, headers=None, data=None, raw=False, token=None):
    cmd_parts = ["curl", "-s", "-X", method, url]
    if headers:
        for k, v in headers.items():
            cmd_parts.extend(["-H", f"{k}: {v}"])
    if token:
        cmd_parts.extend(["-H", f"Authorization: Bearer {token}"])
    if data is not None:
        payload = json.dumps(data) if isinstance(data, (dict, list)) else data
        cmd_parts.extend(["-d", payload])
    result = subprocess.run(cmd_parts, capture_output=True, text=True)
    stdout = result.stdout
    if raw:
        return stdout
    if not stdout:
        return None
    try:
        return json.loads(stdout)
    except (json.JSONDecodeError, ValueError):
        return stdout


def curl_upload(url, file_path, token=None, field_name="file"):
    cmd_parts = ["curl", "-s", "-X", "POST", url]
    if token:
        cmd_parts.extend(["-H", f"Authorization: Bearer {token}"])
    cmd_parts.extend(["-F", f"{field_name}=@{file_path};type=image/png"])
    result = subprocess.run(cmd_parts, capture_output=True, text=True)
    stdout = result.stdout
    try:
        return json.loads(stdout) if stdout else None
    except (json.JSONDecodeError, ValueError):
        return stdout


def _make_unique_image(fixture="test_image.png"):
    """Create a temporary copy of a fixture image with random bytes appended.

    The Student service detects duplicate uploads by SHA256 hash. Appending
    random bytes after the PNG IEND chunk changes the hash without affecting
    image rendering, ensuring each upload is treated as a new image.
    Returns the path to the temporary file (caller should clean up).
    """
    src = os.path.join(FIXTURES_DIR, fixture)
    if not os.path.exists(src):
        src = os.path.join(FIXTURES_DIR, "test_image.png")
    with open(src, "rb") as f:
        data = f.read()
    # Append random bytes after PNG IEND — image viewers ignore trailing data
    unique_suffix = uuid.uuid4().bytes + b"\n"
    fd, tmp_path = tempfile.mkstemp(suffix=".png")
    try:
        with os.fdopen(fd, "wb") as f:
            f.write(data)
            f.write(unique_suffix)
    except Exception:
        os.unlink(tmp_path)
        raise
    return tmp_path


def grpc_call(method, data, proto_path=None):
    if proto_path is None:
        repo_root = os.environ.get("REPO_ROOT", _find_repo_root())
        proto_path = os.path.join(repo_root, "src/services/ruoyu.student/src/Contract/Protos")
    cmd = f'grpcurl -plaintext -import-path {proto_path} -proto student.proto -d \'{json.dumps(data)}\' localhost:5005 {method}'
    code, stdout, stderr = run_cmd(cmd)
    if not stdout:
        return None
    try:
        return json.loads(stdout)
    except (json.JSONDecodeError, ValueError):
        print(f"  GRPC Error: {stderr}", file=sys.stderr)
        return None


def grpc_call_mistake(method, data, proto_path=None):
    """Call Mistake gRPC service.

    Note: mistake.proto imports "Protos/mistake.common.proto", so the
    import-path must be the Contract directory (parent of Protos/),
    and the proto file is referenced as "Protos/mistake.proto".
    """
    if proto_path is None:
        repo_root = os.environ.get("REPO_ROOT", _find_repo_root())
        proto_path = os.path.join(repo_root, "src/services/ruoyu.mistake/src/Contract")
    cmd = f'grpcurl -plaintext -import-path {proto_path} -proto Protos/mistake.proto -d \'{json.dumps(data)}\' localhost:5006 {method}'
    code, stdout, stderr = run_cmd(cmd)
    if not stdout:
        return None
    try:
        return json.loads(stdout)
    except (json.JSONDecodeError, ValueError):
        print(f"  GRPC Error: {stderr}", file=sys.stderr)
        return None


# Upload status enum name → integer value (matches Student service's UploadStatus enum)
_UPLOAD_STATUS_MAP = {
    "PENDING": 1, "PROCESSING": 2, "UNDER_REVIEW": 3,
    "FAILED": 4, "RETURNED": 5,
    # Also accept numeric strings just in case
    "1": 1, "2": 2, "3": 3, "4": 4, "5": 5,
}


def _normalize_status(record):
    """Convert gRPC enum string status to integer (in-place)."""
    if record and isinstance(record, dict) and 'status' in record:
        s = record['status']
        if isinstance(s, str):
            record['status'] = _UPLOAD_STATUS_MAP.get(s.upper(), 0)
        elif isinstance(s, str) and s.isdigit():
            record['status'] = int(s)
    return record


def get_upload_record(upload_record_id, student_id=None):
    """Get upload record via Student gRPC service.

    Requires both record_id and student_id (Student gRPC enforces both).
    If student_id is omitted, falls back to Admin Portal HTTP API.
    Returns the record with status normalized to integer.
    """
    if student_id:
        resp = grpc_call(
            "ruoyu.study.student.v1.StudentLearningGrpcService/GetUploadRecord",
            {"record_id": upload_record_id, "student_id": student_id}
        )
        return _normalize_status(resp)
    # Fallback: query Admin Portal list endpoint and find by ID
    resp = curl("GET",
                f"{SERVICES['admin_portal']}/api/admin/oss-upload-records?pageSize=100",
                headers={"X-Admin-API-Key": ADMIN_API_KEY})
    if resp and isinstance(resp, dict):
        items = resp.get('items', resp.get('data', []))
        for item in items:
            if item.get('id') == upload_record_id or item.get('recordId') == upload_record_id:
                return _normalize_status(item)
    return None


# Mistake ReviewStatus enum name → integer value (matches mistake.common.proto)
_REVIEW_STATUS_MAP = {
    "REVIEW_STATUS_UNSPECIFIED": 0,
    "REVIEW_STATUS_PENDING_REVIEW": 1,
    "REVIEW_STATUS_CONFIRMED": 2,
    "REVIEW_STATUS_REJECTED": 3,
}


def _normalize_review_status(items):
    """Convert gRPC enum string reviewStatus to integer (in-place)."""
    if not items:
        return items
    for item in items:
        if isinstance(item, dict) and 'reviewStatus' in item:
            s = item['reviewStatus']
            if isinstance(s, str):
                item['reviewStatus'] = _REVIEW_STATUS_MAP.get(s.upper(), 0)
    return items


def get_mistake_items_by_upload(upload_record_id):
    """Get mistake items by upload record ID via Mistake gRPC service."""
    resp = grpc_call_mistake(
        "ruoyu.study.mistake.v1.MistakeGrpcService/GetMistakeItemsByUpload",
        {"source_upload_id": upload_record_id}
    )
    if resp and isinstance(resp, dict):
        items = resp.get('items', [])
        _normalize_review_status(items)
    elif resp and isinstance(resp, list):
        _normalize_review_status(resp)
    return resp


def admin_login():
    """Login as admin via MockIdentity. Returns JWT token."""
    result = curl("POST", f"{SERVICES['mock_identity']}/api/auth/login",
                  headers={"Content-Type": "application/json"},
                  data={"username": "admin", "password": "admin123"})
    if result and result.get('accessToken'):
        return result['accessToken']
    return None


def sms_login(phone=None, role=None, code=None):
    """Login via SMS directly against MockIdentity. Returns JWT token.

    Bypasses UserPortal/TeacherPortal sms-login endpoints (which require
    real Identity gRPC on 5001) and obtains tokens directly from MockIdentity.
    The token is signed with the same issuer/audience as real Identity,
    so UserPortal/TeacherPortal accept it via JWKS auto-discovery.
    """
    phone = phone or STUDENT_PHONE
    code = code or SMS_CODE
    result = curl("POST", f"{SERVICES['mock_identity']}/api/auth/sms-login",
                  headers={"Content-Type": "application/json"},
                  data={"phone": phone, "code": code, "role": role or "student"})
    if result and result.get('accessToken'):
        return result['accessToken']
    return None


def get_or_create_student(student_user_id):
    result = grpc_call(
        "ruoyu.study.student.v1.StudentLearningGrpcService.GetStudentsByIdentityAccountId",
        {"account_id": student_user_id}
    )
    if result and result.get('students'):
        return result['students'][0]['id']
    create_result = grpc_call(
        "ruoyu.study.student.v1.StudentLearningGrpcService.CreateStudent",
        {"name": "测试学生", "grade": "GRADE_PRIMARY_3",
         "identity_account_ids": [student_user_id]}
    )
    return create_result['id'] if create_result else None


def register_teacher(teacher_user_id, phone=None, subjects=None, username=None):
    """Register a teacher in TeacherPortal.

    The teacher_user_id must match the JWT 'sub' claim that MockIdentity
    emits for this teacher (which is the phone number). Tests call this
    with teacher_user_id="teacher" for historical reasons, so we override
    it with the phone number to ensure GetTeacherSubjects() can find the
    registered subjects.
    """
    phone = phone or TEACHER_PHONE
    subjects = subjects or [3]
    username = username or "测试教师"
    # Use phone as userId so it matches the JWT 'sub' claim from MockIdentity
    effective_user_id = phone
    result = curl("POST", f"{SERVICES['teacher_portal']}/api/admin/teachers/by-user",
                  headers={"Content-Type": "application/json", "X-Admin-Key": ADMIN_API_KEY},
                  data={"userId": effective_user_id, "phone": phone,
                        "subjects": subjects, "username": username})
    curl("PUT", f"{SERVICES['teacher_portal']}/api/admin/teachers/{effective_user_id}/subjects",
         headers={"Content-Type": "application/json", "X-Admin-Key": ADMIN_API_KEY},
         data={"subjects": subjects})
    return result


def upload_image(student_token, student_id, fixture="test_image.png"):
    tmp_path = _make_unique_image(fixture)
    try:
        part_result = curl_upload(f"{SERVICES['user_portal']}/api/image/upload-part",
                                  tmp_path, token=student_token)
        if not part_result or 'partId' not in part_result:
            raise RuntimeError(f"Upload part failed: {part_result}")
        part_id = part_result['partId']

        upload_result = curl("POST", f"{SERVICES['user_portal']}/api/image/upload",
                             headers={"Content-Type": "application/json",
                                      "Authorization": f"Bearer {student_token}"},
                             data={"studentId": student_id, "partIds": [part_id]})
        if not upload_result or 'uploadRecordId' not in upload_result:
            raise RuntimeError(f"Upload commit failed: {upload_result}")
        return upload_result['uploadRecordId']
    finally:
        if os.path.exists(tmp_path):
            os.unlink(tmp_path)


def assign_mistake(upload_record_id, student_id, subject=3, grade=3, classification=2, image_indices=None):
    if image_indices is None:
        image_indices = [0]
    return curl("POST",
                f"{SERVICES['admin_portal']}/api/admin/oss-upload-records/{upload_record_id}/assign",
                headers={"Content-Type": "application/json", "X-Admin-API-Key": ADMIN_API_KEY},
                data={
                    "studentId": student_id,
                    "assignments": [
                        {
                            "imageIndices": image_indices,
                            "subject": subject,
                            "grade": grade
                        }
                    ]
                })


def review_mistake(teacher_token, mistake_item_id, status=2, comment=""):
    return curl("POST", f"{SERVICES['teacher_portal']}/api/mistake/review-item",
                headers={"Content-Type": "application/json",
                         "Authorization": f"Bearer {teacher_token}"},
                data={"id": mistake_item_id, "reviewStatus": status,
                      "reviewComment": comment})


def complete_review(teacher_token, upload_record_id, reviewer_id=None):
    """Complete upload review via Mistake gRPC (CompleteUploadReview).

    This triggers image migration from uploads/ to mistakes/ and returns
    the list of image paths to remove from the upload record.
    """
    if reviewer_id is None:
        reviewer_id = TEACHER_PHONE
    return grpc_call_mistake(
        "ruoyu.study.mistake.v1.MistakeGrpcService/CompleteUploadReview",
        {"source_upload_id": upload_record_id, "reviewer_id": reviewer_id}
    )


def get_review_detail(teacher_token, upload_record_id):
    return curl("GET",
                f"{SERVICES['teacher_portal']}/api/mistake/review-detail/{upload_record_id}",
                headers={"Authorization": f"Bearer {teacher_token}"})


def get_pending_reviews(teacher_token, page=1, page_size=20, **kwargs):
    params = f"page={page}&pageSize={page_size}"
    for k, v in kwargs.items():
        params += f"&{k}={v}"
    return curl("GET",
                f"{SERVICES['teacher_portal']}/api/mistake/pending-reviews?{params}",
                headers={"Authorization": f"Bearer {teacher_token}"})


def _sqlite_delete(db_path, statements):
    """Execute DELETE statements on a SQLite DB using Python's built-in sqlite3 module.

    Uses Python's stdlib sqlite3 — no external sqlite3 CLI dependency.
    Works cross-platform (Windows/Mac/Linux) without extra installs.
    """
    if not os.path.exists(db_path):
        return
    try:
        conn = sqlite3.connect(db_path)
        try:
            cur = conn.cursor()
            for stmt in statements:
                try:
                    cur.execute(stmt)
                except sqlite3.OperationalError:
                    # Table may not exist yet (fresh DB) — skip
                    pass
            conn.commit()
        finally:
            conn.close()
    except sqlite3.Error as e:
        print(f"  [warn] clean_db: failed to clean {db_path}: {e}", file=sys.stderr)


def clean_db():
    """Clean test data via Python sqlite3 module (E2E services run with
    ASPNETCORE_ENVIRONMENT=Testing, which uses SQLite files defined in
    appsettings.Testing.json).

    Uses Python's built-in sqlite3 — no external sqlite3 CLI required.
    Cross-platform compatible (Windows/Mac/Linux).
    Business PostgreSQL databases are never touched — zero data risk.
    """
    repo_root = _find_repo_root()
    sqlite_paths = {
        "student": os.path.join(repo_root, "src/services/ruoyu.student/src/Host/data/student.db"),
        "mistake": os.path.join(repo_root, "src/services/ruoyu.mistake/src/Host/data/mistake.db"),
        "teacher": os.path.join(repo_root, "src/teacher_portal/backend/TeacherWebApi/data/sqlite/ruoyu_teacher.db"),
    }

    # Student DB: clear all test tables
    _sqlite_delete(sqlite_paths["student"], [
        "DELETE FROM image_fingerprint",
        "DELETE FROM image_upload_record",
        "DELETE FROM check_in_item",
        "DELETE FROM check_in",
        "DELETE FROM student_open_subjects",
        "DELETE FROM student_user_mapping",
        "DELETE FROM student_profile",
    ])

    # Mistake DB: clear all test tables
    _sqlite_delete(sqlite_paths["mistake"], [
        "DELETE FROM mistake_practice",
        "DELETE FROM process_log",
        "DELETE FROM mistake_item",
    ])

    # Teacher DB: clear teacher accounts and subjects
    _sqlite_delete(sqlite_paths["teacher"], [
        "DELETE FROM teacher_subjects",
        "DELETE FROM teacher_accounts",
    ])


def clean_oss():
    use_local_oss = os.environ.get("USE_LOCAL_OSS", "false").lower() in ("1", "true", "yes")
    if use_local_oss:
        import shutil
        oss_path = os.environ.get("OSS_LOCAL_PATH", os.path.join(_find_repo_root(), "data/oss"))
        if os.path.exists(oss_path):
            shutil.rmtree(oss_path)
        os.makedirs(oss_path, exist_ok=True)
        return
    cmd = """curl -s "http://localhost:8333/ruoyu-study" | python3 -c "
import sys, xml.etree.ElementTree as ET, os
tree = ET.parse(sys.stdin)
root = tree.getroot()
keys = [k.find('Key').text for k in root.findall('Contents') if k.find('Key') is not None]
for key in keys:
    os.system(f'curl -s -X DELETE \"http://localhost:8333/ruoyu-study/{key}\" > /dev/null')
"
"""
    run_cmd(cmd)


def clean_all():
    clean_oss()
    clean_db()
    time.sleep(1)


def wait_for_service(url, name, max_attempts=30):
    print(f"等待 {name} 服务启动...")
    for attempt in range(max_attempts):
        code, _, _ = run_cmd(f"curl -s -o /dev/null -w '%{{http_code}}' {url}/health")
        if code == 0 and _:
            print(f"  ✅ {name} 已就绪")
            return True
        time.sleep(2)
    print(f"  ❌ {name} 启动超时")
    return False


class TestResult:
    def __init__(self):
        self.passed = 0
        self.failed = 0
        self.results = []

    def check(self, name, actual, expected):
        ok = actual == expected
        status = "✅" if ok else "❌"
        msg = f"  {status} {name}: {actual} / {expected}"
        print(msg)
        self.results.append({"name": name, "ok": ok, "actual": actual, "expected": expected})
        if ok:
            self.passed += 1
        else:
            self.failed += 1
        return ok

    def ok(self, name):
        self.results.append({"name": name, "ok": True, "actual": True, "expected": True})
        self.passed += 1
        print(f"  ✅ {name}")

    def fail(self, name, detail=""):
        self.results.append({"name": name, "ok": False, "actual": False, "expected": True})
        self.failed += 1
        print(f"  ❌ {name}: {detail}")

    def summary(self):
        total = self.passed + self.failed
        print(f"\n{'='*60}")
        print(f"📊 测试摘要: {self.passed}/{total} 通过")
        if self.failed > 0:
            print(f"\n❌ 失败项:")
            for r in self.results:
                if not r["ok"]:
                    print(f"  - {r['name']}: 期望 {r['expected']}, 实际 {r['actual']}")
        print(f"{'='*60}")
        return self.failed == 0


def _find_repo_root():
    current = os.path.dirname(os.path.abspath(__file__))
    while current != "/":
        if os.path.exists(os.path.join(current, ".git")):
            return current
        current = os.path.dirname(current)
    return os.getcwd()


t = TestResult()


# ========== E2E 03/04 helper functions ==========

def login_admin():
    """Login as admin and return token"""
    return admin_login()


def login_user():
    """Login as student user and return token"""
    token = sms_login(phone=USER_TEL, role="student")
    if token:
        return token
    return None


def login_teacher():
    """Login as teacher and return token"""
    token = sms_login(phone=TEACHER_PHONE, role="teacher")
    if token:
        return token
    return None


def get_presigned_url():
    """Get a presigned URL from the mock S3 server for uploading"""
    resp = curl("GET", f"{SERVICES['mock_s3']}/presign")
    return resp


def upload_staging_image(presigned_data, filename, fixture="test_image.png"):
    """Upload a test image to staging using presigned URL.

    Creates a unique copy of the fixture image (random bytes appended) so the
    SHA256 hash differs across calls, avoiding the duplicate-fingerprint
    short-circuit in UploadImagesFromStagingAsync.
    """
    tmp_path = _make_unique_image(fixture)
    try:
        if presigned_data and isinstance(presigned_data, dict):
            upload_url = presigned_data.get("uploadUrl") or presigned_data.get("url")
            key = presigned_data.get("key") or presigned_data.get("objectKey")
            if upload_url and key:
                code, _, _ = run_cmd(f"curl -s -X PUT '{upload_url}' -T '{tmp_path}'")
                return key
        return f"staging/{filename}.png"
    finally:
        if os.path.exists(tmp_path):
            os.unlink(tmp_path)


def submit_images(student_id, image_paths):
    """Submit uploaded images to create an image_upload_record via gRPC"""
    repo_root = os.environ.get("REPO_ROOT", _find_repo_root())
    proto_path = os.path.join(repo_root, "src/services/ruoyu.student/src/Contract/Protos")
    method = "ruoyu.study.student.v1.StudentLearningGrpcService/UploadImagesByPaths"
    data = json.dumps({"student_id": student_id, "staging_paths": image_paths})
    cmd = f'grpcurl -plaintext -import-path {proto_path} -proto student.proto -d \'{data}\' localhost:5005 {method}'
    code, stdout, stderr = run_cmd(cmd)
    if not stdout:
        return {}
    try:
        result = json.loads(stdout)
        record = result.get("record", {})
        return {"uploadRecordId": record.get("id", ""), "success": result.get("success", False)}
    except (json.JSONDecodeError, ValueError):
        return {}
