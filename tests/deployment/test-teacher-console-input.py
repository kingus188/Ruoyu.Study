#!/usr/bin/env python3
"""Exercise the Teacher Portal console inputs (ADR-0030) of the actual start script."""
import json
import os
import pathlib
import subprocess
import tempfile
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]
SECRET = "synthetic-teacher-console-secret-canary"


class TeacherConsoleInput(unittest.TestCase):
    def run_start(self, values):
        with tempfile.TemporaryDirectory(prefix="ruoyu-teacher-console-") as temp:
            directory = pathlib.Path(temp)
            docker = directory / "docker"
            docker.write_text('#!/usr/bin/env python3\nimport os,sys,json\nif sys.argv[1] == "run": json.dump(sys.argv[1:],open(os.environ["CALL_LOG"],"w"))\n')
            docker.chmod(0o700)
            env = {"PATH": str(directory) + os.pathsep + os.environ["PATH"], "CALL_LOG": str(directory / "args.json"),
                   "IDENTITY_APP_ID": "synthetic-client", "IDENTITY_APP_SECRET": "synthetic-secret", **values}
            result = subprocess.run(["bash", str(ROOT / "src/teacher_portal/start-api.sh")], env=env, capture_output=True, text=True)
            log = directory / "args.json"
            self.assertNotIn(SECRET, result.stdout + result.stderr)
            return result, (json.loads(log.read_text()) if log.exists() else None)

    @staticmethod
    def console(args):
        return [value for value in args if value.startswith("AdminConsole__")]

    def test_exam_signing_is_teacher_specific_and_requires_complete_inputs(self):
        with tempfile.TemporaryDirectory() as directory:
            key = pathlib.Path(directory) / "teacher.pem"
            key.write_text("synthetic signing file")
            result, args = self.run_start({"EMENDA_STUDENT_ASSERTION_PRIVATE_KEY_FILE": str(key)})
            self.assertEqual(0, result.returncode, result.stderr)
            self.assertFalse(any("StudentAssertion" in arg for arg in args))
            values = {"TEACHER_EMENDA_STUDENT_ASSERTION_PRIVATE_KEY_FILE": str(key),
                      "TEACHER_EMENDA_STUDENT_ASSERTION_ISSUER": "teacher",
                      "TEACHER_EMENDA_STUDENT_ASSERTION_AUDIENCE": "emenda"}
            result, args = self.run_start(values)
            self.assertNotEqual(0, result.returncode)
            self.assertIsNone(args)
            values["TEACHER_EMENDA_CALLER_NAME"] = "teacher-caller"
            result, args = self.run_start(values)
            self.assertEqual(0, result.returncode, result.stderr)
            self.assertIn(str(key) + ":/run/secrets/emenda-student-assertion.pem:ro", args)
            self.assertIn("EmendaService__CallerName=teacher-caller", args)

    def test_absent_console_adds_nothing(self):
        result, args = self.run_start({})
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual([], self.console(args))

    def test_configured_console_passes_each_value_as_one_argument(self):
        result, args = self.run_start({
            "TEACHER_CONSOLE_CLIENT_ID": "teacher-console",
            "TEACHER_CONSOLE_CLIENT_SECRET": SECRET,
            "TEACHER_CONSOLE_REDIRECT_URI": "https://h/teacher/api/console/auth/callback",
        })
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual([
            "AdminConsole__ClientId=teacher-console",
            "AdminConsole__ClientSecret=" + SECRET,
            "AdminConsole__RedirectUri=https://h/teacher/api/console/auth/callback",
        ], self.console(args))
        for value in self.console(args):
            self.assertEqual("-e", args[args.index(value) - 1])

    def test_networks_become_indexed_settings_without_implicit_defaults(self):
        for value, expected in [("192.168.0.0/16,fd12:3456::/48", ["192.168.0.0/16", "fd12:3456::/48"]),
                                ("192.168.0.0/16,,", ["192.168.0.0/16", "", ""]),
                                ("invalid", ["invalid"]), ("", [])]:
            with self.subTest(value=value):
                result, args = self.run_start({"TEACHER_CONSOLE_ALLOWED_NETWORKS": value})
                self.assertEqual(0, result.returncode, result.stderr)
                self.assertEqual([f"AdminConsole__AllowedNetworks__{i}={cidr}" for i, cidr in enumerate(expected)],
                                 self.console(args))
                for setting in self.console(args):
                    self.assertEqual("-e", args[args.index(setting) - 1])

    def test_half_configured_console_fails_before_docker_run(self):
        result, args = self.run_start({"TEACHER_CONSOLE_CLIENT_ID": "teacher-console", "TEACHER_CONSOLE_CLIENT_SECRET": SECRET})
        self.assertNotEqual(0, result.returncode)
        self.assertIsNone(args)


if __name__ == "__main__":
    unittest.main()
