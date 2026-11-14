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
import signal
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
NAMES = ["User Portal", "Teacher Portal", "Assistant Portal", "DocLibrary", "Lexarbor", "Emenda"]
KEYS = ["USER", "TEACHER", "ASSISTANT", "DOCLIBRARY", "LEXARBOR", "EMENDA"]
# Ruoyu.Admin's application is retired (ADR-0030) but may still be registered in SignaCore.
RETIRED_ADMIN = "synthetic-client-ADMIN"
REDIRECT = "http://test-host:5008/admin/auth/callback"
LOGOUT = "http://test-host:5008/admin/auth/logout/return"


class RegisterAppsBearer(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory(prefix="register-bearer-")
        self.directory = Path(self.temporary.name)
        self.apps = [{"appName": name, "appId": "synthetic-client-" + key} for key, name in zip(KEYS, NAMES)] + [
            {"appName": "Admin Portal", "appId": RETIRED_ADMIN}]
        self.policies = {app["appId"]: {
            "audienceMode": "Shared", "clientType": "Confidential",
            "allowAuthorizationCode": False, "allowRefreshToken": False,
            "redirectUris": [], "postLogoutRedirectUris": [],
            "sms-policy": {"mode": "Disabled", "profileKey": None},
        } for app in self.apps}
        self.policies[RETIRED_ADMIN]["callback"] = {
            "callbackUrl": "http://admin/api/auth/callback", "ttlSeconds": -1, "isActive": True}
        self.settings_failure = False
        self.write_failure = False
        self.login_failure = False
        self.logout_failure = False
        self.sms_write_failure = False
        self.readback_failure = None
        self.sms_written = False
        self.pause_readback = False
        self.readback_started = threading.Event()
        self.resume_readback = threading.Event()
        self.requests = []
        self.request_fields = []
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
                fixture.request_fields.append((self.command, path,
                                               sorted(payload) if isinstance(payload, dict) else []))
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
                    # Return stored state, never the script's requested values.
                    apps = [{**app,
                             "smsLoginMode": fixture.policies[app["appId"]]["sms-policy"]["mode"],
                             "smsProfileKey": fixture.policies[app["appId"]]["sms-policy"]["profileKey"]}
                            for app in fixture.apps]
                    if fixture.sms_written:
                        if fixture.pause_readback:
                            fixture.readback_started.set()
                            fixture.resume_readback.wait(timeout=10)
                        failure = fixture.readback_failure
                        if failure == "http":
                            self.reply(503, {"private": SECRET})
                            return
                        if failure == "malformed":
                            self.send_response(200)
                            self.end_headers()
                            self.wfile.write(b"[invalid " + SECRET.encode())
                            return
                        if failure == "duplicate-field":
                            self.send_response(200)
                            self.end_headers()
                            self.wfile.write(b'[{"appId":"synthetic-client-USER","smsLoginMode":"Disabled",'
                                             b'"smsLoginMode":"ManualApproval","smsProfileKey":"synthetic-profile"}]')
                            return
                        if failure == "object":
                            apps = {"private": SECRET}
                        elif failure == "non-object-item":
                            apps.append(SECRET)
                        elif failure == "absent":
                            apps.pop(0)
                        elif failure == "duplicate":
                            apps.append(copy.deepcopy(apps[0]))
                        elif failure == "mode-missing":
                            apps[0].pop("smsLoginMode")
                        elif failure == "mode-type":
                            apps[0]["smsLoginMode"] = True
                        elif failure == "mode-value":
                            apps[0]["smsLoginMode"] = "Disabled"
                        elif failure == "profile-missing":
                            apps[0].pop("smsProfileKey")
                        elif failure == "profile-type":
                            apps[0]["smsProfileKey"] = [SECRET]
                        elif failure == "profile-value":
                            apps[0]["smsProfileKey"] = SECRET
                        elif failure == "null-as-empty":
                            apps[0]["smsProfileKey"] = ""
                    self.reply(200, apps)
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
                    elif operation == "sms-policy":
                        if fixture.sms_write_failure or payload["profileKey"] == "unknown-profile":
                            self.reply(400, {"private": SECRET})
                            return
                        policy[operation] = payload
                        fixture.sms_written = True
                        self.reply(204)
                    elif operation == "callback":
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
        self.resume_readback.set()
        self.server.shutdown()
        self.server.server_close()
        self.thread.join()
        self.temporary.cleanup()

    def script_environment(self, creation=False, overrides=None):
        env = {"PATH": os.environ["PATH"], "TMPDIR": str(self.directory),
               "IDENTITY_AUTHORITY": self.authority, "SIGNACORE_ADMIN_PASSWORD": PASSWORD,
               "TEACHER_CALLBACK_URL": "http://teacher/api/auth/callback",
               "ASSISTANT_CALLBACK_URL": "http://assistant/api/auth/callback",
               "LEXARBOR_REDIRECT_URIS": REDIRECT, "LEXARBOR_POST_LOGOUT_URIS": LOGOUT,
               "EMENDA_REDIRECT_URIS": REDIRECT, "EMENDA_POST_LOGOUT_URIS": LOGOUT,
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
        for key, value in (overrides or {}).items():
            if value is None:
                env.pop(key, None)
            else:
                env[key] = value
        return env

    def assert_private_cleanup(self, result):
        self.assertEqual([], self.violations)
        self.assertEqual([], list(self.directory.glob("signacore-register.*")))
        for canary in (TOKEN, PASSWORD, SECRET):
            self.assertNotIn(canary, result.stdout + result.stderr)
        self.assertTrue(all(mode == 0o600 for _, mode in self.private_snapshots), self.private_snapshots)

    def run_script(self, creation=False, overrides=None):
        env = self.script_environment(creation, overrides)
        result = subprocess.run(["bash", str(SCRIPT)], env=env, text=True,
                                capture_output=True, timeout=30)
        self.assert_private_cleanup(result)
        return result

    def assert_credentials_unchanged(self):
        self.assertEqual(["synthetic-client-" + key for key in KEYS] + [RETIRED_ADMIN],
                         [app["appId"] for app in self.apps])
        handoff = (self.directory / "handoff.sh").read_text()
        for key in KEYS:
            self.assertIn("export IDENTITY_APP_ID_" + key + "=synthetic-client-" + key + "\n", handoff)
            self.assertIn("export IDENTITY_APP_SECRET_" + key + "=" + SECRET + "\n", handoff)
        self.assertNotIn("_ADMIN=", handoff)
        self.assertFalse(any(method == "POST" and path == "/api/admin/apps"
                             or "rotate" in path for method, path in self.requests))

    def assert_only_portal_sms_writes(self, runs=1):
        writes = [(method, path, fields) for method, path, fields in self.request_fields
                  if path.endswith("/sms-policy")]
        self.assertEqual(runs * [("PUT", "/api/admin/apps/synthetic-client-" + key + "/sms-policy",
                                 ["mode", "profileKey"]) for key in KEYS[:3]], writes)

    def test_existing_apps_converge_then_repeat_without_registration_changes(self):
        admin = copy.deepcopy(self.policies[RETIRED_ADMIN])
        self.assertEqual(0, self.run_script().returncode)
        self.assertEqual(admin, self.policies[RETIRED_ADMIN])
        self.assertFalse(any(RETIRED_ADMIN in path for _, path in self.requests))
        lexarbor = copy.deepcopy(self.policies["synthetic-client-LEXARBOR"])
        self.assertEqual("PerApplication", lexarbor["audienceMode"])
        self.assertEqual("Confidential", lexarbor["clientType"])
        self.assertTrue(lexarbor["allowAuthorizationCode"])
        self.assertEqual([REDIRECT], [x["uri"] for x in lexarbor["redirectUris"]])
        self.assertEqual([LOGOUT], [x["uri"] for x in lexarbor["postLogoutRedirectUris"]])
        emenda = copy.deepcopy(self.policies["synthetic-client-EMENDA"])
        self.assertEqual("PerApplication", emenda["audienceMode"])
        self.assertEqual("Confidential", emenda["clientType"])
        self.assertTrue(emenda["allowAuthorizationCode"])
        self.assertEqual([REDIRECT], [x["uri"] for x in emenda["redirectUris"]])
        self.assertEqual([LOGOUT], [x["uri"] for x in emenda["postLogoutRedirectUris"]])
        self.requests.clear()
        self.assertEqual(0, self.run_script().returncode)
        self.assertEqual(admin, self.policies[RETIRED_ADMIN])
        self.assertEqual(lexarbor, self.policies["synthetic-client-LEXARBOR"])
        self.assertEqual(emenda, self.policies["synthetic-client-EMENDA"])
        self.assertFalse(any("redirect-uris" in path for _, path in self.requests))
        self.assertEqual((2, 2), (self.sessions, self.revocations))
        self.assertEqual(0o600, (self.directory / "handoff.sh").stat().st_mode & 0o777)
        self.assert_only_portal_sms_writes(runs=2)
        self.assert_credentials_unchanged()

    def test_skipped_user_console_never_hands_off_unverified_credentials(self):
        # ADR-0030: without USER_CONSOLE_REDIRECT_URIS the console app is neither verified nor
        # created, so exported console credentials must not reach the hand-off file.
        result = self.run_script(overrides={"IDENTITY_APP_ID_USER_CONSOLE": "synthetic-console-client",
                                            "IDENTITY_APP_SECRET_USER_CONSOLE": SECRET})
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertIn("skipped User Portal Console", result.stdout)
        handoff = (self.directory / "handoff.sh").read_text()
        self.assertIn("export IDENTITY_APP_ID_USER_CONSOLE=''\n", handoff)
        self.assertIn("export IDENTITY_APP_SECRET_USER_CONSOLE=''\n", handoff)
        self.assertNotIn("synthetic-console-client", handoff)
        self.assertFalse(any("synthetic-console-client" in path for _, path in self.requests))
        self.assert_credentials_unchanged()

    def test_skipped_teacher_console_never_hands_off_unverified_credentials(self):
        result = self.run_script(overrides={"IDENTITY_APP_ID_TEACHER_CONSOLE": "synthetic-teacher-console",
                                            "IDENTITY_APP_SECRET_TEACHER_CONSOLE": SECRET})
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertIn("skipped Teacher Portal Console", result.stdout)
        handoff = (self.directory / "handoff.sh").read_text()
        self.assertIn("export IDENTITY_APP_ID_TEACHER_CONSOLE=''\n", handoff)
        self.assertIn("export IDENTITY_APP_SECRET_TEACHER_CONSOLE=''\n", handoff)
        self.assertNotIn("synthetic-teacher-console", handoff)

    def test_skipped_assistant_console_never_hands_off_unverified_credentials(self):
        result = self.run_script(overrides={"IDENTITY_APP_ID_ASSISTANT_CONSOLE": "synthetic-assistant-console",
                                            "IDENTITY_APP_SECRET_ASSISTANT_CONSOLE": SECRET})
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertIn("skipped Assistant Portal Console", result.stdout)
        handoff = (self.directory / "handoff.sh").read_text()
        self.assertIn("export IDENTITY_APP_ID_ASSISTANT_CONSOLE=''\n", handoff)
        self.assertIn("export IDENTITY_APP_SECRET_ASSISTANT_CONSOLE=''\n", handoff)
        self.assertNotIn("synthetic-assistant-console", handoff)

    def test_each_portal_independently_accepts_all_three_modes(self):
        for key in KEYS[:3]:
            for mode in ("Disabled", "ManualApproval", "AutoProvision"):
                with self.subTest(key=key, mode=mode):
                    overrides = {key + "_SMS_LOGIN_MODE": mode,
                                 key + "_SMS_PROFILE_KEY": None if mode == "Disabled" else " \tMiXeD-profile\u3000"}
                    self.assertEqual(0, self.run_script(overrides=overrides).returncode)
                    for portal in KEYS[:3]:
                        expected = {"mode": mode if portal == key else "ManualApproval",
                                    "profileKey": (None if mode == "Disabled" else "MiXeD-profile")
                                    if portal == key else "synthetic-profile"}
                        self.assertEqual(expected, self.policies["synthetic-client-" + portal]["sms-policy"])
                    self.assert_credentials_unchanged()
        self.assert_only_portal_sms_writes(runs=9)

    def test_enabled_disabled_enabled_and_repeat_converge_stored_state(self):
        for mode in ("AutoProvision", "Disabled", "ManualApproval", "ManualApproval"):
            overrides = {key + "_SMS_LOGIN_MODE": mode for key in KEYS[:3]}
            overrides.update({key + "_SMS_PROFILE_KEY": " \t\u3000" if mode == "Disabled"
                              else " synthetic-profile " for key in KEYS[:3]})
            self.assertEqual(0, self.run_script(overrides=overrides).returncode)
            for key in KEYS[:3]:
                self.assertEqual({"mode": mode, "profileKey": None if mode == "Disabled"
                                  else "synthetic-profile"}, self.policies["synthetic-client-" + key]["sms-policy"])
            self.assert_credentials_unchanged()
        self.assert_only_portal_sms_writes(runs=4)

    def test_disabled_accepts_empty_or_supplied_normalized_profile(self):
        for profile in ("", " \tMiXeD-profile\u3000"):
            self.assertEqual(0, self.run_script(overrides={"USER_SMS_LOGIN_MODE": "Disabled",
                                                           "USER_SMS_PROFILE_KEY": profile}).returncode)
            self.assertEqual({"mode": "Disabled", "profileKey": profile.strip() or None},
                             self.policies["synthetic-client-USER"]["sms-policy"])

    def test_invalid_inputs_fail_before_any_http_or_session(self):
        for key in KEYS[:3]:
            for mode in (None, "", "disabled", " ManualApproval", "Other"):
                with self.subTest(key=key, mode=mode):
                    self.assertNotEqual(0, self.run_script(overrides={key + "_SMS_LOGIN_MODE": mode}).returncode)
            for mode in ("ManualApproval", "AutoProvision"):
                for profile in (None, "", " \t\r\n\u3000"):
                    with self.subTest(key=key, mode=mode, profile=profile):
                        self.assertNotEqual(0, self.run_script(overrides={key + "_SMS_LOGIN_MODE": mode,
                                                                       key + "_SMS_PROFILE_KEY": profile}).returncode)
        self.assertEqual([], self.requests)
        self.assertEqual((0, 0), (self.sessions, self.revocations))

    def test_bad_fresh_readback_fails_safely_and_stops_later_applications(self):
        for failure in ("http", "malformed", "duplicate-field", "object", "non-object-item", "absent",
                        "duplicate", "mode-missing", "mode-type", "mode-value", "profile-missing",
                        "profile-type", "profile-value", "null-as-empty"):
            with self.subTest(failure=failure):
                self.sms_written = False
                self.readback_failure = failure
                self.requests.clear()
                overrides = {"USER_SMS_LOGIN_MODE": "Disabled", "USER_SMS_PROFILE_KEY": None} \
                    if failure == "null-as-empty" else None
                before = self.revocations
                result = self.run_script(overrides=overrides)
                self.assertNotEqual(0, result.returncode)
                self.assertEqual(before + 1, self.revocations)
                self.assertEqual(2, self.requests.count(("GET", "/api/admin/apps")))
                self.assertFalse(any("synthetic-client-TEACHER/" in path for _, path in self.requests))
                # Failure is a partial/unknown outcome, not a rollback of the stored PUT.
                self.assertEqual("Disabled" if overrides else "ManualApproval",
                                 self.policies["synthetic-client-USER"]["sms-policy"]["mode"])

    def test_sms_write_rejection_and_unknown_profile_revoke_and_stop(self):
        for unknown_profile in (False, True):
            self.sms_write_failure = not unknown_profile
            self.sms_written = False
            self.requests.clear()
            before = self.revocations
            result = self.run_script(overrides={"USER_SMS_PROFILE_KEY": "unknown-profile"}
                                     if unknown_profile else None)
            self.assertNotEqual(0, result.returncode)
            self.assertEqual(before + 1, self.revocations)
            self.assertEqual(1, self.requests.count(("GET", "/api/admin/apps")))
            self.assertFalse(any("synthetic-client-TEACHER/" in path for _, path in self.requests))

    def test_other_apps_keep_existing_mutation_sequence(self):
        self.assertEqual(0, self.run_script(overrides={key + "_SMS_LOGIN_MODE": "Disabled"
                                                       for key in KEYS[:3]}).returncode)
        for key in KEYS[3:]:
            operations = [(method, path.split("/", 5)[5]) for method, path in self.requests
                          if method != "GET" and path.startswith("/api/admin/apps/synthetic-client-" + key + "/")]
            expected = [("PUT", "callback"), ("PUT", "audience-mode")]
            if key in {"LEXARBOR", "EMENDA"}:
                expected = [("PUT", "callback"), ("POST", "oidc/redirect-uris"),
                            ("POST", "oidc/redirect-uris"), ("PUT", "audience-mode"),
                            ("PUT", "oidc-policy")]
            self.assertEqual(expected, operations)
            self.assertEqual({"mode": "Disabled", "profileKey": None},
                             self.policies["synthetic-client-" + key]["sms-policy"])
        self.assert_only_portal_sms_writes()
        self.assert_credentials_unchanged()

    def test_signal_exit_revokes_and_removes_private_session_files(self):
        for sig, expected in ((signal.SIGINT, 130), (signal.SIGTERM, 143)):
            with self.subTest(signal=sig):
                self.pause_readback = True
                self.sms_written = False
                self.readback_started.clear()
                self.resume_readback.clear()
                before = self.revocations
                process = subprocess.Popen(["bash", str(SCRIPT)], env=self.script_environment(),
                                           text=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
                try:
                    self.assertTrue(self.readback_started.wait(timeout=10))
                    process.send_signal(sig)
                    self.resume_readback.set()
                    stdout, stderr = process.communicate(timeout=15)
                    result = subprocess.CompletedProcess(process.args, process.returncode, stdout, stderr)
                    self.assertEqual(expected, result.returncode)
                    self.assertEqual(before + 1, self.revocations)
                    self.assert_private_cleanup(result)
                finally:
                    self.resume_readback.set()
                    if process.poll() is None:
                        process.kill()
                        process.communicate()

    def test_surplus_registration_delete_uses_bearer_and_guard(self):
        policy = self.policies["synthetic-client-LEXARBOR"]
        policy["redirectUris"] = [{"id": "surplus", "uri": "http://old-host/callback"}]
        self.assertEqual(0, self.run_script().returncode)
        self.assertIn(("DELETE", "/api/admin/apps/synthetic-client-LEXARBOR/oidc/redirect-uris/surplus"),
                      self.requests)
        self.assertEqual([REDIRECT], [x["uri"] for x in policy["redirectUris"]])

    def test_new_app_uses_bearer_and_protected_handoff(self):
        self.apps = [app for app in self.apps if app["appId"] != "synthetic-client-LEXARBOR"]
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
