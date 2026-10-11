#!/usr/bin/env python3
"""Run the actual Lexarbor deployment section with isolated Docker/HTTP stubs."""
import os
import pathlib
import subprocess
import tempfile
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]
SCRIPT = ROOT / "docs/deploy-test/scripts/rebuild-and-test.sh"
POST_LOGOUT_KEY = "AdminAuthentication__OidcCode__PostLogoutRedirectUri="
FIRST = "http://test-host:5008/admin/auth/logout/return"
SECOND = "http://other-host:5008/admin/auth/logout/return"


class LexarborPostLogout(unittest.TestCase):
    def run_deployment(self, variables, expected):
        source = SCRIPT.read_text(encoding="utf-8-sig")
        start = source.index("# 3.2b Lexarbor")
        end = source.index("# 3.3 Student/Mistake/Homework", start)
        section = source[start:end]
        # Keep set -u and execute every line of the production section; only the
        # external Docker/HTTP operations are stubbed. No host service is touched.
        harness = """set -euo pipefail
docker() {
    if [ "$1" = run ]; then
        printf '%s\\0' "$@" > "$DOCKER_CALL_LOG"
    fi
    return 0
}
curl() { return 0; }
sleep() { return 0; }
""" + section + 'echo "CONTINUED_TO_DOWNSTREAM_SERVICES"\n'
        with tempfile.TemporaryDirectory(prefix="ruoyu-lexarbor-logout-") as temporary:
            directory = pathlib.Path(temporary)
            call_log = directory / "docker-run.args"
            # Do not inherit optional variables from the developer environment.
            environment = {
                "PATH": os.environ["PATH"],
                "REPO_ROOT": str(directory),
                "DOCKER_CALL_LOG": str(call_log),
                "LEXARBOR_IMAGE": "synthetic-image",
                "LEXARBOR_CONTAINER_NAME": "lexarbor-regression",
                "LEXARBOR_PORT": "5008",
                "LEXARBOR_PUBLIC_API_PERMIT_LIMIT": "3000",
                "LEXARBOR_REDIRECT_URIS": "http://test-host:5008/admin/auth/callback",
                "IDENTITY_APP_ID_LEXARBOR": "synthetic-client",
                "IDENTITY_APP_SECRET_LEXARBOR": "synthetic-secret-canary",
                **variables,
            }
            result = subprocess.run(
                ["bash"], input=harness, env=environment,
                capture_output=True, text=True,
            )
            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            self.assertIn("CONTINUED_TO_DOWNSTREAM_SERVICES", result.stdout)
            self.assertNotIn("synthetic-secret-canary", result.stdout + result.stderr)
            arguments = call_log.read_bytes().decode().split("\0")
            post_logout = [value for value in arguments if value.startswith(POST_LOGOUT_KEY)]
            self.assertEqual([] if expected is None else [POST_LOGOUT_KEY + expected], post_logout)
            if expected is not None:
                self.assertEqual("-e", arguments[arguments.index(post_logout[0]) - 1])

    def test_unset_optional_inputs_continue_without_post_logout_environment(self):
        self.run_deployment({}, None)

    def test_explicit_empty_collection_continues_without_post_logout_environment(self):
        self.run_deployment({"LEXARBOR_POST_LOGOUT_URIS": ""}, None)

    def test_collection_defaults_to_first_registered_uri(self):
        self.run_deployment({"LEXARBOR_POST_LOGOUT_URIS": FIRST + " " + SECOND}, FIRST)

    def test_explicit_redirect_overrides_collection(self):
        self.run_deployment({
            "LEXARBOR_POST_LOGOUT_URIS": FIRST + " " + SECOND,
            "LEXARBOR_POST_LOGOUT_REDIRECT_URI": SECOND,
        }, SECOND)


if __name__ == "__main__":
    unittest.main()
