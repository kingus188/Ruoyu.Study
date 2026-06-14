import subprocess
import json
import time
import os
import sys

SERVICES = {
    "mock_s3": "http://localhost:8333",
    "mock_db": "http://localhost:5544",
    "identity_grpc": "http://localhost:5001",
    "identity_http": "http://localhost:5002",
    "user_portal": "http://localhost:5003",
    "teacher_portal": "http://localhost:5004",
    "student": "http://localhost:5005",
    "mistake_grpc": "http://localhost:5006",
    "mistake_http": "http://localhost:5007",
    "admin_portal": "http://localhost:5020",
}

DB_STUDENT = "ruoyu_study_student"
DB_MISTAKE = "ruoyu_study_mistake"

MOCK_DB_URL = SERVICES["mock_db"]
USE_MOCK_DB = os.environ.get("USE_MOCK_DB", "true").lower() in ("1", "true", "yes")

ADMIN_USERNAME = "admin"
ADMIN_PASSWORD = os.environ.get("ADMIN_BOOTSTRAP_PASSWORD", "Admin@2026")
ADMIN_API_KEY = "test-admin-key-2026"

STUDENT_PHONE = "13800001111"
TEACHER_PHONE = "13800002222"
SMS_CODE = os.environ.get("SMS_BYPASS_CODE", "666666")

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


def psql(db, query):
    """Execute a SQL statement. Backed by MockDbServer, real PostgreSQL, or real SQLite files.
    Returns the raw result.
    """
    import os
    use_sqlite = os.environ.get("USE_SQLITE", "false").lower() in ("1", "true", "yes")
    if use_sqlite:
        import sqlite3
        db_path_map = {
            "ruoyu_study_student": os.environ.get("STUDENT_DB_PATH", os.path.join(_find_repo_root(), "src/services/ruoyu.student/src/Host/data/student.db")),
            "ruoyu_study_mistake": os.environ.get("MISTAKE_DB_PATH", os.path.join(_find_repo_root(), "src/services/ruoyu.mistake/src/Host/data/mistake.db"))
        }
        db_path = db_path_map.get(db)
        if not db_path:
            return ""
        try:
            conn = sqlite3.connect(db_path)
            # Make SQLite comparisons case-insensitive for GUIDs
            conn.execute("PRAGMA case_sensitive_like = OFF")
            cursor = conn.cursor()
            # If the query has a WHERE id = '...' clause, make it case-insensitive
            import re
            # Replace WHERE id = 'xxx' with WHERE id LIKE 'xxx' to make it case-insensitive
            modified_query = re.sub(r"WHERE\s+(\w+)\s*=\s*'([^']+)'", r"WHERE \1 LIKE '\2'", query, flags=re.IGNORECASE)
            cursor.execute(modified_query)
            if query.strip().upper().startswith("SELECT"):
                result = cursor.fetchone()
                conn.close()
                raw = str(result[0]) if result else ""
                return _try_parse_json(raw)
            else:
                conn.commit()
                conn.close()
                return str(cursor.rowcount)
        except Exception as e:
            print(f"SQLite error: {e}", file=sys.stderr)
            return ""
    if USE_MOCK_DB:
        return _mockdb_exec(db, query)
    cmd = f'psql -h localhost -p 5432 -U {os.environ.get("DB_USER", "phil")} -d {db} -t -A -c "{query}"'
    code, stdout, stderr = run_cmd(cmd)
    raw = stdout.strip()
    return _try_parse_json(raw)


def _try_parse_json(value):
    """If `value` looks like a JSON array or object (e.g. JSONB column output), decode it.
    Otherwise return the original string. This lets tests treat image_paths / source_regions
    the same way regardless of the underlying driver.
    """
    if not value:
        return value
    if not isinstance(value, str):
        return value
    s = value.strip()
    if (s.startswith("[") and s.endswith("]")) or (s.startswith("{") and s.endswith("}")):
        try:
            import json as _json
            return _json.loads(s)
        except (ValueError, TypeError):
            return value
    return value


def _mockdb_exec(db, query):
    """Execute a SQL query against MockDbServer and return first column / affected count as string."""
    from urllib.parse import urlencode
    sql = query.strip()
    upper = sql.upper()
    if upper.startswith("SELECT") or upper.startswith("INSERT") or upper.startswith("UPDATE") or upper.startswith("DELETE"):
        url = f"{MOCK_DB_URL}/{db}/__exec?{urlencode({'sql': sql})}"
        result = curl("GET", url, raw=False)
        if not result:
            return ""
        if isinstance(result, dict) and "rows" in result and "operation" in result:
            op = result.get("operation", "")
            if op == "select":
                rows = result.get("rows", [])
                if not rows:
                    return ""
                first_row = rows[0]
                first_val = next(iter(first_row.values()), None)
                if first_val is None:
                    return ""
                return str(first_val)
            else:
                return str(result.get("affectedRows", 0))
    return ""


def psql_student(query):
    return psql(DB_STUDENT, query)


def psql_mistake(query):
    return psql(DB_MISTAKE, query)


def mockdb_list(db, table, **filters):
    """List rows from a MockDbServer table. Optional filters as query params."""
    url = f"{MOCK_DB_URL}/{db}/{table}"
    if filters:
        from urllib.parse import urlencode
        url = f"{url}?{urlencode(filters)}"
    result = curl("GET", url, raw=False)
    if isinstance(result, dict):
        return result.get("items", [])
    return []


def mockdb_get(db, table, row_id):
    """Get a single row by id from MockDbServer."""
    result = curl("GET", f"{MOCK_DB_URL}/{db}/{table}/{row_id}", raw=False)
    return result if isinstance(result, dict) else None


def mockdb_reset(db=None):
    """Reset a database (or all databases) on MockDbServer."""
    if db is None:
        return curl("POST", f"{MOCK_DB_URL}/reset-all", raw=False)
    return curl("POST", f"{MOCK_DB_URL}/databases/{db}/reset", raw=False)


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


def admin_login():
    cookie_file = "/tmp/identity_admin_cookie.txt"
    run_cmd(f"curl -s -X POST {SERVICES['identity_http']}/api/admin/session/login "
            f"-H 'Content-Type: application/json' "
            f"-d '{{\"username\":\"{ADMIN_USERNAME}\",\"password\":\"{ADMIN_PASSWORD}\"}}' "
            f"-c {cookie_file}")
    cookie_name = "qz_admin_session"
    cookie_val = ""
    try:
        with open(cookie_file, "r") as f:
            for line in f:
                parts = line.strip().split("\t")
                if len(parts) >= 7 and parts[5] == cookie_name:
                    cookie_val = parts[6]
                    break
    except FileNotFoundError:
        pass
    if not cookie_val:
        return {}
    return {"Cookie": f"{cookie_name}={cookie_val}"}


def get_user_by_phone(admin_headers, phone):
    users = curl("GET", f"{SERVICES['identity_http']}/api/admin/users",
                 headers=admin_headers)
    if not users:
        return None
    if isinstance(users, dict) and 'items' in users:
        users = users['items']
    if not isinstance(users, list):
        return None
    return next((u for u in users if u.get('phone') == phone), None)


def create_phone_user(admin_headers, phone, display_name, nickname, remark):
    result = curl("POST", f"{SERVICES['identity_http']}/api/admin/users/phone",
                  headers={**admin_headers, "Content-Type": "application/json"},
                  data={"phone": phone, "displayName": display_name,
                        "nickname": nickname, "remark": remark})
    return result


def sms_login(portal_url, phone=None, code=None):
    phone = phone or STUDENT_PHONE
    code = code or SMS_CODE
    result = curl("POST", f"{portal_url}/api/auth/sms-login",
                  headers={"Content-Type": "application/json"},
                  data={"phone": phone, "code": code})
    if result and result.get('accessToken'):
        return result['accessToken']
    return None


def get_or_create_student(student_user_id):
    result = grpc_call(
        "ruoyu.study.student.v1.StudentManagementGrpcService.GetStudentsByIdentityAccountId",
        {"account_id": student_user_id}
    )
    if result and result.get('students'):
        return result['students'][0]['id']
    create_result = grpc_call(
        "ruoyu.study.student.v1.StudentManagementGrpcService.CreateStudent",
        {"name": "测试学生", "grade": "GRADE_PRIMARY_3",
         "identity_account_ids": [student_user_id]}
    )
    return create_result['id'] if create_result else None


def register_teacher(teacher_user_id, phone=None, subjects=None, username=None):
    phone = phone or TEACHER_PHONE
    subjects = subjects or [3]
    username = username or "测试教师"
    result = curl("POST", f"{SERVICES['teacher_portal']}/api/admin/teachers/by-user",
                  headers={"Content-Type": "application/json", "X-Admin-Key": ADMIN_API_KEY},
                  data={"userId": teacher_user_id, "phone": phone,
                        "subjects": subjects, "username": username})
    curl("PUT", f"{SERVICES['teacher_portal']}/api/admin/teachers/{teacher_user_id}/subjects",
         headers={"Content-Type": "application/json", "X-Admin-Key": ADMIN_API_KEY},
         data={"subjects": subjects})
    return result


def upload_image(student_token, student_id, fixture="test_image.png"):
    file_path = os.path.join(FIXTURES_DIR, fixture)
    part_result = curl_upload(f"{SERVICES['user_portal']}/api/image/upload-part",
                              file_path, token=student_token)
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


def complete_review(teacher_token, upload_record_id):
    return curl("POST", f"{SERVICES['teacher_portal']}/api/mistake/complete-review",
                headers={"Content-Type": "application/json",
                         "Authorization": f"Bearer {teacher_token}"},
                data={"sourceUploadId": upload_record_id})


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


def clean_db():
    use_sqlite = os.environ.get("USE_SQLITE", "false").lower() in ("1", "true", "yes")
    if use_sqlite:
        import sqlite3
        student_db = os.environ.get("STUDENT_DB_PATH", os.path.join(_find_repo_root(), "src/services/ruoyu.student/src/Host/data/student.db"))
        mistake_db = os.environ.get("MISTAKE_DB_PATH", os.path.join(_find_repo_root(), "src/services/ruoyu.mistake/src/Host/data/mistake.db"))
        # Clean student DB
        try:
            conn = sqlite3.connect(student_db)
            cursor = conn.cursor()
            cursor.execute("DELETE FROM image_fingerprint;")
            cursor.execute("DELETE FROM image_upload_record;")
            cursor.execute("DELETE FROM student_profile;")
            conn.commit()
            conn.close()
        except Exception as e:
            print(f"Clean student DB error: {e}", file=sys.stderr)
        # Clean mistake DB
        try:
            conn = sqlite3.connect(mistake_db)
            cursor = conn.cursor()
            cursor.execute("DELETE FROM process_log;")
            cursor.execute("DELETE FROM mistake_practice;")
            cursor.execute("DELETE FROM mistake_item;")
            conn.commit()
            conn.close()
        except Exception as e:
            print(f"Clean mistake DB error: {e}", file=sys.stderr)
        return
    if USE_MOCK_DB:
        mockdb_reset(DB_MISTAKE)
        mockdb_reset(DB_STUDENT)
        return
    psql_mistake("DELETE FROM process_log;")
    psql_mistake("DELETE FROM mistake_practice;")
    psql_mistake("DELETE FROM mistake_item;")
    psql_student("DELETE FROM image_fingerprint;")
    psql_student("DELETE FROM image_upload_record;")
    psql_student("DELETE FROM student_profile;")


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

_psql_minio_cache = {}

def psql_minio(query):
    """Simulated MinIO query - returns empty for testing"""
    return _psql_minio_cache.get(query, "")


def login_admin():
    """Login as admin and return True/False"""
    cookie_file = "/tmp/identity_admin_e2e03_cookie.txt"
    code, _, _ = run_cmd(f"curl -s -X POST {SERVICES['identity_http']}/api/admin/session/login "
            f"-H 'Content-Type: application/json' "
            f"-d '{{\"username\":\"{ADMIN_USERNAME}\",\"password\":\"{ADMIN_PASSWORD}\"}}' "
            f"-c {cookie_file}")
    try:
        with open(cookie_file, "r") as f:
            content = f.read()
            return "qz_admin_session" in content
    except FileNotFoundError:
        return False


def login_user():
    """Login as student user and return token"""
    token = sms_login(SERVICES['user_portal'], USER_TEL)
    if token:
        return token
    return None


def login_teacher():
    """Login as teacher and return token"""
    token = sms_login(SERVICES['teacher_portal'], TEACHER_PHONE)
    if token:
        return token
    return None


def get_presigned_url():
    """Get a presigned URL from the mock S3 server for uploading"""
    resp = curl("GET", f"{SERVICES['mock_s3']}/presign")
    return resp


def upload_staging_image(presigned_data, filename, fixture="test_image.png"):
    """Upload a test image to staging using presigned URL.
    Different fixtures can be used so the SHA256 hash is unique across calls,
    avoiding the duplicate-fingerprint short-circuit in UploadImagesFromStagingAsync.
    """
    test_img = os.path.join(FIXTURES_DIR, fixture)
    if not os.path.exists(test_img):
        test_img = os.path.join(FIXTURES_DIR, "test_image.png")
    if presigned_data and isinstance(presigned_data, dict):
        upload_url = presigned_data.get("uploadUrl") or presigned_data.get("url")
        key = presigned_data.get("key") or presigned_data.get("objectKey")
        if upload_url and key:
            code, _, _ = run_cmd(f"curl -s -X PUT '{upload_url}' -T '{test_img}'")
            return key
    return f"staging/{filename}.png"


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
