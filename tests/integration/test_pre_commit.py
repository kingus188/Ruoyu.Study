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
# Keep expected identities independent of the implementation so accidental changes fail.
TIMING = [
    "Ruoyu.Study.Student.Domain.Tests.VocabularyOverviewPostgresTests.CompleteHttpOverviewWith5000CardsAnd20000LogsHasConstantSqlAndBoundedLatency",
    "Ruoyu.Study.Student.Domain.Tests.VocabularyPlanStatsPostgresTests.ColdSinglePlanCompleteHttpUnder500ms",
    "Ruoyu.Study.Student.Domain.Tests.VocabularyPlanStatsPostgresTests.Cold100PlansCompleteHttpUnder500ms",
    "Ruoyu.Study.Student.Domain.Tests.VocabularyErrorPronePostgresTests.ColdAndFiveWarmCompleteHttpWith5000Cards20000LogsAnd15000AttemptsStayUnder500ms",
    "Ruoyu.Study.Student.Domain.Tests.VocabularyWordListPostgresTests.ColdAndFiveWarmCompleteHttpWith5000Cards15000QuestionsStayUnder500ms",
]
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
timing = json.loads(os.environ["SCHEDULING_TIMING"])
ordinary = json.loads(os.environ["SCHEDULING_ORDINARY"])
selection = args[args.index("--filter") + 1] if "--filter" in args else ""
if selection.startswith("FullyQualifiedName="):
    selected = [name for name in timing + ordinary if name == selection.split("=", 1)[1]]
else:
    excluded = [part.split("!=", 1)[1] for part in selection.split("&") if "!=" in part]
    selected = [name for name in timing + ordinary if name not in excluded]
with open(os.environ["SCHEDULING_CALLS"], "a") as output:
    output.write(json.dumps({"args": args, "selected": selected, "pid": os.getpid()}) + "\n")
group = "ordinary" if selected == ordinary else str(timing.index(selected[0]) + 1) if len(selected) == 1 and selected[0] in timing else "invalid"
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


class PreCommitSchedulingTests(unittest.TestCase):
    def run_runner(self, scenario="", skip_integration=True, skip_tests=False):
        with tempfile.TemporaryDirectory(prefix="pre-commit-scheduling-") as temporary:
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
            python = tools / "python3"
            # Unrelated phase-0 checks are inert; only the real Student runner executes.
            python.write_text(f"#!{sys.executable}\nimport os, sys\n"
                              "if sys.argv[1:2] == ['tests/integration/scripts/run_student_tests.py']:\n"
                              f"    os.execv({sys.executable!r}, [{sys.executable!r}] + sys.argv[1:])\n")
            dotnet = tools / "dotnet"
            dotnet.write_text(f"#!{sys.executable}\n" + FAKE_DOTNET)
            python.chmod(0o755)
            dotnet.chmod(0o755)
            calls = root / "calls.jsonl"
            env = os.environ.copy()
            env.update(PATH=str(tools) + os.pathsep + env.get("PATH", ""),
                       SCHEDULING_CALLS=str(calls), SCHEDULING_TIMING=json.dumps(TIMING),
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

    def assert_partition(self, calls):
        self.assertEqual([call["selected"] for call in calls], [ORDINARY] + [[name] for name in TIMING])
        self.assertEqual(len({call["pid"] for call in calls}), 6)
        self.assertEqual(len({call["args"][call["args"].index("--results-directory") + 1] for call in calls}), 6)
        ordinary_filter = "&".join("FullyQualifiedName!=" + name for name in TIMING)
        for index, call in enumerate(calls):
            args = call["args"]
            self.assertEqual(args[:2], ["test", PROJECT])
            self.assertEqual(args[args.index("--configuration") + 1], "Release")
            self.assertIn("--no-build", args)
            expected = ordinary_filter if index == 0 else "FullyQualifiedName=" + TIMING[index - 1]
            self.assertEqual(args[args.index("--filter") + 1], expected)
            if index:
                self.assertIn("console;verbosity=detailed", args)

    def test_exact_once_order_and_new_ordinary_coverage_with_both_integration_modes(self):
        for skip_integration in (False, True):
            with self.subTest(skip_integration=skip_integration):
                result, calls = self.run_runner(skip_integration=skip_integration)
                self.assertEqual(result.returncode, 0, result.stdout)
                self.assert_partition(calls)

    def test_every_group_failure_fails_overall_without_omitting_later_groups(self):
        for group in ("ordinary", "1", "2", "3", "4", "5"):
            with self.subTest(group=group):
                result, calls = self.run_runner("fail-" + group)
                self.assertNotEqual(result.returncode, 0, result.stdout)
                self.assert_partition(calls)
                self.assertIn("dotnet test exited 7", result.stdout)

    def test_no_match_missing_report_wrong_extra_and_skipped_timing_cannot_pass(self):
        for group in ("1", "2", "3", "4", "5"):
            for failure in ("empty", "missing", "wrong", "extra", "skip"):
                with self.subTest(group=group, failure=failure):
                    result, calls = self.run_runner(failure + "-" + group)
                    self.assertNotEqual(result.returncode, 0, result.stdout)
                    self.assertEqual(len(calls), 6)
                    self.assertIn("Student timing-" + group + " FAILED", result.stdout)

    def test_skip_tests_omits_all_student_processes(self):
        result, calls = self.run_runner(skip_tests=True)
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertEqual(calls, [])

    def test_ordinary_group_cannot_pass_without_actual_results(self):
        for failure in ("empty", "missing"):
            with self.subTest(failure=failure):
                result, calls = self.run_runner(failure + "-ordinary")
                self.assertNotEqual(result.returncode, 0, result.stdout)
                self.assertEqual(len(calls), 6)
                self.assertIn("Student ordinary FAILED", result.stdout)


if __name__ == "__main__":
    unittest.main()
