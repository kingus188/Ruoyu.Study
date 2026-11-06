"""Exact-origin, single-send administration-console session transport for E2E consumers.

It signs in to the User Portal administration console (ADR-0030), which replaced Ruoyu.Admin:
the console's SignaCore hosted-login session cookie, its antiforgery pair, and only the
console's own /api/console routes.
"""
from __future__ import annotations

import http.client
import ipaddress
import json
import os
import re
import ssl
import stat
import threading
from http.cookies import SimpleCookie
from pathlib import Path
from urllib import error, parse, request

_SAFE_METHODS = {"GET", "HEAD", "OPTIONS", "TRACE"}
_METHODS = _SAFE_METHODS | {"POST", "PUT", "PATCH", "DELETE"}
_PREFIXES = ("/api/console/",)
_AUTH_PATHS = {"/api/console/auth/session", "/api/console/auth/csrf"}
# The console's own cookie and header names (User Portal, AdminConsole.Shared).
SESSION_COOKIE = "UserPortal.ConsoleSession"
CSRF_COOKIE = "UserPortal.ConsoleCsrf"
CSRF_HEADER = "X-SignaCore-CSRF"
_COOKIE_VALUE = re.compile(r"[!#$%&'()*+\-./0-9:<=>?@A-Z\[\]^_`a-z{|}~]+\Z")
_REPO_ROOT = Path(__file__).resolve().parents[3]


class AdminError(RuntimeError):
    """Never include server body, headers, URL parameters or credentials."""
    def __init__(self, method="INPUT", path="/api", status=0, kind="invalid_input"):
        self.status = status
        self.kind = kind
        # Only report a fixed route family, never caller-controlled identifiers.
        family = "/api/console/auth" if path in _AUTH_PATHS else next((p.rstrip("/") for p in _PREFIXES if path.startswith(p)), "/api")
        super().__init__(f"Console {method if method in _METHODS else 'INPUT'} {family} status={status} errorKind={kind}")


def _object(pairs):
    result = {}
    for key, value in pairs:
        if key in result:
            raise AdminError(kind="duplicate_json_key")
        result[key] = value
    return result


def _origin(value):
    try:
        p = parse.urlsplit(value)
        if not isinstance(value, str) or any(ord(c) <= 32 or ord(c) >= 127 for c in value):
            raise ValueError()
        if p.scheme not in {"https", "http"} or not p.hostname or p.username is not None or p.password is not None or p.path or p.query or p.fragment or value != f"{p.scheme}://{p.netloc}":
            raise ValueError()
        if not p.port and p.netloc.endswith(":"):
            raise ValueError()
        if p.scheme == "http" and not ipaddress.ip_address(p.hostname).is_loopback:
            raise ValueError()
        # Accessing .port validates its range. Exact spelling is bound in fixture.
        _ = p.port
        return value
    except (ValueError, TypeError, AttributeError):
        raise AdminError(kind="invalid_origin") from None


def _cookie(value):
    if not isinstance(value, str) or not _COOKIE_VALUE.fullmatch(value):
        raise AdminError(kind="invalid_cookie")
    return value


def _fixture(filename, origin):
    try:
        path = Path(filename).absolute()
        resolved = path.resolve(strict=True)
        if path != resolved or resolved.is_relative_to(_REPO_ROOT):
            raise AdminError(kind="unsafe_fixture_path")
        fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK)
        with os.fdopen(fd, "r", encoding="utf-8") as stream:
            info = os.fstat(stream.fileno())
            if not stat.S_ISREG(info.st_mode) or info.st_mode & 0o077 or info.st_size > 16384:
                raise AdminError(kind="unsafe_fixture_file")
            data = json.load(stream, object_pairs_hook=_object)
        if not isinstance(data, dict) or set(data) != {"version", "consoleOrigin", "cookies"} or type(data["version"]) is not int or data["version"] != 2:
            raise AdminError(kind="invalid_fixture_schema")
        if _origin(data["consoleOrigin"]) != origin:
            raise AdminError(kind="fixture_origin_mismatch")
        cookies = data["cookies"]
        if not isinstance(cookies, dict) or set(cookies) != {"consoleSession"}:
            raise AdminError(kind="invalid_fixture_cookies")
        return {SESSION_COOKIE: _cookie(cookies["consoleSession"])}
    except AdminError:
        raise
    except (OSError, ValueError, UnicodeError, TypeError):
        raise AdminError(kind="unreadable_fixture") from None


class _NoRedirect(request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


class AdminSessionTransport:
    def __init__(self, origin, filename, ca_bundle=None):
        self.origin = _origin(origin)
        self._cookies = _fixture(filename, self.origin)
        self._csrf = None
        self._ready = False
        self._dead = False
        self._lock = threading.RLock()
        try:
            context = ssl.create_default_context()
            if ca_bundle:
                context.load_verify_locations(cafile=ca_bundle)
            self._opener = request.build_opener(request.ProxyHandler({}), _NoRedirect(), request.HTTPSHandler(context=context))
            self._timeout = int(os.environ.get("E2E_HTTP_TIMEOUT", "20"))
            if self._timeout <= 0:
                raise ValueError()
        except (OSError, ValueError):
            raise AdminError(kind="invalid_tls_or_timeout") from None

    def _invalidate(self):
        self._dead = True
        self._ready = False
        self._cookies.clear()
        self._csrf = None

    def connect(self):
        with self._lock:
            if self._dead:
                raise AdminError(kind="session_unavailable")
            if self._ready:
                return
            try:
                envelope = self._send("GET", "/api/console/auth/session")
                session = envelope.get("data") if isinstance(envelope, dict) and envelope.get("success") is True else None
                if not isinstance(session, dict) or session.get("authenticated") is not True or session.get("requiresReauthentication") is not False:
                    raise AdminError(kind="session_unavailable")
                csrf = self._send("GET", "/api/console/auth/csrf", capture_csrf=True)
                if not isinstance(csrf, dict) or not isinstance(csrf.get("token"), str) or not csrf["token"] or any(ord(c) <= 32 or ord(c) >= 127 for c in csrf["token"]) or not self._cookies.get(CSRF_COOKIE):
                    raise AdminError(kind="invalid_csrf_response")
                self._csrf = csrf["token"]
                self._ready = True
            except BaseException:
                self._invalidate()
                raise

    def call(self, method, path, *, payload=None, raw_body=None, headers=None):
        with self._lock:
            if not self._ready or self._dead:
                raise AdminError(kind="session_unavailable")
            return self._send(method, path, payload=payload, raw_body=raw_body, headers=headers)

    def _send(self, method, path, *, payload=None, raw_body=None, headers=None, capture_csrf=False):
        try:
            p = parse.urlsplit(path)
            if method not in _METHODS or not path.startswith("/") or path.startswith("//") or p.scheme or p.netloc or p.fragment or any(ord(c) <= 32 or ord(c) >= 127 for c in path) or "\\" in path or "%" in p.path or any(part in {".", ".."} for part in p.path.split("/")) or not (p.path in _AUTH_PATHS or p.path in {x.rstrip('/') for x in _PREFIXES} or p.path.startswith(_PREFIXES)) or ((p.path == "/api/console/auth" or p.path.startswith("/api/console/auth/")) and p.path not in _AUTH_PATHS) or p.path != p.path.lower() or "" in p.path.split("/")[1:] or (p.path in _AUTH_PATHS and method != "GET"):
                raise AdminError(kind="invalid_request_path_or_method")
            if headers and any(key.lower() not in {"accept", "content-type"} or not isinstance(value, str) or any(ord(c) < 32 or ord(c) >= 127 for c in value) for key, value in headers.items()):
                raise AdminError(kind="forbidden_header_override")
            if payload is not None and raw_body is not None:
                raise AdminError(kind="ambiguous_body")
            body = raw_body
            outgoing = {"Accept": "application/json", **(headers or {})}
            if payload is not None:
                body = json.dumps(payload, ensure_ascii=False).encode()
                outgoing.setdefault("Content-Type", "application/json")
            outgoing["Cookie"] = "; ".join(f"{key}={value}" for key, value in self._cookies.items())
            if method not in _SAFE_METHODS:
                if not self._csrf:
                    raise AdminError(kind="session_unavailable")
                outgoing[CSRF_HEADER] = self._csrf
            req = request.Request(self.origin + path, data=body, headers=outgoing, method=method)
            with self._opener.open(req, timeout=self._timeout) as response:
                if capture_csrf:
                    values = []
                    for line in response.headers.get_all("Set-Cookie", []):
                        cookie = SimpleCookie()
                        cookie.load(line)
                        if CSRF_COOKIE in cookie:
                            values.append(_cookie(cookie[CSRF_COOKIE].value))
                    if len(values) > 1:
                        raise AdminError(method, path, response.status, "invalid_csrf_response")
                    if values:
                        self._cookies[CSRF_COOKIE] = values[0]
                raw = response.read()
                if not raw and method in {"HEAD", "DELETE", "OPTIONS", "TRACE"}:
                    return None
                try:
                    return json.loads(raw, object_pairs_hook=_object)
                except (ValueError, UnicodeError):
                    raise AdminError(method, path, response.status, "invalid_json_response") from None
        except error.HTTPError as exc:
            status = exc.code
            exc.close()
            if status in {401, 403}:
                self._invalidate()
            raise AdminError(method, path, status, "redirect_rejected" if 300 <= status < 400 else "http_error") from None
        except (error.URLError, OSError, TimeoutError, http.client.HTTPException):
            raise AdminError(method, path, 0, "network_result_unknown") from None
        except (KeyboardInterrupt, SystemExit):
            self._invalidate()
            raise
