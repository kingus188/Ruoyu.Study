#!/usr/bin/env python3
"""Serve the shipped console routes with each Dockerfile's actual nginx image.

Requires a local Docker daemon. Uses temporary HTML fixtures and loopback-only ports;
no Portal API, SignaCore session or deployed service is contacted.
"""
import contextlib
import http.client
import pathlib
import re
import subprocess
import tempfile
import time
import unittest
import uuid

ROOT = pathlib.Path(__file__).resolve().parents[2]
CONSOLE = b"<!doctype html><title>Console fixture</title>"
MAIN = b"<!doctype html><title>Staff app fixture</title>"
ASSET = b"console.log('asset fixture');"
API = b"synthetic api fixture"
ALLOWED_ORIGIN = {"X-Forwarded-For": "192.168.50.10"}


def docker(*args):
    result = subprocess.run(["docker", *args], capture_output=True, text=True, timeout=120)
    if result.returncode:
        raise RuntimeError(f"docker {args[0]} failed: {result.stdout}{result.stderr}")
    return result.stdout.strip()


def request(port, path, method="GET", headers=None):
    connection = http.client.HTTPConnection("127.0.0.1", port, timeout=2)
    try:
        connection.request(method, path, headers=headers or {})
        response = connection.getresponse()
        return response.status, response.headers, response.read()
    finally:
        connection.close()


@contextlib.contextmanager
def serve(portal, source, configured=False):
    project = ROOT / f"src/{portal}_portal"
    images = re.findall(r"^FROM (nginx:\S+)", (project / "frontend/Dockerfile").read_text(), re.M)
    if len(images) != 1:
        raise AssertionError(f"Expected one nginx runtime image in {project}/frontend/Dockerfile")
    name = "ruoyu-console-test-" + uuid.uuid4().hex
    with tempfile.TemporaryDirectory(prefix="ruoyu-console-nginx-") as directory:
        fixture = pathlib.Path(directory)
        fixture.chmod(0o755)
        (fixture / "console").mkdir()
        (fixture / "assets").mkdir()
        (fixture / "index.html").write_bytes(MAIN)
        (fixture / "console/index.html").write_bytes(CONSOLE)
        (fixture / "assets/probe.js").write_bytes(ASSET)
        config = (project / source / "nginx.conf").read_text()
        if configured:
            marker = "# Configure permitted client CIDRs here with value 1; no implicit private access."
            if config.count(marker) != 1:
                raise AssertionError("Missing console network configuration point")
            config = config.replace(marker, marker + "\n        192.168.0.0/16 1;\n        fd12:3456::/48 1;")
        # Keep routing/guards unchanged; replace every upstream with this container's fixture.
        # Tests must never contact the LAN endpoints in the deployed configurations.
        config = re.sub(r"(?m)^(\s*server )[^\s;]+:\d+;", r"\g<1>127.0.0.1:18081;", config)
        config = re.sub(r"proxy_pass http://[^\s/;]+:\d+/;", "proxy_pass http://127.0.0.1:18081/;", config)
        end = config.rfind("}")
        config = config[:end] + '\n    server { listen 18081; location / { return 200 "synthetic api fixture"; } }\n' + config[end:]
        config_file = fixture / "nginx.conf"
        config_file.write_text(config)
        for path in fixture.rglob("*"):
            path.chmod(0o755 if path.is_dir() else 0o644)
        try:
            docker("run", "--rm", "--mount", f"type=bind,src={config_file},dst=/etc/nginx/nginx.conf,readonly",
                   images[0], "nginx", "-t")
            docker("run", "--detach", "--rm", "--name", name,
                   "--publish", "127.0.0.1::80",
                   "--add-host", f"ruoyu-{portal}-api:127.0.0.1",
                   "--mount", f"type=bind,src={config_file},dst=/etc/nginx/nginx.conf,readonly",
                   "--mount", f"type=bind,src={fixture},dst=/usr/share/nginx/html,readonly",
                   images[0])
            docker("exec", name, "nginx", "-t")
            version = docker("exec", name, "sh", "-c", "nginx -v 2>&1")
            expected = images[0].split(":", 1)[1].split("-", 1)[0]
            if version != f"nginx version: nginx/{expected}":
                raise AssertionError(f"{images[0]} reported {version}")
            port = int(docker("port", name, "80/tcp").rsplit(":", 1)[1])
            deadline = time.monotonic() + 10
            while True:
                try:
                    if request(port, "/")[0] == 200:
                        break
                except (OSError, http.client.HTTPException):
                    pass
                if time.monotonic() >= deadline:
                    raise AssertionError("nginx did not become ready: " + docker("logs", name))
                time.sleep(0.1)
            yield port, fixture, name
        finally:
            # Only this test's uniquely named container is removed, even after assertion failure.
            subprocess.run(["docker", "rm", "--force", name], capture_output=True, timeout=30)


class ConsoleNginxRuntime(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        docker("info", "--format", "{{.ServerVersion}}")

    def assert_console_headers(self, headers):
        self.assertEqual(headers.get_content_type(), "text/html")
        self.assertIn("no-store", ",".join(headers.get_all("Cache-Control", [])))
        self.assertEqual(headers.get("X-Frame-Options"), "DENY")
        self.assertEqual(headers.get("X-Content-Type-Options"), "nosniff")
        self.assertEqual(headers.get("Referrer-Policy"), "no-referrer")

    def check_routes(self, portal, source):
        with serve(portal, source, configured=True) as (port, fixture, name):
            prefix = "" if portal == "user" else f"/{portal}"
            console = prefix + "/console/"
            for path in (console, console + "?probe=1"):
                with self.subTest(path=path):
                    status, headers, body = request(port, path, headers=ALLOWED_ORIGIN)
                    self.assertEqual(status, 200)
                    self.assertEqual(body, CONSOLE)
                    self.assert_console_headers(headers)
            status, headers, body = request(port, console, "HEAD", ALLOWED_ORIGIN)
            self.assertEqual(status, 200)
            self.assertEqual(body, b"")
            self.assert_console_headers(headers)

            redirects = [(console.rstrip("/") + "?probe=1", console + "?probe=1")]
            if portal != "user":
                redirects.append((console + "index.html", console))
            for path, destination in redirects:
                with self.subTest(redirect=path):
                    status, headers, _ = request(port, path, headers=ALLOWED_ORIGIN)
                    self.assertEqual(status, 301)
                    self.assertTrue(headers.get("Location").endswith(destination))
                    self.assertEqual(request(port, destination, headers=ALLOWED_ORIGIN)[2], CONSOLE)

            for path, expected in (("/", MAIN), (prefix + "/", MAIN),
                                   (prefix + "/assets/probe.js", ASSET), (prefix + "/api/probe", API)):
                with self.subTest(staff_route=path):
                    status, _, body = request(port, path)
                    self.assertEqual(status, 200)
                    self.assertEqual(body, expected)

            for origin in ("192.168.50.10", "192.168.50.10, 172.17.0.1, 127.0.0.1", "fd12:3456::42"):
                for path in (console, prefix + "/api/console/auth/start", prefix + "/api/console/probe"):
                    self.assertEqual(200, request(port, path, headers={"X-Forwarded-For": origin})[0], (path, origin))

            for origin in (None, "203.0.113.8", "192.168.50.10, 203.0.113.8, 172.17.0.1", "invalid"):
                for path in (console, prefix + "/api/console/auth/start", prefix + "/api/console/probe"):
                    headers = {} if origin is None else {"X-Forwarded-For": origin}
                    status, response, _ = request(port, path, headers=headers)
                    self.assertEqual(403, status, (path, origin))
                    self.assertIn("no-store", response.get("Cache-Control", ""))

            for auth_path in ("/api/console/auth/callback", "/api/CONSOLE/auth/callback"):
                request(port, prefix + auth_path + "?code=private-code-canary&state=private-state-canary", headers=ALLOWED_ORIGIN)
            logs = docker("logs", name)
            self.assertNotIn("private-code-canary", logs)
            self.assertNotIn("private-state-canary", logs)

            # A broken console build must not silently serve the staff application's index.
            if portal != "user":
                (fixture / "console/index.html").unlink()
                status, headers, body = request(port, console, headers=ALLOWED_ORIGIN)
                self.assertEqual(status, 404)
                self.assertNotEqual(body, MAIN)
                self.assert_console_headers(headers)

    def test_retired_portal_paths_are_gone(self):
        for source in ("conf", "frontend"):
            with self.subTest(source=source), serve("user", source) as (port, _, name):
                for path in ("/assistant", "/assistant/", "/assistant/api/console/auth/callback"):
                    self.assertEqual(410, request(port, path + "?code=retired-code-canary")[0], (source, path))
                self.assertNotIn("retired-code-canary", docker("logs", name))

    def test_all_configs_deny_every_console_entry_without_configuration(self):
        for portal in ("user", "teacher"):
            for source in ("frontend", "conf"):
                with self.subTest(portal=portal, source=source), serve(portal, source) as (port, _, name):
                    for prefix in ("", "/teacher"):
                        for path in ("/console", "/console/", "/console/index.html", "/CONSOLE/", "/%63onsole/",
                                     "/api/console", "/api/console/probe", "/API/CONSOLE/auth/start",
                                     "/api/console/auth/callback?code=private-code-canary&state=private-state-canary"):
                            status, headers, _ = request(port, prefix + path, headers=ALLOWED_ORIGIN)
                            self.assertEqual(403, status, prefix + path)
                            self.assertIn("no-store", headers.get("Cache-Control", ""))
                            self.assertIsNone(headers.get("Location"))
                    self.assertEqual(MAIN, request(port, "/")[2])
                    # Even a server-level rejection before location selection must redact callback arguments.
                    logs = docker("logs", name)
                    self.assertNotIn("private-code-canary", logs)
                    self.assertNotIn("private-state-canary", logs)

    def test_user_image_config(self):
        self.check_routes("user", "frontend")

    def test_user_deployed_config(self):
        self.check_routes("user", "conf")

    def test_teacher_image_config(self):
        self.check_routes("teacher", "frontend")

    def test_teacher_deployed_config(self):
        self.check_routes("teacher", "conf")

if __name__ == "__main__":
    unittest.main()
