#!/usr/bin/env python3
"""Emenda deploys from its own repository (ADR-0031): the rebuild script never starts, stops or upgrades it, needs
the Portal caller key from deployment secrets, and every container the deployment scripts start rotates its log."""
import os
import pathlib
import re
import subprocess
import tempfile
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]
SCRIPT = ROOT / "docs/deploy-test/scripts/rebuild-and-test.sh"
SECRET = "synthetic-emenda-caller-key"
# Every script that starts a long-running container.
STARTERS = [SCRIPT, *sorted((ROOT / "script/env-script").glob("*/start.sh")),
            ROOT / "src/user_portal/start-api.sh", ROOT / "src/user_portal/start-web.sh",
            ROOT / "src/teacher_portal/start-api.sh", ROOT / "src/teacher_portal/start-web.sh"]


class EmendaExternal(unittest.TestCase):
    source = SCRIPT.read_text(encoding="utf-8-sig")

    def section(self, start, end):
        begin = self.source.index(start)
        return self.source[begin:self.source.index(end, begin)]

    def run_bash(self, script, env, curl_status=0):
        with tempfile.TemporaryDirectory(prefix="ruoyu-emenda-") as temp:
            directory = pathlib.Path(temp)
            stubs = 'docker() { echo "$*" >> "$CALL_LOG"; return 33; }\n'
            stubs += 'curl() { echo "$*" >> "$CALL_LOG"; return "$CURL_STATUS"; }\n'
            result = subprocess.run(["bash", "-euo", "pipefail", "-c", stubs + script],
                                    env={**os.environ, "CALL_LOG": (directory / "calls").as_posix(),
                                         "CURL_STATUS": str(curl_status), **env},
                                    capture_output=True, text=True, timeout=10)
            calls = (directory / "calls").read_text() if (directory / "calls").exists() else ""
            return result, calls

    def test_the_rebuild_script_does_not_start_or_stop_emenda(self):
        self.assertNotIn("EMENDA_IMAGE", self.source)
        self.assertNotIn("EMENDA_CONTAINER_NAME", self.source)
        self.assertNotIn("ghcr.io/philfanzhou/emenda", self.source)
        stopped = self.section("BUSINESS_CONTAINERS=(", ")")
        self.assertNotIn("emenda", stopped.lower())
        # Emenda owns its database; the script does not create it.
        self.assertNotIn("ruoyu_study_mistake", self.section("# 0.5", "# 0.6"))

    def test_rebuild_leaves_the_external_homework_service_and_database_alone(self):
        containers = self.section("BUSINESS_CONTAINERS=(", ")").lower()
        for name in ("exercita", "homework"):
            self.assertNotIn(name, containers)
        self.assertNotIn("ruoyu_study_homework", self.section("# 0.5", "# 0.6"))
        self.assertNotRegex(self.source, r"(?:exercita|homework)/start\.sh")

    def test_a_missing_caller_key_stops_before_any_container_changes(self):
        preamble = "\n".join(line for line in self.source.splitlines() if line.startswith(("MISTAKE_API_KEY=", "EMENDA_READY_URL=")))
        check = self.section("# 0.6", "# ---------- Phase 1")
        script = preamble + "\n" + check + '\necho "KEY=${MISTAKE_API_KEY}"; bash -c \'test "$MISTAKE_API_KEY" = "' + SECRET + '" && echo EXPORTED\''
        result, calls = self.run_bash(script, {})
        self.assertEqual(1, result.returncode)
        self.assertIn("MISTAKE_API_KEY is required", result.stderr)
        self.assertEqual("", calls)
        for variable in ("MISTAKE_API_KEY", "EMENDA_API_KEY"):
            result, _ = self.run_bash(script, {variable: SECRET})
            self.assertEqual(0, result.returncode, result.stderr)
            self.assertIn("EXPORTED", result.stdout)

    def test_readiness_is_only_checked(self):
        check = 'EMENDA_READY_URL=http://emenda.invalid/health/ready\n' + self.section("# 3.2c Emenda", "# 3.4 BFF")
        for status, expected in ((0, "[OK] Emenda ready"), (7, "[WARN] Emenda")):
            result, calls = self.run_bash(check, {}, curl_status=status)
            self.assertEqual(0, result.returncode, result.stderr)
            self.assertIn(expected, result.stdout)
            self.assertEqual("-fsS --max-time 5 http://emenda.invalid/health/ready\n", calls)

    def test_studia_is_health_checked_before_any_container_changes(self):
        self.assertNotIn("ruoyu-student", self.source)
        self.assertNotIn("ruoyu_study_student", self.source)
        self.assertLess(self.source.index("STUDIA_READY_URL"), self.source.index("docker stop"))

    def test_every_started_container_rotates_its_log(self):
        for script in STARTERS:
            text = script.read_text(encoding="utf-8-sig")
            runs = re.findall(r"docker run -d(?:[^\n]*\\\n)*[^\n]*", text)
            self.assertTrue(runs, script)
            for run in runs:
                self.assertIn("--log-opt max-size=", run, f"{script}: {run.splitlines()[1:3]}")
                self.assertIn("--log-opt max-file=", run, f"{script}: {run.splitlines()[1:3]}")


if __name__ == "__main__":
    unittest.main()
