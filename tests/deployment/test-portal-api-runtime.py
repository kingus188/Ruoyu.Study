"""Check the default runtime used by both portal API builds."""
from pathlib import Path
import re
import unittest

ROOT = Path(__file__).resolve().parents[2]


class PortalApiRuntime(unittest.TestCase):
    def test_shared_runtime_pin(self):
        pins = {}
        for portal, project in (("user", "WebApi"), ("teacher", "TeacherWebApi")):
            path = ROOT / f"src/{portal}_portal/backend/{project}/Dockerfile"
            text = path.read_text(encoding="utf-8")
            defaults = re.findall(r"^ARG ASPNET_IMAGE=(\S+)$", text, re.MULTILINE)
            self.assertEqual(len(defaults), 1, portal)
            pin = re.fullmatch(r"mcr\.microsoft\.com/dotnet/aspnet:(\d+\.\d+\.\d+)-noble@sha256:[0-9a-f]{64}",
                               defaults[0])
            self.assertIsNotNone(pin, portal)
            self.assertGreaterEqual(tuple(map(int, pin[1].split("."))), (10, 0, 16), portal)
            self.assertEqual(re.findall(r"^FROM (\S+)", text, re.MULTILINE)[-1], "${ASPNET_IMAGE}")
            pins[portal] = defaults[0]
        self.assertEqual(pins["user"], pins["teacher"])


if __name__ == "__main__":
    unittest.main()
