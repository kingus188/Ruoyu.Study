#!/usr/bin/env python3
"""Exercise the Mistake start script's administrator audiences input (ADR-0030)."""
import json
import os
import pathlib
import subprocess
import tempfile
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]


class MistakeAdminAudience(unittest.TestCase):
    def run_start(self, values):
        with tempfile.TemporaryDirectory(prefix="ruoyu-mistake-audience-") as temp:
            directory = pathlib.Path(temp)
            docker = directory / "docker"
            docker.write_text('#!/usr/bin/env python3\nimport os,sys,json\nif sys.argv[1] == "run": json.dump(sys.argv[1:],open(os.environ["CALL_LOG"],"w"))\n')
            docker.chmod(0o700)
            env = {"PATH": str(directory) + os.pathsep + os.environ["PATH"], "CALL_LOG": str(directory / "args.json"), **values}
            result = subprocess.run(["bash", str(ROOT / "src/services/ruoyu.mistake/start.sh")], env=env, capture_output=True, text=True)
            log = directory / "args.json"
            return result, (json.loads(log.read_text()) if log.exists() else None)

    @staticmethod
    def audience(args):
        return [value for value in args if value.startswith("IdentityService__AdminAudience=")]

    def test_absent_audiences_add_nothing(self):
        result, args = self.run_start({})
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual([], self.audience(args))

    def test_listed_audiences_pass_as_one_argument(self):
        result, args = self.run_start({"MISTAKE_ADMIN_AUDIENCES": "user-console-app teacher-console-app"})
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(["IdentityService__AdminAudience=user-console-app teacher-console-app"], self.audience(args))
        self.assertEqual("-e", args[args.index(self.audience(args)[0]) - 1])
        self.assertTrue(args[-1].startswith("ruoyu.study.mistake:"), args[-1])


if __name__ == "__main__":
    unittest.main()
