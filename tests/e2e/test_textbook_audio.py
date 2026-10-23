"""Standard-library safety checks; these do not claim real deployment acceptance."""
import hashlib
import json
import os
from pathlib import Path
import subprocess
import tempfile
import unittest
from tests.e2e.lib.textbook_audio import InputError, load_fixture, safe_result
from tests.e2e.lib.textbook_faults import OwnedStorage, serve


class TextbookAudioInputs(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name).resolve()
        media = self.root / "tone.mp3"
        media.write_bytes(b"synthetic-input-not-a-decoding-assertion")
        self.fixture = {"version": 2, "owner": "owned-audio-test", "origins": {
            name: "https://" + name + ".example.test:34443" for name in ("identity", "doctheca", "user")},
            "admin": {"username": "synthetic-admin", "password": "private-admin-value"},
            "learner": {"username": "synthetic-learner", "password": "private-learner-value"},
            "studentIds": ["11111111-1111-4111-8111-111111111111", "22222222-2222-4222-8222-222222222222"],
            "documentFileId": "33333333-3333-4333-8333-333333333333", "parseId": "44444444-4444-4444-8444-444444444444",
            "mp3File": str(media), "mp3Sha256": hashlib.sha256(media.read_bytes()).hexdigest(),
            "components": {name: {"commit": "a" * 40, "image": "sha256:" + "b" * 64}
                           for name in ("study", "signacore", "doctheca")}}
        self.path = self.root / "fixture.json"

    def write(self, raw=None):
        self.path.write_text(raw if raw is not None else json.dumps(self.fixture))
        self.path.chmod(0o600)

    def rejected(self, expected):
        self.write()
        with self.assertRaises(InputError) as error:
            load_fixture(str(self.path))
        self.assertEqual(expected, str(error.exception))
        self.assertNotIn("private-", str(error.exception))

    def test_valid_private_exact_fixture(self):
        self.write()
        self.assertEqual(self.fixture, load_fixture(str(self.path)))

    def test_secrets_never_enter_safe_result(self):
        result = safe_result(self.fixture, {"actual_decode": True, "actual_expiry": False}, browser="Chromium")
        rendered = json.dumps(result)
        for private in ["private-admin", "private-learner", self.fixture["mp3File"], "synthetic-admin"]:
            self.assertNotIn(private, rendered)
        self.assertFalse(result["passed"])
        self.assertEqual([], result["physicalDevices"])
        self.assertFalse(result["sharedEnvironmentDeployment"])

    def test_lexarbor_version_1_refused(self):
        self.fixture["version"] = 1
        self.rejected("unsupported_version")
        self.fixture["version"] = True
        self.rejected("unsupported_version")

    def test_removed_media_origin_refused(self):
        self.fixture["origins"]["media"] = "https://media.example.test:34443"
        self.rejected("invalid_shape")

    def test_distinct_origins_required(self):
        self.fixture["origins"]["doctheca"] = self.fixture["origins"]["user"]
        self.rejected("origins_must_differ")

    def test_canonical_document_and_parse_ids(self):
        for key, code in (("documentFileId", "invalid_document"), ("parseId", "invalid_parse")):
            for value in ("33333333-3333-4333-8333-33333333333", "33333333-3333-4333-8333-33333333333A",
                          "00000000-0000-0000-0000-000000000000", 7):
                with self.subTest(key=key, value=value):
                    original = self.fixture[key]
                    self.fixture[key] = value
                    self.rejected(code)
                    self.fixture[key] = original

    def test_duplicate_json_key(self):
        self.write('{"version":2,"version":2}')
        with self.assertRaisesRegex(InputError, "duplicate_key"):
            load_fixture(str(self.path))

    def test_world_readable_credentials_refused(self):
        self.write()
        self.path.chmod(0o644)
        with self.assertRaisesRegex(InputError, "private_file_permissions"):
            load_fixture(str(self.path))

    def test_symlink_input_refused(self):
        self.write()
        link = self.root / "link.json"
        link.symlink_to(self.path)
        with self.assertRaisesRegex(InputError, "unsafe_file"):
            load_fixture(str(link))

    def test_unsafe_origin_shapes(self):
        for origin in ["http://user.test", "https://a:b@user.test", "https://user.test/path", "https://user.test?secret=x", "https://user.test#x", "https://user.test:bad"]:
            with self.subTest(origin=origin):
                self.fixture["origins"]["user"] = origin
                self.rejected("invalid_origin")

    def test_unknown_switch_cannot_enable_tls_bypass(self):
        self.fixture["ignoreHTTPSErrors"] = True
        self.rejected("invalid_shape")

    def test_mutable_image_refused(self):
        self.fixture["components"]["doctheca"]["image"] = "ghcr.io/philfanzhou/doctheca:latest"
        self.rejected("immutable_image_required")

    def test_media_hash_is_checked_before_browser(self):
        Path(self.fixture["mp3File"]).write_bytes(b"changed")
        self.rejected("media_digest_mismatch")

    def test_distinct_students_required(self):
        self.fixture["studentIds"][1] = self.fixture["studentIds"][0]
        self.rejected("two_students_required")

    def test_result_rejects_missing_or_inferred_success(self):
        for cases in ({}, {"actual_decode": "passed"}, {"signed_url?secret=1": True}):
            with self.subTest(cases=cases), self.assertRaises(InputError):
                safe_result(self.fixture, cases, browser="Chromium")


class TextbookOwnedFaults(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name).resolve()
        self.calls = []
        self.resources = {"owner": "owned-audio-test", "networkId": "a" * 64,
                          **{name: {"id": digit * 64, "image": "sha256:" + digit * 64}
                             for name, digit in [("proxy", "1"), ("storage", "2"), ("emptyStorage", "3")]}}
        for name in ("normalConfig", "missingConfig"):
            file = self.root / (name + ".conf")
            file.write_text("# explicit owned proxy configuration\n")
            file.chmod(0o600)
            self.resources[name] = str(file)
        self.mismatch = None
        self.running = True

    def command(self, arguments):
        self.calls.append(arguments)
        if arguments[1] == "inspect":
            identity = arguments[2]
            result = {"Id": identity, "Name": "/owned-storage-" + identity[0], "Image": "sha256:" + identity,
                      "Config": {"Labels": {"ruoyu.textbook.owner": self.resources["owner"]}},
                      "NetworkSettings": {"Networks": {"owned": {"NetworkID": self.resources["networkId"]}}},
                      "State": {"Running": self.running}}
            if identity == self.mismatch:
                result["Config"]["Labels"]["ruoyu.textbook.owner"] = "other-owner"
            return json.dumps([result])
        if any(argument.startswith("wget ") for argument in arguments):
            return "403\n"
        return ""

    def storage(self):
        return OwnedStorage(self.resources, ["docker"], self.command)

    def test_identity_mismatch_stops_before_first_mutation(self):
        self.mismatch = self.resources["emptyStorage"]["id"]
        with self.assertRaisesRegex(InputError, "owned_storage_identity_mismatch"):
            self.storage().apply("storage-outage")
        self.assertTrue(self.calls)
        self.assertTrue(all(call[1] == "inspect" for call in self.calls))

    def test_outage_stops_only_exact_owned_storage(self):
        self.storage().apply("storage-outage")
        self.assertEqual(["docker", "stop", "--time", "5", self.resources["storage"]["id"]], self.calls[-1])
        self.assertEqual(4, len(self.calls))

    def test_missing_object_routes_to_second_real_store_without_delete(self):
        self.storage().apply("selected-object-missing")
        self.assertEqual(self.resources["missingConfig"], next(call for call in self.calls if call[1] == "cp")[2])
        self.assertFalse(any("delete" in part.lower() or part in {"rm", "prune"} for call in self.calls for part in call))
        self.assertEqual(["nginx", "-t"], self.calls[-2][-2:])
        self.assertEqual(["nginx", "-s", "reload"], self.calls[-1][-3:])

    def test_restore_starts_only_same_storage_and_restores_proxy(self):
        self.running = False
        self.storage().apply("restore")
        self.assertIn(["docker", "start", self.resources["storage"]["id"]], self.calls)
        self.assertEqual(self.resources["normalConfig"], next(call for call in self.calls if call[1] == "cp")[2])

    def test_restore_reads_busybox_status_without_error_sentence(self):
        # Actual BusyBox wget includes HTTP/ in its final error sentence too.
        # Execute the helper's shell parser against both observed lines.
        wget = self.root / "wget"
        wget.write_text("#!/bin/sh\nprintf '%s\\n' '  HTTP/1.1 403 Forbidden' 'wget: server returned error: HTTP/1.1 403 Forbidden' >&2\nexit 1\n")
        wget.chmod(0o700)

        def command(arguments):
            if any(argument.startswith("wget ") for argument in arguments):
                return subprocess.run(arguments[-5:], capture_output=True, text=True, check=True,
                    env={**os.environ, "PATH": str(self.root) + os.pathsep + os.environ.get("PATH", "")}).stdout
            return self.command(arguments)

        OwnedStorage(self.resources, ["docker"], command).apply("restore")

    def test_unknown_fault_is_read_only(self):
        with self.assertRaisesRegex(InputError, "unsupported_storage_fault"):
            self.storage().apply("purge-published-objects")
        self.assertEqual([], self.calls)

    def test_server_restores_on_timeout(self):
        self.root.chmod(0o700)
        with self.assertRaisesRegex(InputError, "owned_fault_deadline"):
            serve(self.storage(), str(self.root), deadline_seconds=0)
        self.assertEqual(self.resources["normalConfig"], next(call for call in self.calls if call[1] == "cp")[2])


if __name__ == "__main__":
    unittest.main()
