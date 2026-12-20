#!/usr/bin/env python3
"""The administration consoles' nginx routes (ADR-0030) in both the image and the deployed configs.

Deployment mounts src/<portal>/conf/nginx.conf over the image's frontend/nginx.conf, so both must
carry the console locations.
"""
import pathlib
import re
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]


def block(text, header):
    start = text.index(header)
    depth, index = 0, text.index("{", start)
    for position in range(index, len(text)):
        depth += {"{": 1, "}": -1}.get(text[position], 0)
        if depth == 0:
            return text[start:position + 1]
    raise AssertionError("unterminated " + header)


class ConsoleNginx(unittest.TestCase):
    def read(self, relative):
        return (ROOT / relative).read_text(encoding="utf-8")

    def test_portals_share_a_pinned_nginx_runtime(self):
        runtimes = []
        for portal in ("user", "teacher"):
            text = self.read(f"src/{portal}_portal/frontend/Dockerfile")
            runtime = re.findall(r"^FROM (\S+)", text, re.M)[-1]
            match = re.fullmatch(r"nginx:(\d+\.\d+\.\d+)-alpine\d+\.\d+@sha256:[0-9a-f]{64}", runtime)
            self.assertIsNotNone(match, runtime)
            self.assertGreaterEqual(tuple(map(int, match[1].split("."))), (1, 31, 10), portal)
            runtimes.append(runtime)
        self.assertEqual(*runtimes)

    def test_staff_web_configs_forward_console_routes_unstripped(self):
        for portal in ["teacher"]:
            for relative in [f"src/{portal}_portal/frontend/nginx.conf", f"src/{portal}_portal/conf/nginx.conf"]:
                text = self.read(relative)
                api = block(text, f"location ^~ /{portal}/api/console/ {{")
                auth = block(text, f"location ^~ /{portal}/api/console/auth/ {{")
                for location in (api, auth):
                    # No URI part: the API sees /<portal>/api/console/..., matching the redirect URI path.
                    self.assertIn("proxy_pass http://api_backend;", location, relative)
                    self.assertIn("X-Forwarded-Proto $console_forwarded_proto", location, relative)
                self.assertIn("console_auth", auth, relative)
                self.assertLess(text.index(f"location ^~ /{portal}/api/console/"), text.index(f"location /{portal}/api/ {{"), relative)
                page = block(text, f"location = /{portal}/console/ {{")
                self.assertIn('X-Frame-Options "DENY"', page, relative)
                self.assertIn("no-store", page, relative)

    def test_deployed_staff_configs_differ_from_the_image_only_in_their_upstream(self):
        for portal in ["teacher"]:
            image = self.read(f"src/{portal}_portal/frontend/nginx.conf").splitlines()
            deployed = self.read(f"src/{portal}_portal/conf/nginx.conf").splitlines()
            differences = [(a, b) for a, b in zip(image, deployed) if a != b]
            self.assertEqual(len(image), len(deployed), portal)
            self.assertEqual(1, len(differences), differences)
            self.assertIn("server ", differences[0][0])

    def test_user_web_configs_carry_the_console(self):
        for relative in ["src/user_portal/frontend/nginx.conf", "src/user_portal/conf/nginx.conf"]:
            text = self.read(relative)
            self.assertIn("console_auth", block(text, "location ^~ /api/console/auth/ {"), relative)
            self.assertIn('X-Frame-Options "DENY"', block(text, "location /console/ {"), relative)
            self.assertIn("X-Forwarded-Proto $console_forwarded_proto", block(text, "location /api/ {"), relative)
        deployed = self.read("src/user_portal/conf/nginx.conf")
        for portal in ["teacher"]:
            self.assertIn("console_auth", block(deployed, f"location ^~ /{portal}/api/console/auth/ {{"))
            self.assertIn("X-Forwarded-Proto $console_forwarded_proto", block(deployed, f"location /{portal}/ {{"))

    def test_all_shipped_configs_default_to_no_console_client_networks(self):
        for portal in ("user", "teacher"):
            for source in ("frontend", "conf"):
                relative = f"src/{portal}_portal/{source}/nginx.conf"
                text = self.read(relative)
                with self.subTest(config=relative):
                    clients = block(text, "geo $console_client_allowed {")
                    self.assertIn("default 0;", clients)
                    self.assertIn("proxy_recursive;", clients)
                    self.assertNotRegex(clients, r"(?m)^\s*\S+/\d+\s+1;")
                    self.assertIn("if ($console_network_denied) { return 403; }", text)
                    self.assertIn("~*^/(?:teacher/)?(?:api/console|console)(?:/|$)", text)
                    self.assertIn("Cache-Control $console_denied_cache_control always", text)
                    self.assertIn("console_auth if=$console_request", text)


if __name__ == "__main__":
    unittest.main()
