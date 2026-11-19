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
DATABASE = 'Host=database.internal;Database=lexarbor;Username=app;Password="synthetic;secret $canary"'


class LexarborPostLogout(unittest.TestCase):
    def test_database_required_before_container_changes(self):
        source = SCRIPT.read_text(encoding="utf-8-sig")
        preflight = source[:source.index("# 0.5")]
        with tempfile.TemporaryDirectory(prefix="ruoyu-lexarbor-database-") as temporary:
            directory = pathlib.Path(temporary)
            docker = directory / "docker"
            docker.write_text('''#!/bin/sh
case "$1" in
    info|--version) exit 0 ;;
    ps) printf '%s\\n' ruoyu-postgres ruoyu-consul ruoyu-opensearch ruoyu-seaweedfs ;;
    *) exit 33 ;;
esac
''')
            docker.chmod(0o700)
            # Use the real script location for its root resolution; stop after preflight.
            preflight = preflight.replace('${BASH_SOURCE[0]}', str(SCRIPT))
            for value in (None, "", " \t ", DATABASE):
                with self.subTest(configured=value == DATABASE):
                    env = {"PATH": str(directory) + os.pathsep + os.environ["PATH"],
                           "CONSUL_TOKEN": "synthetic-token"}
                    if value is not None:
                        env["LEXARBOR_DATABASE_CONNECTION_STRING"] = value
                    result = subprocess.run(["bash", "-s", "--", "--environment", "test"], input=preflight, env=env,
                                            capture_output=True, text=True)
                    self.assertEqual(0 if value == DATABASE else 1, result.returncode,
                                     result.stdout + result.stderr)
                    if value != DATABASE:
                        self.assertIn("LEXARBOR_DATABASE_CONNECTION_STRING", result.stderr)
                    self.assertNotIn(DATABASE, result.stdout + result.stderr)

    def test_invalid_student_credentials_stop_before_container_changes(self):
        with tempfile.TemporaryDirectory(prefix="ruoyu-lexarbor-credentials-") as temporary:
            directory = pathlib.Path(temporary)
            docker = directory / "docker"
            docker.write_text("""#!/bin/sh
case "$1" in
    info|--version) exit 0 ;;
    ps) printf '%s\n' ruoyu-postgres ruoyu-consul ruoyu-opensearch ruoyu-seaweedfs ;;
    *) printf '%s\n' "$1" >> "$DOCKER_CALL_LOG"; exit 33 ;;
esac
""")
            docker.chmod(0o700)
            public_file = directory / "student.env"
            public_file.write_text("Lexarbor__ApiKey=synthetic-catalog-key\n")
            public_file.chmod(0o644)
            commands = [
                SCRIPT,
                ROOT / "src/services/ruoyu.student/start.sh",
            ]
            for command in commands:
                for path in ("student.env", str(directory / "missing.env"), str(public_file)):
                    with self.subTest(script=command.name, path=path):
                        call_log = directory / "docker-calls"
                        env = {
                            "PATH": str(directory) + os.pathsep + os.environ["PATH"],
                            "CONSUL_TOKEN": "synthetic-consul-token",
                            "DOCKER_CALL_LOG": str(call_log),
                            "STUDENT_LEXARBOR_ENV_FILE": path,
                        }
                        arguments = ["--environment", "test"] if command == SCRIPT else []
                        result = subprocess.run(["bash", str(command), *arguments], cwd=directory,
                                                env=env, capture_output=True, text=True)
                        self.assertEqual(1, result.returncode, result.stdout + result.stderr)
                        self.assertIn("STUDENT_LEXARBOR_ENV_FILE", result.stderr)
                        self.assertFalse(call_log.exists())

    def run_deployment(self, variables, expected):
        source = SCRIPT.read_text(encoding="utf-8-sig")
        start = source.index("# 3.2b Lexarbor")
        end = source.index("# 3.2c Emenda", start)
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
                "LEXARBOR_DATABASE_CONNECTION_STRING": DATABASE,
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
            self.assertIn("ConnectionStrings__Default=" + DATABASE, arguments)
            self.assertNotIn(DATABASE, result.stdout + result.stderr)
            rate_limit = "RateLimits__PublicApi__PermitLimit=3000"
            if variables.get("STUDENT_LEXARBOR_ENV_FILE"):
                self.assertNotIn(rate_limit, arguments)
                self.assertNotIn(variables["STUDENT_LEXARBOR_ENV_FILE"], arguments)
            else:
                self.assertIn(rate_limit, arguments)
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

    def test_api_key_deployment_omits_legacy_public_rate_limit(self):
        self.run_deployment({"STUDENT_LEXARBOR_ENV_FILE": "/external/student-lexarbor.env"}, None)


if __name__ == "__main__":
    unittest.main()
