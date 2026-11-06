#!/usr/bin/env python3
"""The Student start script's optional AI provider for sign-in lines (LoginQuoteAi)."""
import json
import os
import pathlib
import subprocess
import tempfile
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]
SECRET = "synthetic-quote-ai-key-canary"


class StudentLoginQuoteAi(unittest.TestCase):
    def run_start(self, values):
        with tempfile.TemporaryDirectory(prefix="ruoyu-student-quote-") as temp:
            directory = pathlib.Path(temp)
            docker = directory / "docker"
            docker.write_text('#!/usr/bin/env python3\nimport os,sys,json\nif sys.argv[1] == "run": json.dump(sys.argv[1:],open(os.environ["CALL_LOG"],"w"))\n')
            docker.chmod(0o700)
            env = {"PATH": str(directory) + os.pathsep + os.environ["PATH"], "CALL_LOG": str(directory / "args.json"), **values}
            result = subprocess.run(["bash", str(ROOT / "src/services/ruoyu.student/start.sh")], env=env, capture_output=True, text=True)
            self.assertEqual(0, result.returncode, result.stderr)
            self.assertNotIn(SECRET, result.stdout + result.stderr)
            return [v for v in json.loads((directory / "args.json").read_text()) if v.startswith("LoginQuoteAi__")]

    def test_without_a_key_nothing_is_passed(self):
        self.assertEqual([], self.run_start({}))

    def test_defaults_to_the_analysis_provider(self):
        self.assertEqual([f"LoginQuoteAi__ApiKey={SECRET}", "LoginQuoteAi__BaseUrl=https://vl.example/v1", "LoginQuoteAi__Model=vl-model"],
                         self.run_start({"VL_API_KEY": SECRET, "VL_API_BASE_URL": "https://vl.example/v1", "VL_MODEL": "vl-model"}))

    def test_own_provider_wins(self):
        self.assertEqual([f"LoginQuoteAi__ApiKey={SECRET}", "LoginQuoteAi__BaseUrl=https://text.example/v1", "LoginQuoteAi__Model=text-model"],
                         self.run_start({"VL_API_KEY": "other", "LOGIN_QUOTE_AI_API_KEY": SECRET,
                                         "LOGIN_QUOTE_AI_BASE_URL": "https://text.example/v1", "LOGIN_QUOTE_AI_MODEL": "text-model"}))


if __name__ == "__main__":
    unittest.main()
