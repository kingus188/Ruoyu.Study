#!/usr/bin/env python3
"""Small standard-library client for the production-like E2E environment."""

from __future__ import annotations

import json
import os
from typing import Any, Dict, List, Optional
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


class E2EClient:
    """API client and scoped cleanup for one E2E case.

    The client deliberately does not start/stop services or reset databases. The
    target is the already-running production-like test environment.
    """

    def __init__(self) -> None:
        base = _required("E2E_BASE_URL").rstrip("/")
        self.admin_url = os.environ.get("E2E_CONSOLE_URL", "")
        self._admin = (
            AdminSessionTransport(self.admin_url, _required("E2E_CONSOLE_SESSION_FILE"), os.environ.get("E2E_CA_BUNDLE_FILE"))
            if self.admin_url
            else None
        )
        self.user_url = _base_url("E2E_USER_URL", base, "5003")
        self.sms_code = os.environ.get("E2E_SMS_CODE", "666666")
        self.student_phone = _required("E2E_STUDENT_PHONE")
        self.created_student_id: Optional[str] = None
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
        if self._admin is not None and (candidate.scheme.lower(), candidate.hostname, candidate.port or (443 if candidate.scheme == "https" else 80)) == (admin.scheme, admin.hostname, admin.port or (443 if admin.scheme == "https" else 80)):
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

    def admin_connect(self) -> None:
        if self._admin is None:
            raise AdminError(kind="console_not_configured")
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

    def cleanup(self) -> None:
        if self.created_student_id and self._admin is not None:
            try:
                self.call("DELETE", self.admin_url, f"/api/console/students/{self.created_student_id}")
            except (ApiError, RuntimeError) as exc:
                self.cleanup_errors.append(str(exc))
        if self.cleanup_errors:
            import sys
            for failure in self.cleanup_errors:
                print(f"E2E cleanup incomplete: {failure}", file=sys.stderr)
