#!/usr/bin/env python3
"""Run the complete script against the SignaCore 0.1.16 HTTP contract.

Contract sources: SignaCore v0.1.16 ManagementBearerSessionSchema.md,
IdentityHttpEndpointsTests.cs (values, normalized keys), AdminAppsController.cs.
This fixture is not a real SignaCore or deployment acceptance environment.
"""
import copy
import json
import os
from pathlib import Path
import subprocess
import tempfile
import threading
import unittest
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

ROOT = Path(__file__).resolve().parents[2]
SCRIPT = ROOT / "docs/deploy-test/scripts/register-apps.sh"
TOKEN = "scm1." + "A" * 43
PASSWORD = "synthetic-password-canary"
SECRET = "synthetic-app-secret-canary"
NAMES = ["User Portal", "Teacher Portal", "Assistant Portal", "Admin Portal", "DocLibrary", "Lexarbor"]
KEYS = ["USER", "TEACHER", "ASSISTANT", "ADMIN", "DOCLIBRARY", "LEXARBOR"]
REDIRECT = "http://test-host:5008/admin/auth/callback"
LOGOUT = "http://test-host:5008/admin/auth/logout/return"


class RegisterAppsBearer(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory(prefix="register-bearer-")
        self.directory = Path(self.temporary.name)
        self.apps = [{"appName": name, "appId": "synthetic-client-" + key} for key, name in zip(KEYS, NAMES)]
        self.policies = {app["appId"]: {
            "audienceMode": "Shared", "clientType": "Confidential",
            "allowAuthorizationCode": False, "allowRefreshToken": False,
            "redirectUris": [], "postLogoutRedirectUris": [],
        } for app in self.apps}
        # Match the unchanged ADMIN inputs so before/after comparison is meaningful.
        self.policies["synthetic-client-ADMIN"]["callback"] = {
            "callbackUrl": "http://admin/api/auth/callback", "ttlSeconds": -1, "isActive": True}
        self.settings_failure = False
        self.write_failure = False
        self.login_failure = False
        self.logout_failure = False
        self.requests = []
        self.violations = []
        self.sessions = 0
        self.revocations = 0
        self.private_snapshots = []
        fixture = self

        class Handler(BaseHTTPRequestHandler):
            def log_message(self, *args):
                pass

            def do_GET(self):
                self.handle_contract()

            def do_POST(self):
                self.handle_contract()

            def do_PUT(self):
                self.handle_contract()

            def do_DELETE(self):
                self.handle_contract()

            def reply(self, status, payload=None):
                self.send_response(status)
                self.send_header("Content-Type", "application/json")
                self.end_headers()
                if payload is not None:
                    self.wfile.write(json.dumps(payload).encode())

            def handle_contract(self):
                path = self.path
                body = self.rfile.read(int(self.headers.get("Content-Length", 0)))
                payload = json.loads(body) if body else None
                fixture.requests.append((self.command, path))
                fixture.private_snapshots.extend(
                    (p.name, p.stat().st_mode & 0o777)
                    for p in fixture.directory.glob("signacore-register.*/**/*") if p.is_file())
                for directory in fixture.directory.glob("signacore-register.*"):
                    if directory.stat().st_mode & 0o777 != 0o700:
                        fixture.violations.append("public temporary directory")
                for p in fixture.directory.glob("signacore-register.*/**/*"):
                    if p.is_file() and TOKEN.encode() in p.read_bytes():
                        fixture.violations.append("bearer persisted")
                if self.headers.get("Cookie"):
                    fixture.violations.append("cookie supplied")
                if path == "/.well-known/openid-configuration":
                    self.reply(200, {})
                    return
                if path == "/api/admin/session/bearer/login":
                    if (self.command != "POST" or self.headers.get("X-ServiceMantle-Request") != "1"
                            or self.headers.get("Content-Type") != "application/json"
                            or payload != {"username": "admin", "password": PASSWORD}):
                        fixture.violations.append("wrong login contract")
                        self.reply(400)
                    elif fixture.login_failure:
                        self.reply(401, {"errorCode": "management.session.unauthenticated"})
                    else:
                        fixture.sessions += 1
                        self.reply(200, {"tokenType": "Bearer", "accessToken": TOKEN,
                                         "expiresAtUtc": "2099-01-01T00:00:00Z"})
                    return
                if path == "/api/gateway/users/batch":
                    if (self.headers.get("Authorization") or self.headers.get("X-Admin-AppSecret") != SECRET
                            or not self.headers.get("X-Admin-AppId") or payload != []):
                        fixture.violations.append("wrong gateway contract")
                        self.reply(401)
                    else:
                        self.reply(200, [])
                    return
                if self.headers.get("Authorization") != "Bearer " + TOKEN:
                    fixture.violations.append("missing bearer on " + path)
                    self.reply(401)
                    return
                if self.command != "GET" and self.headers.get("X-ServiceMantle-Request") != "1":
                    fixture.violations.append("missing write guard on " + path)
                    self.reply(400)
                    return
                if path == "/api/admin/session/bearer/logout":
                    fixture.revocations += 1
                    self.reply(503 if fixture.logout_failure else 204)
                elif path == "/management/v1/settings":
                    self.reply(200, {"version": 1, "values": [
                        {"key": "jwt.issuer", "value": "wrong-issuer" if fixture.settings_failure else fixture.authority},
                        {"key": "jwt.audience", "value": "QuantumZhou.microservices"},
                    ]})
                elif path == "/api/admin/apps" and self.command == "GET":
                    self.reply(200, fixture.apps)
                elif path == "/api/admin/apps" and self.command == "POST":
                    app = {"appName": payload["appName"], "appId": "synthetic-client-LEXARBOR"}
                    fixture.apps.append(app)
                    self.reply(200, {**app, "appSecret": SECRET})
                elif path.startswith("/api/admin/apps/"):
                    pieces = path.split("/")
                    app_id, operation = pieces[4], pieces[5]
                    policy = fixture.policies[app_id]
                    if fixture.write_failure and self.command != "GET":
                        self.reply(400, {"message": "synthetic rejection"})
                    elif operation == "oidc" and len(pieces) == 6:
                        self.reply(200, policy)
                    elif operation == "oidc" and pieces[6] == "redirect-uris":
                        if self.command == "POST":
                            key = "redirectUris" if payload["kind"] == "Redirect" else "postLogoutRedirectUris"
                            for uri in payload["uris"]:
                                if any(x["uri"] == uri for x in policy[key]):
                                    fixture.violations.append("duplicate registration")
                                policy[key].append({"id": "uri-" + str(len(fixture.requests)), "uri": uri})
                        elif self.command == "DELETE":
                            for key in ("redirectUris", "postLogoutRedirectUris"):
                                policy[key] = [x for x in policy[key] if x["id"] != pieces[7]]
                        self.reply(204)
                    elif operation == "audience-mode":
                        policy["audienceMode"] = payload["mode"]
                        self.reply(204)
                    elif operation == "oidc-policy":
                        policy.update(payload)
                        self.reply(204)
                    elif operation in ("callback", "sms-policy"):
                        policy[operation] = payload
                        self.reply(204)
                    else:
                        fixture.violations.append("unexpected route " + path)
                        self.reply(404)
                else:
                    fixture.violations.append("retired/unexpected route " + path)
                    self.reply(405)

        self.server = ThreadingHTTPServer(("127.0.0.1", 0), Handler)
        self.authority = "http://127.0.0.1:" + str(self.server.server_port)
        self.thread = threading.Thread(target=self.server.serve_forever, daemon=True)
        self.thread.start()

    def tearDown(self):
        self.server.shutdown()
        self.server.server_close()
        self.thread.join()
        self.temporary.cleanup()

    def run_script(self, creation=False):
        env = {"PATH": os.environ["PATH"], "TMPDIR": str(self.directory),
               "IDENTITY_AUTHORITY": self.authority, "SIGNACORE_ADMIN_PASSWORD": PASSWORD,
               "TEACHER_CALLBACK_URL": "http://teacher/api/auth/callback",
               "ASSISTANT_CALLBACK_URL": "http://assistant/api/auth/callback",
               "ADMIN_CALLBACK_URL": "http://admin/api/auth/callback",
               "LEXARBOR_REDIRECT_URIS": REDIRECT, "LEXARBOR_POST_LOGOUT_URIS": LOGOUT,
               "PORTAL_CREDS_FILE": str(self.directory / "handoff.sh")}
        for key in KEYS:
            env["IDENTITY_APP_ID_" + key] = "synthetic-client-" + key
            env["IDENTITY_APP_SECRET_" + key] = SECRET
        for key in KEYS[:3]:
            env[key + "_SMS_LOGIN_MODE"] = "ManualApproval"
            env[key + "_SMS_PROFILE_KEY"] = "synthetic-profile"
        if creation:
            env["ALLOW_APP_CREATION"] = "true"
            env.pop("IDENTITY_APP_ID_LEXARBOR")
            env.pop("IDENTITY_APP_SECRET_LEXARBOR")
        result = subprocess.run(["bash", str(SCRIPT)], env=env, text=True,
                                capture_output=True, timeout=30)
        self.assertEqual([], self.violations)
        self.assertEqual([], list(self.directory.glob("signacore-register.*")))
        for canary in (TOKEN, PASSWORD, SECRET):
            self.assertNotIn(canary, result.stdout + result.stderr)
        self.assertTrue(all(mode == 0o600 for _, mode in self.private_snapshots), self.private_snapshots)
        return result

    def test_existing_apps_converge_then_repeat_without_registration_changes(self):
        admin = copy.deepcopy(self.policies["synthetic-client-ADMIN"])
        self.assertEqual(0, self.run_script().returncode)
        self.assertEqual(admin, self.policies["synthetic-client-ADMIN"])
        lexarbor = copy.deepcopy(self.policies["synthetic-client-LEXARBOR"])
        self.assertEqual("PerApplication", lexarbor["audienceMode"])
        self.assertEqual("Confidential", lexarbor["clientType"])
        self.assertTrue(lexarbor["allowAuthorizationCode"])
        self.assertEqual([REDIRECT], [x["uri"] for x in lexarbor["redirectUris"]])
        self.assertEqual([LOGOUT], [x["uri"] for x in lexarbor["postLogoutRedirectUris"]])
        self.requests.clear()
        self.assertEqual(0, self.run_script().returncode)
        self.assertEqual(admin, self.policies["synthetic-client-ADMIN"])
        self.assertEqual(lexarbor, self.policies["synthetic-client-LEXARBOR"])
        self.assertFalse(any("redirect-uris" in path for _, path in self.requests))
        self.assertEqual((2, 2), (self.sessions, self.revocations))
        self.assertEqual(0o600, (self.directory / "handoff.sh").stat().st_mode & 0o777)

    def test_surplus_registration_delete_uses_bearer_and_guard(self):
        policy = self.policies["synthetic-client-LEXARBOR"]
        policy["redirectUris"] = [{"id": "surplus", "uri": "http://old-host/callback"}]
        self.assertEqual(0, self.run_script().returncode)
        self.assertIn(("DELETE", "/api/admin/apps/synthetic-client-LEXARBOR/oidc/redirect-uris/surplus"),
                      self.requests)
        self.assertEqual([REDIRECT], [x["uri"] for x in policy["redirectUris"]])

    def test_new_app_uses_bearer_and_protected_handoff(self):
        self.apps.pop()
        self.assertEqual(0, self.run_script(creation=True).returncode)
        self.assertIn(("POST", "/api/admin/apps"), self.requests)
        self.assertEqual(0o600, (self.directory / "handoff.sh").stat().st_mode & 0o777)
        self.assertEqual(1, self.revocations)

    def test_trust_mismatch_revokes_and_stops_before_app_writes(self):
        self.settings_failure = True
        self.assertNotEqual(0, self.run_script().returncode)
        self.assertEqual(1, self.revocations)
        self.assertFalse(any(path.startswith("/api/admin/apps") for _, path in self.requests))

    def test_application_write_failure_still_revokes(self):
        self.write_failure = True
        self.assertNotEqual(0, self.run_script().returncode)
        self.assertEqual(1, self.revocations)

    def test_login_failure_does_not_invent_a_session(self):
        self.login_failure = True
        self.assertNotEqual(0, self.run_script().returncode)
        self.assertEqual((0, 0), (self.sessions, self.revocations))
        self.assertFalse(any(path.startswith("/api/admin/apps") for _, path in self.requests))

    def test_logout_failure_warns_and_discards_local_session(self):
        self.logout_failure = True
        result = self.run_script()
        self.assertEqual(0, result.returncode)
        self.assertIn("revocation failed", result.stderr)
        self.assertEqual(1, self.revocations)


if __name__ == "__main__":
    unittest.main()
