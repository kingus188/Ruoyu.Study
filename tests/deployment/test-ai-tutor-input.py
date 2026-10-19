#!/usr/bin/env python3
"""Exercise the actual startup script and deployment caller with inert commands."""
import json
import os
import pathlib
import subprocess
import tempfile
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]


class AiTutorInput(unittest.TestCase):
    def run_start(self, value):
        with tempfile.TemporaryDirectory(prefix="ruoyu-ai-tutor-") as temp:
            directory = pathlib.Path(temp)
            docker = directory / "docker"
            docker.write_text('#!/usr/bin/env python3\nimport os,sys,json\nif sys.argv[1] == "run": json.dump(sys.argv[1:],open(os.environ["CALL_LOG"],"w"))\n')
            docker.chmod(0o700)
            env = {"PATH": str(directory) + os.pathsep + os.environ["PATH"], "CALL_LOG": str(directory / "args.json"),
                   "IDENTITY_APP_ID": "synthetic-client", "IDENTITY_APP_SECRET": "synthetic-secret"}
            if value is not None:
                env["AI_TUTOR_URL"] = value
            result = subprocess.run(["bash", str(ROOT / "src/user_portal/start-api.sh")], env=env, capture_output=True, text=True)
            self.assertEqual(0, result.returncode, result.stderr)
            self.assertNotIn("synthetic-secret", result.stdout + result.stderr)
            args = json.loads((directory / "args.json").read_text())
            selected = [x for x in args if x.startswith("AiTutorService__Url=")]
            self.assertEqual([] if not value else ["AiTutorService__Url=" + value], selected)
            if selected:
                self.assertEqual("-e", args[args.index(selected[0]) - 1])

    def test_absent_override_is_omitted(self):
        self.run_start(None)

    def test_empty_override_is_omitted(self):
        self.run_start("")

    def test_explicit_url_is_one_argument(self):
        self.run_start("http://synthetic-provider:3010/tutor/")

    def test_existing_deployment_caller_inherits_exported_input(self):
        source = (ROOT / "docs/deploy-test/scripts/rebuild-and-test.sh").read_text(encoding="utf-8-sig")
        # Run the unchanged actual Portal invocation block, replacing only the external
        # start scripts with inert argument collectors in an owned temporary tree.
        start = source.index('BFF_APIS=(')
        end = source.index('\n', source.index('done', start))
        section = source[start:end]
        with tempfile.TemporaryDirectory(prefix="ruoyu-ai-deploy-") as temp:
            directory = pathlib.Path(temp)
            for portal in ["teacher_portal", "user_portal", "assistant_portal"]:
                script = directory / "src" / portal / "start-api.sh"
                script.parent.mkdir(parents=True)
                script.write_text('printf "%s\\n" "${AI_TUTOR_URL-unset}" >> "$CALL_LOG"\n')
            env = {"PATH": os.environ["PATH"], "REPO_ROOT": str(directory), "CALL_LOG": str(directory / "calls"),
                   "AI_TUTOR_URL": "http://synthetic-provider:3010/tutor/",
                   "IDENTITY_APP_ID_USER": "user", "IDENTITY_APP_SECRET_USER": "synthetic-secret",
                   "IDENTITY_APP_ID_TEACHER": "teacher", "IDENTITY_APP_SECRET_TEACHER": "synthetic-secret",
                   "IDENTITY_APP_ID_ASSISTANT": "assistant", "IDENTITY_APP_SECRET_ASSISTANT": "synthetic-secret"}
            result = subprocess.run(["bash"], input='set -euo pipefail\nsleep() { wait "$SCRIPT_PID"; }\nkill() { :; }\n' + section, cwd=directory, env=env, capture_output=True, text=True)
            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertEqual([env["AI_TUTOR_URL"]] * 3, (directory / "calls").read_text().splitlines())

    def test_seed_and_appsettings_are_disabled(self):
        for relative in ["script/env-script/06-consul/config/kv/service-endpoints.json", "src/user_portal/backend/WebApi/appsettings.json"]:
            self.assertEqual("", json.loads((ROOT / relative).read_text())["AiTutorService"]["Url"])


if __name__ == "__main__":
    unittest.main()
