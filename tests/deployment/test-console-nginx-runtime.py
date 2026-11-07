#!/usr/bin/env python3
"""Serve the shipped staff console routes with each Dockerfile's actual nginx image.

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


def docker(*args):
    result = subprocess.run(["docker", *args], capture_output=True, text=True, timeout=120)
    if result.returncode:
        raise RuntimeError(f"docker {args[0]} failed: {result.stdout}{result.stderr}")
    return result.stdout.strip()


def request(port, path, method="GET"):
    connection = http.client.HTTPConnection("127.0.0.1", port, timeout=2)
    try:
        connection.request(method, path)
        response = connection.getresponse()
        return response.status, response.headers, response.read()
    finally:
        connection.close()


@contextlib.contextmanager
def serve(portal, source):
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
        for path in fixture.rglob("*"):
            path.chmod(0o755 if path.is_dir() else 0o644)
        try:
            docker("run", "--detach", "--rm", "--name", name,
                   "--publish", "127.0.0.1::80",
                   "--add-host", f"ruoyu-{portal}-api:127.0.0.1",
                   "--mount", f"type=bind,src={project / source / 'nginx.conf'},dst=/etc/nginx/nginx.conf,readonly",
                   "--mount", f"type=bind,src={fixture},dst=/usr/share/nginx/html,readonly",
                   images[0])
            docker("exec", name, "nginx", "-t")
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
            yield port, fixture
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
        with serve(portal, source) as (port, fixture):
            console = f"/{portal}/console/"
            for path in (console, console + "?probe=1"):
                with self.subTest(path=path):
                    status, headers, body = request(port, path)
                    self.assertEqual(status, 200)
                    self.assertEqual(body, CONSOLE)
                    self.assert_console_headers(headers)
            status, headers, body = request(port, console, "HEAD")
            self.assertEqual(status, 200)
            self.assertEqual(body, b"")
            self.assert_console_headers(headers)

            for path, destination in ((console.rstrip("/") + "?probe=1", console + "?probe=1"),
                                      (console + "index.html", console)):
                with self.subTest(redirect=path):
                    status, headers, _ = request(port, path)
                    self.assertEqual(status, 301)
                    self.assertEqual(headers.get("Location"), destination)
                    self.assertEqual(request(port, destination)[2], CONSOLE)

            for path, expected in (("/", MAIN), (f"/{portal}/", MAIN),
                                   (f"/{portal}/assets/probe.js", ASSET)):
                with self.subTest(staff_route=path):
                    status, _, body = request(port, path)
                    self.assertEqual(status, 200)
                    self.assertEqual(body, expected)

            # A broken console build must not silently serve the staff application's index.
            (fixture / "console/index.html").unlink()
            status, headers, body = request(port, console)
            self.assertEqual(status, 404)
            self.assertNotEqual(body, MAIN)
            self.assert_console_headers(headers)

    def test_teacher_image_config(self):
        self.check_routes("teacher", "frontend")

    def test_teacher_deployed_config(self):
        self.check_routes("teacher", "conf")

    def test_assistant_image_config(self):
        self.check_routes("assistant", "frontend")

    def test_assistant_deployed_config(self):
        self.check_routes("assistant", "conf")


if __name__ == "__main__":
    unittest.main()
