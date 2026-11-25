#!/usr/bin/env python3
"""Exercise the User Portal console inputs (ADR-0030) of the actual start and deployment scripts."""
import json
import os
import pathlib
import subprocess
import tempfile
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]
SECRET = "synthetic-console-secret-canary"


class UserConsoleInput(unittest.TestCase):
    def run_start(self, values):
        with tempfile.TemporaryDirectory(prefix="ruoyu-user-console-") as temp:
            directory = pathlib.Path(temp)
            docker = directory / "docker"
            docker.write_text('#!/usr/bin/env python3\nimport os,sys,json\nwith open(os.environ["COMMAND_LOG"],"a") as trace: trace.write(json.dumps(sys.argv[1:])+"\\n")\nif sys.argv[1] == "run": json.dump(sys.argv[1:],open(os.environ["CALL_LOG"],"w"))\n')
            docker.chmod(0o700)
            env = {"PATH": str(directory) + os.pathsep + os.environ["PATH"], "CALL_LOG": str(directory / "args.json"),
                   "COMMAND_LOG": str(directory / "commands.jsonl"),
                   "IDENTITY_APP_ID": "synthetic-client", "IDENTITY_APP_SECRET": "synthetic-secret", **values}
            result = subprocess.run(["bash", str(ROOT / "src/user_portal/start-api.sh")], env=env, capture_output=True, text=True)
            log = directory / "args.json"
            args = json.loads(log.read_text()) if log.exists() else None
            commands = directory / "commands.jsonl"
            self.docker_calls = [json.loads(line) for line in commands.read_text().splitlines()] if commands.exists() else []
            self.assertNotIn(SECRET, result.stdout + result.stderr)
            return result, args

    @staticmethod
    def console(args):
        return [value for value in args if value.startswith("AdminConsole__")]

    def test_absent_console_adds_nothing(self):
        result, args = self.run_start({})
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual([], self.console(args))

    def test_configured_console_passes_each_value_as_one_argument(self):
        result, args = self.run_start({
            "USER_CONSOLE_CLIENT_ID": "console-client",
            "USER_CONSOLE_CLIENT_SECRET": SECRET,
            "USER_CONSOLE_REDIRECT_URI": "http://test-host/api/console/auth/callback",
            "USER_CONSOLE_POST_LOGOUT_URI": "http://test-host/api/console/auth/logout/return",
        })
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual([
            "AdminConsole__ClientId=console-client",
            "AdminConsole__ClientSecret=" + SECRET,
            "AdminConsole__RedirectUri=http://test-host/api/console/auth/callback",
            "AdminConsole__PostLogoutRedirectUri=http://test-host/api/console/auth/logout/return",
        ], self.console(args))
        for value in self.console(args):
            self.assertEqual("-e", args[args.index(value) - 1])

    def test_networks_become_indexed_settings_without_implicit_defaults(self):
        for value, expected in [("192.168.0.0/16,fd12:3456::/48", ["192.168.0.0/16", "fd12:3456::/48"]),
                                ("192.168.0.0/16,,", ["192.168.0.0/16", "", ""]),
                                ("invalid", ["invalid"]), ("", [])]:
            with self.subTest(value=value):
                result, args = self.run_start({"USER_CONSOLE_ALLOWED_NETWORKS": value})
                self.assertEqual(0, result.returncode, result.stderr)
                self.assertEqual([f"AdminConsole__AllowedNetworks__{i}={cidr}" for i, cidr in enumerate(expected)],
                                 self.console(args))
                for setting in self.console(args):
                    self.assertEqual("-e", args[args.index(setting) - 1])

    def test_half_configured_console_fails_before_docker_run(self):
        for missing in ["USER_CONSOLE_CLIENT_SECRET", "USER_CONSOLE_REDIRECT_URI"]:
            values = {"USER_CONSOLE_CLIENT_ID": "console-client", "USER_CONSOLE_CLIENT_SECRET": SECRET,
                      "USER_CONSOLE_REDIRECT_URI": "http://test-host/api/console/auth/callback"}
            del values[missing]
            result, args = self.run_start(values)
            self.assertNotEqual(0, result.returncode)
            self.assertIn(missing, result.stderr)
            self.assertIsNone(args)

    def test_missing_or_directory_signing_key_fails_before_any_docker_operation(self):
        with tempfile.TemporaryDirectory(prefix="ruoyu-signing-preflight-") as temp:
            for path in [str(pathlib.Path(temp) / "missing.pem"), temp]:
                with self.subTest(path_kind="missing" if path.endswith(".pem") else "directory"):
                    result, args = self.run_start({
                        "EMENDA_STUDENT_ASSERTION_PRIVATE_KEY_FILE": path,
                        "EMENDA_STUDENT_ASSERTION_ISSUER": "test-portal",
                        "EMENDA_STUDENT_ASSERTION_AUDIENCE": "test-emenda",
                        "EMENDA_CALLER_NAME": "test-caller",
                    })
                    self.assertNotEqual(0, result.returncode)
                    self.assertIsNone(args)
                    self.assertEqual([], self.docker_calls)

    def run_caller(self, variables):
        source = (ROOT / "docs/deploy-test/scripts/rebuild-and-test.sh").read_text(encoding="utf-8-sig")
        start = source.index('BFF_APIS=(')
        end = source.index('\n', source.index('done', start))
        section = source[start:end]
        with tempfile.TemporaryDirectory(prefix="ruoyu-user-console-deploy-") as temp:
            directory = pathlib.Path(temp)
            for portal in ["teacher_portal", "user_portal"]:
                script = directory / "src" / portal / "start-api.sh"
                script.parent.mkdir(parents=True)
                key = portal.split("_")[0].upper() + "_CONSOLE"
                script.write_text(f'printf "{portal}|%s|%s|%s|%s\\n" "${{USER_CONSOLE_CLIENT_ID-unset}}" "${{{key}_CLIENT_ID-unset}}" '
                                  f'"${{{key}_REDIRECT_URI-unset}}" "${{{key}_POST_LOGOUT_URI-unset}}" >> "$CALL_LOG"\n')
                with script.open("a") as output:
                    output.write(f'printf "{portal}|%s|%s\\n" "${{{key}_ALLOWED_NETWORKS-unset}}" '
                                 f'"${{USER_CONSOLE_ALLOWED_NETWORKS-unset}}" >> "$NETWORK_LOG"\n')
            env = {"PATH": os.environ["PATH"], "REPO_ROOT": str(directory), "CALL_LOG": str(directory / "calls"), "NETWORK_LOG": str(directory / "networks"),
                   "IDENTITY_APP_ID_USER": "user", "IDENTITY_APP_SECRET_USER": "synthetic-secret",
                   "IDENTITY_APP_ID_TEACHER": "teacher", "IDENTITY_APP_SECRET_TEACHER": "synthetic-secret",
                   "IDENTITY_APP_ID_USER_CONSOLE": "console-client", "IDENTITY_APP_SECRET_USER_CONSOLE": SECRET,
                   **variables}
            result = subprocess.run(["bash"], input='set -euo pipefail\nexport -n USER_CONSOLE_ALLOWED_NETWORKS TEACHER_CONSOLE_ALLOWED_NETWORKS\nsleep() { wait "$SCRIPT_PID"; }\nkill() { :; }\n' + section,
                                    cwd=directory, env=env, capture_output=True, text=True)
            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertNotIn(SECRET, result.stdout + result.stderr)
            lines = (directory / "calls").read_text().splitlines()
            # Each Portal start script receives only its own console's values.
            self.assertEqual(2, len(lines))
            calls = {line.split("|")[0]: line.split("|")[1:] for line in lines}
            for portal in ["teacher_portal"]:
                self.assertEqual("unset", calls[portal][0], "USER_CONSOLE_* must not reach " + portal)
            self.network_calls = {line.split("|")[0]: line.split("|")[1:] for line in (directory / "networks").read_text().splitlines()}
            self.portal_calls = calls
            return "|".join(calls["user_portal"][1:])

    def test_deployment_caller_isolates_each_portals_networks(self):
        self.run_caller({"USER_CONSOLE_ALLOWED_NETWORKS": "192.168.1.0/24,fd12::/48",
                         "TEACHER_CONSOLE_ALLOWED_NETWORKS": "192.168.2.0/24"})
        self.assertEqual(["192.168.1.0/24,fd12::/48", "192.168.1.0/24,fd12::/48"], self.network_calls["user_portal"])
        self.assertEqual(["192.168.2.0/24", "unset"], self.network_calls["teacher_portal"])

    def test_deployment_caller_passes_the_first_registered_uri(self):
        self.assertEqual("console-client|http://a/cb|http://a/return", self.run_caller({
            "USER_CONSOLE_REDIRECT_URIS": "\n  http://a/cb\thttp://b/cb",
            "USER_CONSOLE_POST_LOGOUT_URIS": "http://a/return http://b/return"}))

    def test_deployment_caller_prefers_an_explicit_uri(self):
        self.assertEqual("console-client|http://x/cb|", self.run_caller({
            "USER_CONSOLE_REDIRECT_URI": "http://x/cb", "USER_CONSOLE_REDIRECT_URIS": "http://a/cb"}))

    def test_credentials_without_a_callback_pass_no_console_client(self):
        # Exported credentials without a registered callback must never reach the start script,
        # which would refuse to start the User Portal API.
        for registered in [None, "", "   "]:
            variables = {} if registered is None else {"USER_CONSOLE_REDIRECT_URIS": registered}
            self.assertEqual("||", self.run_caller(variables))

    def test_teacher_console_values_reach_only_teacher_portal(self):
        self.run_caller({"TEACHER_CONSOLE_REDIRECT_URIS": "https://h/teacher/api/console/auth/callback",
                         "IDENTITY_APP_ID_TEACHER_CONSOLE": "teacher-console", "IDENTITY_APP_SECRET_TEACHER_CONSOLE": SECRET})
        self.assertEqual(["unset", "teacher-console", "https://h/teacher/api/console/auth/callback", ""],
                         self.portal_calls["teacher_portal"])

if __name__ == "__main__":
    unittest.main()
