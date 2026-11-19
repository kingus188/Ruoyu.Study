#!/usr/bin/env python3
"""Exercise the real entry point without a Docker daemon or remote writes."""
import os
import pathlib
import subprocess
import tempfile
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]
SCRIPT = ROOT / "docs/deploy-test/scripts/rebuild-and-test.sh"


class RebuildEnvironment(unittest.TestCase):
    def run_entry(self, arguments):
        with tempfile.TemporaryDirectory(prefix="ruoyu-rebuild-guard-") as temporary:
            directory = pathlib.Path(temporary)
            log = directory / "docker-calls"
            docker = directory / "docker"
            docker.write_text('#!/bin/sh\nprintf "%s\\n" "$*" >> "$DOCKER_CALL_LOG"\nexit 33\n')
            docker.chmod(0o700)
            result = subprocess.run(
                ["bash", str(SCRIPT), *arguments], cwd=directory,
                env={"PATH": str(directory) + os.pathsep + os.environ["PATH"],
                     "DOCKER_CALL_LOG": str(log)},
                text=True, capture_output=True, timeout=10,
            )
            return result, log.read_text() if log.exists() else ""

    def test_rejected_invocations_never_reach_docker(self):
        for arguments in ([], ["--environment"], ["--environment", "production"],
                          ["--environment", "staging"], ["--environment=test"],
                          ["--environment", "test", "--force"],
                          ["--unknown", "test"], ["--help", "--force"]):
            with self.subTest(arguments=arguments):
                result, calls = self.run_entry(arguments)
                self.assertEqual(2, result.returncode, result.stderr)
                self.assertIn("test-only", result.stderr)
                self.assertEqual("", calls)

    def test_help_has_no_side_effects(self):
        result, calls = self.run_entry(["--help"])
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertIn("stops the business stack", result.stdout)
        self.assertEqual("", calls)

    def test_explicit_test_reaches_existing_preflight(self):
        result, calls = self.run_entry(["--environment", "test"])
        self.assertEqual(1, result.returncode, result.stderr)
        self.assertIn("Docker not available", result.stdout)
        self.assertEqual("info\n", calls)


if __name__ == "__main__":
    unittest.main()
