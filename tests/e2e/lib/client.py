#!/usr/bin/env python3
"""Small standard-library client for the production-like E2E environment."""

from __future__ import annotations

import json
import os
import time
import uuid
from pathlib import Path
from typing import Any, Dict, Iterable, List, Optional, Set, Tuple
from urllib import error, parse, request

from .admin_session import AdminError, AdminSessionTransport


# E2E targets are normally private LAN addresses.  Do not let a developer's
# HTTP(S)_PROXY setting route them through an external proxy (which can turn a
# healthy local response into a misleading 502).
_DIRECT_OPENER = request.build_opener(request.ProxyHandler({}))


class ApiError(RuntimeError):
    def __init__(self, method: str, url: str, status: int, body: Any):
        self.method = method
        self.url = url
        self.status = status
        self.body = body
        detail = body if isinstance(body, str) else json.dumps(body, ensure_ascii=False)
        super().__init__(f"{method} {url} -> HTTP {status}: {detail[:500]}")


def _required(name: str) -> str:
    value = os.environ.get(name, "").strip()
    if not value:
        raise RuntimeError(f"缺少环境变量 {name}，请参阅 tests/e2e/README.md")
    return value


def _base_url(name: str, base: str, default_port: str) -> str:
    return os.environ.get(name, f"{base}:{default_port}").rstrip("/")


def _unwrap(value: Any) -> Any:
    if isinstance(value, dict) and "data" in value:
        return value["data"]
    return value


def _status_value(value: Any) -> int:
    if isinstance(value, int):
        return value
    mapping = {
        "PENDING": 1,
        "PROCESSING": 2,
        "UNDER_REVIEW": 3,
        "FAILED": 4,
        "RETURNED": 5,
    }
    return mapping.get(str(value).upper(), int(value) if str(value).isdigit() else 0)


class E2EClient:
    """API client and scoped cleanup for one E2E case.

    The client deliberately does not start/stop services or reset databases. The
    target is the already-running production-like test environment.
    """

    def __init__(self) -> None:
        base = _required("E2E_BASE_URL").rstrip("/")
        self.admin_url = _required("E2E_ADMIN_URL")
        self._admin = AdminSessionTransport(self.admin_url, _required("E2E_ADMIN_SESSION_FILE"), os.environ.get("E2E_CA_BUNDLE_FILE"))
        self.user_url = _base_url("E2E_USER_URL", base, "5003")
        self.teacher_url = _base_url("E2E_TEACHER_URL", base, "5004")
        self.student_url = _base_url("E2E_STUDENT_URL", base, "5005")
        self.mistake_url = _base_url("E2E_MISTAKE_URL", base, "5007")
        self.fixture_dir = Path(
            os.environ.get(
                "E2E_FIXTURE_DIR",
                Path(__file__).resolve().parents[2] / "integration" / "fixtures",
            )
        )
        self.sms_code = os.environ.get("E2E_SMS_CODE", "666666")
        self.student_phone = _required("E2E_STUDENT_PHONE")
        self.teacher_phone = _required("E2E_TEACHER_PHONE")
        self.created_mistake_ids: Set[str] = set()
        self.scoped_student_id: Optional[str] = None
        self.scoped_existing_upload_ids: Set[str] = set()
        self.created_student_id: Optional[str] = None
        self.added_teacher_subject: Optional[Tuple[str, int]] = None
        self.created_upload_ids: Set[str] = set()
        self.cleanup_errors: List[str] = []

    @staticmethod
    def _join(base: str, path: str) -> str:
        return f"{base.rstrip('/')}/{path.lstrip('/')}"

    @staticmethod
    def _headers(token: Optional[str], headers: Optional[Dict[str, str]]) -> Dict[str, str]:
        result = {"Accept": "application/json"}
        if headers:
            result.update(headers)
        if token:
            result["Authorization"] = f"Bearer {token}"
        return result

    def call(
        self,
        method: str,
        base: str,
        path: str,
        *,
        token: Optional[str] = None,
        payload: Any = None,
        raw_body: Optional[bytes] = None,
        headers: Optional[Dict[str, str]] = None,
    ) -> Any:
        candidate = parse.urlsplit(base)
        admin = parse.urlsplit(self.admin_url)
        if (candidate.scheme.lower(), candidate.hostname, candidate.port or (443 if candidate.scheme == "https" else 80)) == (admin.scheme, admin.hostname, admin.port or (443 if admin.scheme == "https" else 80)):
            if base != self.admin_url:
                raise AdminError(kind="invalid_admin_base")
            if token is not None:
                raise AdminError(kind="forbidden_authorization")
            return self._admin.call(method, path, payload=payload, raw_body=raw_body, headers=headers)
        body = raw_body
        merged_headers = self._headers(token, headers)
        if payload is not None:
            body = json.dumps(payload, ensure_ascii=False).encode("utf-8")
            merged_headers.setdefault("Content-Type", "application/json")
        req = request.Request(
            self._join(base, path), data=body, headers=merged_headers, method=method
        )
        url = req.full_url
        try:
            with _DIRECT_OPENER.open(req, timeout=int(os.environ.get("E2E_HTTP_TIMEOUT", "20"))) as response:
                raw = response.read().decode("utf-8", errors="replace")
                return self._parse(raw)
        except error.HTTPError as exc:
            raw = exc.read().decode("utf-8", errors="replace")
            raise ApiError(method, url, exc.code, self._parse(raw)) from exc
        except error.URLError as exc:
            raise RuntimeError(f"{method} {url} 网络错误: {exc.reason}") from exc

    @staticmethod
    def _parse(raw: str) -> Any:
        if not raw:
            return None
        try:
            return json.loads(raw)
        except json.JSONDecodeError:
            return raw

    def multipart_file(
        self,
        base: str,
        path: str,
        file_path: Path,
        *,
        token: Optional[str] = None,
    ) -> Any:
        boundary = f"----ruoyu-e2e-{uuid.uuid4().hex}"
        # Keep the fixture bytes intact.  The mistake service decodes the
        # uploaded object when VL analysis is enabled; appending a UUID would
        # turn an otherwise valid JPEG/PNG into an invalid image.
        content = file_path.read_bytes()
        chunks = [
            f"--{boundary}\r\n".encode(),
            b'Content-Disposition: form-data; name="file"; filename="e2e.png"\r\n',
            b"Content-Type: image/png\r\n\r\n",
            content,
            f"\r\n--{boundary}--\r\n".encode(),
        ]
        return self.call(
            "POST",
            base,
            path,
            token=token,
            raw_body=b"".join(chunks),
            headers={"Content-Type": f"multipart/form-data; boundary={boundary}"},
        )

    def admin_connect(self) -> None:
        self._admin.connect()

    def portal_login_response(self, base: str, phone: str, client_type: str) -> Dict[str, Any]:
        response = self.call(
            "POST",
            base,
            "/api/auth/sms-login",
            payload={"phone": phone, "code": self.sms_code},
        )
        if not isinstance(response, dict) or not response.get("success"):
            message = response.get("message", "登录失败") if isinstance(response, dict) else response
            raise AssertionError(f"{client_type}登录失败: {message}")
        user_info = response.get("userInfo") or {}
        user_id = user_info.get("userId")
        if not user_id:
            raise AssertionError(f"{client_type}登录响应缺少 userInfo.userId")
        return response

    def portal_login(self, base: str, phone: str, client_type: str) -> Tuple[str, Dict[str, Any]]:
        response = self.portal_login_response(base, phone, client_type)
        return str(response["accessToken"]), response.get("userInfo") or {}

    def user_login(self) -> Tuple[str, Dict[str, Any]]:
        return self.portal_login(self.user_url, self.student_phone, "学生")

    def teacher_login(self) -> Tuple[str, Dict[str, Any]]:
        return self.portal_login(self.teacher_url, self.teacher_phone, "教师")

    def ensure_teacher_subject(self, teacher_user_id: str, subject: int = 1) -> None:
        response = self.call(
            "GET",
            self.admin_url,
            f"/api/teacher-portal/admin/teachers/{teacher_user_id}/subjects",
        )
        current = _unwrap(response)
        if isinstance(current, dict):
            current = current.get("subjects", current.get("data", []))
        subjects = {int(value) for value in (current or []) if str(value).isdigit()}
        if subject in subjects:
            return

        response = self.call(
            "POST",
            self.admin_url,
            f"/api/teacher-portal/admin/teachers/{teacher_user_id}/subjects/{subject}",
        )
        if not isinstance(response, dict) or response.get("success") is not True:
            raise AdminError("POST", "/api/teacher-portal/admin/teachers", 200, "unexpected_business_response")
        self.added_teacher_subject = (teacher_user_id, subject)

    def ensure_student(self, identity_user_id: str) -> str:
        response = self.call("GET", self.student_url, f"/api/accounts/{identity_user_id}/students")
        data = _unwrap(response) or {}
        students = data.get("students", []) if isinstance(data, dict) else []
        if students:
            student_id = str(students[0].get("id"))
            self.begin_student_scope(student_id)
            return student_id

        response = self.call(
            "POST",
            self.student_url,
            "/api/students",
            payload={
                "name": f"E2E学生-{uuid.uuid4().hex[:8]}",
                "grade": 3,
                "identityAccountIds": [identity_user_id],
            },
        )
        student = _unwrap(response) or {}
        student_id = str(student.get("id", ""))
        if not student_id:
            raise AssertionError(f"创建学生失败: {response}")
        self.created_student_id = student_id
        self.begin_student_scope(student_id)
        return student_id

    def list_uploads(self, student_id: str) -> List[Dict[str, Any]]:
        response = self.call("GET", self.student_url, f"/api/students/{student_id}/uploads?page=1&pageSize=100")
        data = _unwrap(response) or {}
        return list(data.get("items", [])) if isinstance(data, dict) else []

    def begin_student_scope(self, student_id: str) -> None:
        self.scoped_student_id = student_id
        self.scoped_existing_upload_ids = {
            str(item.get("id"))
            for item in self.list_uploads(student_id)
            if item.get("id")
        }

    def upload_images(self, user_token: str, fixtures: Iterable[str]) -> str:
        part_ids: List[str] = []
        for fixture in fixtures:
            file_path = self.fixture_dir / fixture
            if not file_path.exists():
                raise AssertionError(f"测试图片不存在: {file_path}")
            response = self.multipart_file(
                self.user_url, "/api/image/upload-part", file_path, token=user_token
            )
            part_id = response.get("partId") if isinstance(response, dict) else None
            if not part_id:
                raise AssertionError(f"图片暂存失败: {response}")
            part_ids.append(str(part_id))

        response = self.call(
            "POST",
            self.user_url,
            "/api/image/upload",
            token=user_token,
            payload={"studentId": self.scoped_student_id, "partIds": part_ids},
        )
        record_id = response.get("uploadRecordId") if isinstance(response, dict) else None
        if not record_id:
            raise AssertionError(f"提交上传失败: {response}")
        self.created_upload_ids.add(str(record_id))
        return str(record_id)

    def get_upload(self, student_id: str, record_id: str) -> Optional[Dict[str, Any]]:
        try:
            response = self.call(
                "GET", self.student_url, f"/api/students/{student_id}/uploads/{record_id}"
            )
        except ApiError as exc:
            if exc.status == 404:
                return None
            raise
        data = _unwrap(response)
        return data if isinstance(data, dict) else None

    def get_mistakes(self, record_id: str) -> List[Dict[str, Any]]:
        response = self.call(
            "GET", self.admin_url, f"/api/admin/mistakes/by-upload/{record_id}"
        )
        return list(response.get("items", [])) if isinstance(response, dict) else []

    def get_mistake(self, item_id: str) -> Dict[str, Any]:
        response = self.call("GET", self.mistake_url, f"/api/mistakes/{item_id}")
        data = _unwrap(response)
        if not isinstance(data, dict):
            raise AssertionError(f"查询错题详情失败: {response}")
        return data

    def wait_mistakes(self, record_id: str) -> List[Dict[str, Any]]:
        deadline = time.time() + int(os.environ.get("E2E_MISTAKE_TIMEOUT", "180"))
        while time.time() < deadline:
            items = self.get_mistakes(record_id)
            if items:
                self.created_mistake_ids.update(str(item["id"]) for item in items if item.get("id"))
                details = [self.get_mistake(str(item["id"])) for item in items if item.get("id")]
                if details and all(
                    detail.get("sourceRegions")
                    and all(
                        str(region.get("sourceImagePath", "")).startswith("mistakes/")
                        for region in detail.get("sourceRegions", [])
                    )
                    for detail in details
                ):
                    return items
            time.sleep(1)
        raise AssertionError(f"上传记录对应的错题未完成 OSS 处理: {record_id}")

    def wait_upload_deleted(self, student_id: str, record_id: str) -> None:
        deadline = time.time() + int(os.environ.get("E2E_UPLOAD_CLEANUP_TIMEOUT", "60"))
        while time.time() < deadline:
            if self.get_upload(student_id, record_id) is None:
                return
            time.sleep(1)
        raise AssertionError(f"审核后上传记录仍未清理: {record_id}")

    def pending_reviews(self, teacher_token: str, record_id: Optional[str] = None) -> List[Dict[str, Any]]:
        query = "?page=1&pageSize=100"
        response = self.call("GET", self.teacher_url, f"/api/mistake/pending-reviews{query}", token=teacher_token)
        items = response.get("data", []) if isinstance(response, dict) else []
        if record_id:
            items = [item for item in items if item.get("sourceUploadId") == record_id]
        return list(items)

    def review_item(self, teacher_token: str, item_id: str, status: int, *, return_reason: Optional[str] = None) -> Dict[str, Any]:
        payload: Dict[str, Any] = {"id": item_id, "reviewStatus": status}
        if return_reason:
            payload["returnReason"] = return_reason
        response = self.call(
            "POST", self.teacher_url, "/api/mistake/review-item", token=teacher_token, payload=payload
        )
        if not isinstance(response, dict) or response.get("success") is not True:
            raise AssertionError(f"教师审核失败: {response}")
        return response

    def delete_mistake(self, item_id: str) -> None:
        try:
            self.call("DELETE", self.mistake_url, f"/api/mistakes/{item_id}")
        except ApiError as exc:
            if exc.status != 404:
                self.cleanup_errors.append(str(exc))
        except RuntimeError as exc:
            self.cleanup_errors.append(str(exc))

    def delete_upload(self, student_id: str, record_id: str) -> None:
        try:
            self.call("DELETE", self.student_url, f"/api/students/{student_id}/uploads/{record_id}?deleteOssFiles=true")
        except ApiError as exc:
            if exc.status != 400:
                if exc.status != 404:
                    self.cleanup_errors.append(str(exc))
                return
            # Processing records are intentionally protected from direct
            # deletion.  A failed E2E case must first leave the worker queue,
            # then use the normal deletion path.
            try:
                self.call(
                    "POST",
                    self.student_url,
                    f"/api/students/{student_id}/uploads/{record_id}/reset-status",
                    payload={"targetStatus": 5},
                )
                self.call(
                    "DELETE",
                    self.student_url,
                    f"/api/students/{student_id}/uploads/{record_id}?deleteOssFiles=true",
                )
            except (ApiError, RuntimeError) as exc:
                self.cleanup_errors.append(str(exc))

    def cleanup(self) -> None:
        if self.added_teacher_subject:
            teacher_user_id, subject = self.added_teacher_subject
            try:
                self.call(
                    "DELETE",
                    self.admin_url,
                    f"/api/teacher-portal/admin/teachers/{teacher_user_id}/subjects/{subject}",
                )
            except (AdminError, ApiError, RuntimeError) as exc:
                self.cleanup_errors.append(str(exc))
        for item_id in list(self.created_mistake_ids):
            self.delete_mistake(item_id)
        if self.scoped_student_id:
            for record_id in self.created_upload_ids:
                try:
                    self.delete_upload(self.scoped_student_id, record_id)
                except (ApiError, RuntimeError) as exc:
                    self.cleanup_errors.append(str(exc))
        if self.created_student_id:
            try:
                self.call("DELETE", self.admin_url, f"/api/admin/students/{self.created_student_id}")
            except (ApiError, RuntimeError) as exc:
                self.cleanup_errors.append(str(exc))
        if self.cleanup_errors:
            import sys
            for failure in self.cleanup_errors:
                print(f"E2E cleanup incomplete: {failure}", file=sys.stderr)
