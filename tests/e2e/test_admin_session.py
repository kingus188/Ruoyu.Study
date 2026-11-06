"""Real local HTTP tests; no remote credentials or environment required."""
import concurrent.futures
import json
import os
import socket
import tempfile
import threading
import unittest
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from unittest.mock import patch

from tests.e2e.lib.admin_session import AdminError, AdminSessionTransport
from tests.e2e.lib.client import E2EClient


def fixture_directory():
    return tempfile.TemporaryDirectory(dir=Path(tempfile.gettempdir()).resolve())


class WireServer:
    def __init__(self):
        self.requests = []
        self.response = None
        owner = self

        class Handler(BaseHTTPRequestHandler):
            def log_message(self, *args):
                pass

            def handle_request(self):
                body = self.rfile.read(int(self.headers.get("Content-Length", "0")))
                owner.requests.append((self.command, self.path, dict(self.headers), body))
                if owner.response:
                    status, value, headers = owner.response(self.command, self.path)
                    if status == 0:
                        self.connection.shutdown(socket.SHUT_RDWR)
                        self.connection.close()
                        return
                elif self.path == "/api/console/auth/session":
                    status, value, headers = 200, {"success": True, "data": {"authenticated": True, "displayName": "admin", "requiresReauthentication": False}}, {}
                elif self.path == "/api/console/auth/csrf":
                    # Each session's pair is independent, even across concurrent clients.
                    ticket = self.headers["Cookie"].split("UserPortal.ConsoleSession=", 1)[1].split(";", 1)[0]
                    status, value, headers = 200, {"token": "request-" + ticket}, {"Set-Cookie": "UserPortal.ConsoleCsrf=cookie-" + ticket + "; path=/; secure; samesite=strict; httponly"}
                else:
                    status, value, headers = 200, {"ok": True}, {}
                raw = value if isinstance(value, bytes) else json.dumps(value).encode()
                self.send_response(status)
                for key, value in headers.items():
                    self.send_header(key, value)
                self.send_header("Content-Length", str(len(raw)))
                self.end_headers()
                if self.command != "HEAD":
                    self.wfile.write(raw)

            do_GET = do_HEAD = do_OPTIONS = do_TRACE = do_POST = do_PUT = do_PATCH = do_DELETE = handle_request

        self.server = ThreadingHTTPServer(("127.0.0.1", 0), Handler)
        self.origin = f"http://127.0.0.1:{self.server.server_port}"
        self.thread = threading.Thread(target=self.server.serve_forever, daemon=True)
        self.thread.start()

    def close(self):
        self.server.shutdown()
        self.server.server_close()
        self.thread.join()


class AdminTransportTests(unittest.TestCase):
    def setUp(self):
        self.tmp = fixture_directory()
        self.addCleanup(self.tmp.cleanup)
        self.wire = WireServer()
        self.addCleanup(self.wire.close)
        self.file = self.fixture()

    def fixture(self, ticket="ticket-private", name="session.json", data=None):
        path = Path(self.tmp.name) / name
        path.write_text(json.dumps(data or {"version": 2, "consoleOrigin": self.wire.origin, "cookies": {"consoleSession": ticket}}))
        path.chmod(0o600)
        return path

    def client(self, filename=None):
        return AdminSessionTransport(self.wire.origin, str(filename or self.file))

    def test_fixture_directory_resolves_symlinked_temp_parent(self):
        parent = Path(self.tmp.name)
        link = parent / "temp-parent"
        link.symlink_to(parent, target_is_directory=True)
        with patch.object(tempfile, "gettempdir", return_value=str(link)):
            with fixture_directory() as directory:
                root = Path(directory)
                self.assertEqual(root, root.resolve())
                self.assertEqual(root.parent, parent)
                fixture = root / "session.json"
                fixture.write_text(self.file.read_text())
                fixture.chmod(0o600)
                self.client(fixture)
        self.assertEqual(self.wire.requests, [])

    def test_all_methods_share_session_and_only_unsafe_has_csrf(self):
        c = self.client()
        c.connect()
        for method in ["GET", "HEAD", "OPTIONS", "TRACE", "POST", "PUT", "PATCH", "DELETE"]:
            c.call(method, "/api/console/students")
        for method, path, headers, body in self.wire.requests:
            self.assertNotIn("Authorization", headers)
            self.assertIn("UserPortal.ConsoleSession=ticket-private", headers["Cookie"])
            if method in {"GET", "HEAD", "OPTIONS", "TRACE"}:
                self.assertNotIn("X-Signacore-Csrf", headers)
            else:
                self.assertEqual(headers["X-Signacore-Csrf"], "request-ticket-private")
                self.assertIn("UserPortal.ConsoleCsrf=cookie-ticket-private", headers["Cookie"])
        self.assertEqual(len(self.wire.requests), 10)
        self.assertEqual(self.file.read_text().count("cookie-ticket"), 0)

    def test_fixture_failures_send_zero_requests_and_hide_values(self):
        original = self.file.read_text()
        invalid = ["bad-json-secret", '{"version":1,"version":1}', original.replace('"version": 2', '"version": true'), original.replace('"version": 2', '"version": 1'), original.replace('"consoleSession"', '"Authorization"'), original.replace('ticket-private', ''), original.replace('ticket-private', 'secret\\r\\nAuthorization: bearer'), original.replace('"cookies":', '"password":"secret-password","cookies":'), original.replace(self.wire.origin, self.wire.origin + "/")]
        for raw in invalid:
            with self.subTest(raw=raw[:10]):
                self.file.write_text(raw)
                with self.assertRaises(AdminError) as raised:
                    self.client()
                self.assertNotIn("secret", str(raised.exception))
        self.assertEqual(self.wire.requests, [])

    def test_wrong_origin_and_unknown_nested_keys_rejected(self):
        for data in [{"version": 2, "consoleOrigin": "http://127.0.0.1:1", "cookies": {"consoleSession": "ticket"}}, {"version": 2, "consoleOrigin": self.wire.origin, "cookies": {"consoleSession": "ticket", "accessToken": "secret"}}, {"version": 1, "adminOrigin": self.wire.origin, "cookies": {"adminSession": "ticket"}}]:
            with self.assertRaises(AdminError):
                self.client(self.fixture(data=data))
        self.assertEqual(self.wire.requests, [])

    def test_fixture_permissions_symlink_missing_directory_and_repository(self):
        for mode in [0o644, 0o620, 0o601]:
            self.file.chmod(mode)
            with self.assertRaises(AdminError):
                self.client()
        self.file.chmod(0o400)
        self.client()
        link = Path(self.tmp.name) / "link"
        link.symlink_to(self.file)
        ancestor = Path(self.tmp.name) / "parent-link"
        ancestor.symlink_to(self.tmp.name, target_is_directory=True)
        for path in [link, ancestor / self.file.name]:
            with self.assertRaises(AdminError) as raised:
                self.client(path)
            self.assertEqual(raised.exception.kind, "unsafe_fixture_path")
        for path in [Path(self.tmp.name), Path(self.tmp.name) / "missing", Path(__file__)]:
            with self.assertRaises(AdminError):
                self.client(path)
        self.assertEqual(self.wire.requests, [])

    def test_invalid_origins(self):
        for origin in ["http://localhost:5020", "http://192.168.55.10:5020", "https://user:password@host", "https://host/", "https://host?x=secret", "https://host#x", "https://host:99999", "https://host:", "https://host\n", "https://host/api"]:
            with self.assertRaises(AdminError):
                AdminSessionTransport(origin, str(self.file))
        self.assertEqual(self.wire.requests, [])

    def test_paths_and_sensitive_header_overrides_send_zero_business(self):
        c = self.client()
        c.connect()
        for path in ["/api/console/AUTH/logout", "/api/console/Auth/start", "/api/console//auth/logout", "/api/Console/students", "/api/console/students/", "https://evil/api/console", "//evil/api/console", "/api/console/../auth/login", "/api/console/%2e%2e/auth/login", "/api/auth/login", "/api/unknown", "/api/admin/students", "/api/console/auth/logout", "/api/console/auth/start", "/api/console/auth", "/api/console/students\r\nCookie:secret", "/api/console\\evil", "/api/console/students#secret"]:
            with self.assertRaises(AdminError):
                c.call("POST", path)
        for headers in [{"Cookie": "secret"}, {"cookie": "secret"}, {"Authorization": "secret"}, {"X-SignaCore-CSRF": "secret"}, {"Host": "evil"}, {"Content-Type": "x\r\nCookie:secret"}]:
            with self.assertRaises(AdminError):
                c.call("POST", "/api/console/students", headers=headers)
        with self.assertRaises(AdminError):
            c.call("POST", "/api/console/auth/csrf")
        self.assertEqual(len(self.wire.requests), 2)

    def test_redirect_same_and_cross_origin_never_follow_or_leak(self):
        target = WireServer()
        self.addCleanup(target.close)
        for destination in [self.wire.origin + "/api/console/target", target.origin + "/target?secret"]:
            c = self.client()
            c.connect()
            before = len(self.wire.requests)
            self.wire.response = lambda m, p: (302, {"secret": "ticket-private"}, {"Location": destination})
            with self.assertRaises(AdminError) as raised:
                c.call("POST", "/api/console/students")
            self.assertEqual(raised.exception.kind, "redirect_rejected")
            self.assertNotIn("ticket-private", str(raised.exception))
            self.assertEqual(len(self.wire.requests), before + 1)
            self.assertEqual(target.requests, [])
            self.wire.response = None

    def test_failure_status_unknown_and_bad_json_never_replay_write(self):
        for status, body in [(400, {"error": "secret"}), (401, {"token": "secret"}), (403, {"token": "secret"}), (500, b"secret-body"), (0, b""), (200, b"<html>secret</html>"), (200, b'{"key":1,"key":2}')]:
            c = self.client()
            c.connect()
            before = len(self.wire.requests)
            self.wire.response = lambda m, p: (status, body, {})
            with self.assertRaises(AdminError) as raised:
                c.call("PUT", "/api/console/students?secret=signed-value", payload={"name": "sample"})
            self.assertNotIn("secret", str(raised.exception))
            self.assertNotIn("signed-value", str(raised.exception))
            self.assertEqual(len(self.wire.requests), before + 1)
            if status in {401, 403}:
                self.wire.response = None
                with self.assertRaises(AdminError):
                    c.connect()
                with self.assertRaises(AdminError):
                    c.call("DELETE", "/api/console/students")
                self.assertEqual(len(self.wire.requests), before + 1)
            self.wire.response = None

    def test_anonymous_expired_and_bad_csrf_cannot_start_business(self):
        for result in [{"success": True, "data": {"authenticated": False, "requiresReauthentication": False}}, {"success": True, "data": {"authenticated": False, "requiresReauthentication": True}}, {"success": True, "data": {"authenticated": True}}, {"success": True, "data": {"authenticated": "true", "requiresReauthentication": False}}, {"authenticated": True, "requiresReauthentication": False}, {"success": False, "data": {"authenticated": True, "requiresReauthentication": False}}]:
            c = self.client()
            self.wire.response = lambda m, p: (200, result, {})
            with self.assertRaises(AdminError):
                c.connect()
            with self.assertRaises(AdminError):
                c.call("POST", "/api/console/students")
        self.wire.response = None
        c = self.client()
        def bad(m, p):
            if p.endswith("session"):
                return 200, {"success": True, "data": {"authenticated": True, "requiresReauthentication": False}}, {}
            return 200, {"token": "secret"}, {}
        self.wire.response = bad
        with self.assertRaises(AdminError):
            c.connect()

    def test_concurrent_instances_do_not_mix_cookies_or_csrf(self):
        def work(ticket):
            c = self.client(self.fixture(ticket, name=ticket + ".json"))
            c.connect()
            c.call("POST", "/api/console/students/owned/accounts", payload={"identityAccountId": "owned"})
        with concurrent.futures.ThreadPoolExecutor(2) as pool:
            list(pool.map(work, ["first", "second"]))
        writes = [r for r in self.wire.requests if r[0] == "POST"]
        self.assertEqual(len(writes), 2)
        for method, path, headers, body in writes:
            ticket = headers["Cookie"].split("UserPortal.ConsoleSession=", 1)[1].split(";", 1)[0]
            self.assertEqual(headers["X-Signacore-Csrf"], "request-" + ticket)
            self.assertIn("UserPortal.ConsoleCsrf=cookie-" + ticket, headers["Cookie"])

    def test_cancel_invalidates_without_sending(self):
        c = self.client()
        c.connect()
        with patch.object(c._opener, "open", side_effect=KeyboardInterrupt):
            with self.assertRaises(KeyboardInterrupt):
                c.call("POST", "/api/console/students")
        with self.assertRaises(AdminError):
            c.call("DELETE", "/api/console/students")
        self.assertEqual(len(self.wire.requests), 2)

    def test_client_portal_bearer_and_cleanup_failure_preserve_case_error(self):
        portal = WireServer()
        self.addCleanup(portal.close)
        env = {"E2E_BASE_URL": "http://127.0.0.1", "E2E_CONSOLE_URL": self.wire.origin, "E2E_CONSOLE_SESSION_FILE": str(self.file), "E2E_USER_URL": portal.origin, "E2E_STUDENT_PHONE": "synthetic", "E2E_TEACHER_PHONE": "synthetic"}
        with patch.dict(os.environ, env):
            c = E2EClient()
        c.admin_connect()
        c.call("GET", c.user_url, "/api/read", token="portal-token")
        self.assertEqual(portal.requests[-1][2]["Authorization"], "Bearer portal-token")
        self.assertNotIn("Cookie", portal.requests[-1][2])
        with self.assertRaises(AdminError):
            c.call("GET", c.admin_url, "/api/console/students", token="forbidden")
        with self.assertRaises(AdminError):
            c.call("GET", c.admin_url + "/", "/api/console/students", token="forbidden")
        c.created_student_id = "owned-student"
        self.wire.response = lambda m, p: (401, {"secret": "body"}, {})
        with self.assertRaisesRegex(ValueError, "original failure"):
            try:
                raise ValueError("original failure")
            finally:
                c.cleanup()
        self.assertEqual(len(c.cleanup_errors), 1)
        deletes = [r for r in self.wire.requests if r[0] == "DELETE"]
        self.assertEqual([r[1] for r in deletes], ["/api/console/students/owned-student"])

    def test_client_without_console_refuses_console_use(self):
        env = {"E2E_BASE_URL": "http://127.0.0.1", "E2E_STUDENT_PHONE": "synthetic", "E2E_TEACHER_PHONE": "synthetic"}
        with patch.dict(os.environ, env, clear=False):
            os.environ.pop("E2E_CONSOLE_URL", None)
            c = E2EClient()
        with self.assertRaises(AdminError) as raised:
            c.admin_connect()
        self.assertEqual(raised.exception.kind, "console_not_configured")
        self.assertEqual(self.wire.requests, [])


if __name__ == "__main__":
    unittest.main()
