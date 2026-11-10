#!/usr/bin/env python3
"""Run ordinary Student tests, then each HTTP timing case in a fresh process."""

import shlex
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET
from pathlib import Path


PROJECT = "src/services/ruoyu.student/src/Tests/Ruoyu.Study.Student.Domain.Tests.csproj"
TIMING_TESTS = (
    "Ruoyu.Study.Student.Domain.Tests.VocabularyOverviewPostgresTests.CompleteHttpOverviewWith5000CardsAnd20000LogsHasConstantSqlAndBoundedLatency",
    "Ruoyu.Study.Student.Domain.Tests.VocabularyPlanStatsPostgresTests.ColdSinglePlanCompleteHttpUnder500ms",
    "Ruoyu.Study.Student.Domain.Tests.VocabularyPlanStatsPostgresTests.Cold100PlansCompleteHttpUnder500ms",
    "Ruoyu.Study.Student.Domain.Tests.VocabularyErrorPronePostgresTests.ColdAndFiveWarmCompleteHttpWith5000Cards20000LogsAnd15000AttemptsStayUnder500ms",
    "Ruoyu.Study.Student.Domain.Tests.VocabularyWordListPostgresTests.ColdAndFiveWarmCompleteHttpWith5000Cards15000QuestionsStayUnder500ms",
)
NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}


def verify_report(report, expected):
    """VSTest can exit zero without matching tests; require actual execution."""
    root = ET.parse(report).getroot()
    results = root.findall("./t:Results/t:UnitTestResult", NS)
    if not results:
        raise ValueError("no test results were recorded")
    if expected is not None:
        methods = {}
        for test in root.findall("./t:TestDefinitions/t:UnitTest", NS):
            method = test.find("t:TestMethod", NS)
            if method is not None:
                methods[test.get("id")] = f"{method.get('className')}.{method.get('name')}"
        if (len(results) != 1 or results[0].get("outcome") != "Passed"
                or methods.get(results[0].get("testId")) != expected):
            raise ValueError(f"expected exactly one passed execution of {expected}")
    return len(results)


def main():
    configuration = sys.argv[1] if len(sys.argv) > 1 else "Release"
    ordinary_filter = "&".join(f"FullyQualifiedName!={name}" for name in TIMING_TESTS)
    groups = [("ordinary", ordinary_filter, None)] + [
        (f"timing-{index}", f"FullyQualifiedName={name}", name)
        for index, name in enumerate(TIMING_TESTS, 1)
    ]
    failed = False
    with tempfile.TemporaryDirectory(prefix="student-test-results-") as temporary:
        for label, selection, expected in groups:
            results = Path(temporary) / label
            results.mkdir()
            command = [
                "dotnet", "test", PROJECT, "--configuration", configuration, "--no-build",
                "--filter", selection, "--logger", "console;verbosity=detailed" if expected else "console;verbosity=minimal",
                "--logger", "trx;LogFileName=results.trx", "--results-directory", str(results),
            ]
            print(f"Student {label}: {shlex.join(command)}", flush=True)
            try:
                result = subprocess.run(command, check=False)
                if result.returncode != 0:
                    raise ValueError(f"dotnet test exited {result.returncode}")
                count = verify_report(results / "results.trx", expected)
                print(f"Student {label}: verified {count} test result(s)", flush=True)
            except (OSError, ET.ParseError, ValueError) as error:
                print(f"Student {label} FAILED: {error}", file=sys.stderr, flush=True)
                failed = True
    return int(failed)


if __name__ == "__main__":
    sys.exit(main())
