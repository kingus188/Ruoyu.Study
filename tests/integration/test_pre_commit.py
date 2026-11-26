"""Exercise the real pre-commit scheduling without a SDK, network or services."""

import json
import os
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
PROJECT = "src/services/ruoyu.student/src/Tests/Ruoyu.Study.Student.Domain.Tests.csproj"
ORDINARY = [
    "Ruoyu.Study.Student.Domain.Tests.ExistingTest.Passes",
    "Ruoyu.Study.Student.Domain.Tests.FutureTest.ColdNewOrdinaryCase",
]

FAKE_DOTNET = r'''
import json, os, sys
import xml.etree.ElementTree as ET
from pathlib import Path
args = sys.argv[1:]
if not args or args[0] != "test":
    sys.exit(0)
selected = json.loads(os.environ["SCHEDULING_ORDINARY"])
with open(os.environ["SCHEDULING_CALLS"], "a") as output:
    output.write(json.dumps({"args": args, "selected": selected, "pid": os.getpid()}) + "\n")
group = "ordinary"
scenario = os.environ.get("SCHEDULING_SCENARIO", "")
if scenario == "fail-" + group:
    sys.exit(7)
if "--results-directory" not in args or scenario == "missing-" + group:
    sys.exit(0)
if scenario == "empty-" + group:
    selected = []
if scenario == "wrong-" + group:
    selected = ordinary[:1]
if scenario == "extra-" + group:
    selected += ordinary[:1]
ns = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"
ET.register_namespace("", ns)
root = ET.Element("{" + ns + "}TestRun")
results = ET.SubElement(root, "{" + ns + "}Results")
definitions = ET.SubElement(root, "{" + ns + "}TestDefinitions")
for index, name in enumerate(selected):
    test_id = str(index)
    outcome = "NotExecuted" if scenario == "skip-" + group else "Passed"
    ET.SubElement(results, "{" + ns + "}UnitTestResult", testId=test_id, outcome=outcome)
    test = ET.SubElement(definitions, "{" + ns + "}UnitTest", id=test_id)
    class_name, method = name.rsplit(".", 1)
    ET.SubElement(test, "{" + ns + "}TestMethod", className=class_name, name=method)
report = Path(args[args.index("--results-directory") + 1]) / "results.trx"
report.write_text(ET.tostring(root, encoding="unicode"))
'''

# Execute the copied Student runner with a portable fake SDK process. Native
# Windows subprocesses cannot launch the extensionless shebang tools Bash uses.
STUDENT_DRIVER = '''
import runpy
import subprocess
import sys
from unittest.mock import patch

run = subprocess.run
def run_fake_dotnet(command, **kwargs):
    if command[0] != "dotnet":
        raise AssertionError(f"Unexpected Student command: {command}")
    return run([sys.executable, "bin/dotnet.py", *command[1:]], **kwargs)

sys.argv = sys.argv[1:]
with patch.object(subprocess, "run", run_fake_dotnet):
    runpy.run_path(sys.argv[0], run_name="__main__")
'''


class PreCommitSchedulingTests(unittest.TestCase):
    def run_runner(self, scenario="", skip_integration=True, skip_tests=False):
        with tempfile.TemporaryDirectory(prefix="pre-commit scheduling ") as temporary:
            root = Path(temporary)
            scripts = root / "tests/integration/scripts"
            scripts.mkdir(parents=True)
            for name in ("pre-commit.sh", "run_student_tests.py"):
                shutil.copyfile(ROOT / "tests/integration/scripts" / name, scripts / name)
            project = root / PROJECT
            project.parent.mkdir(parents=True)
            project.touch()
            tools = root / "bin"
            tools.mkdir()
            # Bash waits for the driver and propagates its exit status. Other
            # phase-0 checks have no inputs in this isolated checkout.
            for name, body in {
                "python3": ('if [ "$1" = tests/integration/scripts/run_student_tests.py ]; then\n'
                            '  exec "$SCHEDULING_PYTHON" bin/student_driver.py "$@"\nfi\n'),
                "dotnet": 'exec "$SCHEDULING_PYTHON" bin/dotnet.py "$@"\n',
            }.items():
                launcher = tools / name
                launcher.write_bytes(("#!/bin/sh\n" + body).encode("ascii"))
                launcher.chmod(0o755)
            (tools / "student_driver.py").write_text(STUDENT_DRIVER, encoding="utf-8")
            (tools / "dotnet.py").write_text(FAKE_DOTNET, encoding="utf-8")
            calls = root / "calls.jsonl"
            env = os.environ.copy()
            env.update(PATH=str(tools) + os.pathsep + env.get("PATH", ""),
                       SCHEDULING_CALLS=str(calls), SCHEDULING_PYTHON=Path(sys.executable).as_posix(),
                       SCHEDULING_ORDINARY=json.dumps(ORDINARY), SCHEDULING_SCENARIO=scenario)
            command = ["bash", str(scripts / "pre-commit.sh"), "--skip-docker", "--skip-e2e"]
            if skip_integration:
                command.append("--skip-integration")
            if skip_tests:
                command.append("--skip-tests")
            result = subprocess.run(command, cwd=root, env=env, text=True,
                                    stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=30)
            invocations = [json.loads(line) for line in calls.read_text().splitlines()] if calls.exists() else []
            return result, invocations

    def test_all_student_tests_run_once_in_both_integration_modes(self):
        for skip in (False, True):
            result, calls = self.run_runner(skip_integration=skip)
            self.assertEqual(result.returncode, 0, result.stdout)
            self.assertEqual([call["selected"] for call in calls], [ORDINARY], result.stdout)
            self.assertNotIn("--filter", calls[0]["args"])
            self.assertIn("--no-build", calls[0]["args"])

    def test_failed_run_or_missing_evidence_fails_the_gate(self):
        for failure, diagnostic in (("fail", "exit status 7"), ("empty", "Student produced no passed tests"),
                                    ("missing", "FileNotFoundError"), ("skip", "Student produced no passed tests")):
            with self.subTest(failure=failure):
                result, calls = self.run_runner(failure + "-ordinary")
                self.assertNotEqual(result.returncode, 0, result.stdout)
                self.assertEqual(len(calls), 1, result.stdout)
                self.assertIn(diagnostic, result.stdout)

    def test_skip_tests_omits_all_student_processes(self):
        result, calls = self.run_runner(skip_tests=True)
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertEqual(calls, [])

if __name__ == "__main__":
    unittest.main()
