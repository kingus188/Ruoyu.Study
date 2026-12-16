#!/usr/bin/env python3
"""Offline regressions for the Portal RC identity and publication boundaries."""
import importlib.util
import io
import json
import os
from pathlib import Path
import subprocess
import tarfile
import tempfile
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location("portal_rc", ROOT / "script/portal-rc/portal_rc.py")
rc = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(rc)
SOURCE = "39590946bf41d4d39cab9a60b47454db9bdd6ae7"
ENV = {
    "RELEASE_TAG": "v0.1.0-rc.1", "SOURCE_SHA": SOURCE,
    "GITHUB_REPOSITORY": rc.REPOSITORY, "GITHUB_SERVER_URL": "https://github.com",
    "GITHUB_RUN_ATTEMPT": "1", "GITHUB_RUN_ID": "123", "AUTOMATION_SHA": "a" * 40,
    "GITHUB_ACTOR": "release-test",
}
PRIVATE = {"visibility": "private", "repository": {"full_name": rc.REPOSITORY}}


class Api:
    token = "synthetic-test-token"

    def __init__(self, package=None, versions=None, source=SOURCE, annotated=False):
        self.package, self.versions, self.source, self.annotated = package, versions or {}, source, annotated

    def get(self, path, missing=False):
        if path == f"/repos/{rc.REPOSITORY}":
            return {"private": True}
        if "/git/ref/tags/" in path:
            return {"ref": "refs/tags/" + ENV["RELEASE_TAG"], "object": {
                "type": "tag" if self.annotated else "commit", "sha": "b" * 40 if self.annotated else self.source}}
        if "/git/tags/" in path:
            return {"object": {"type": "commit", "sha": self.source}}
        if "/versions?" in path:
            return self.versions.get(int(path.rsplit("=", 1)[1]), [])
        return self.package


class PortalRcBoundary(unittest.TestCase):
    def setUp(self):
        self.environment = patch.dict(os.environ, ENV)
        self.environment.start()
        self.addCleanup(self.environment.stop)
        self.release = rc.identity()

    def test_invalid_identity_and_reruns_are_rejected(self):
        for key, value in (("RELEASE_TAG", "latest"), ("RELEASE_TAG", "v1.2.3"),
                           ("RELEASE_TAG", "v01.2.3-rc.1"), ("RELEASE_TAG", "v1.2.3-rc.1\n"),
                           ("RELEASE_TAG", "v1.2.3-rc.1;echo bad"), ("SOURCE_SHA", "master"),
                           ("SOURCE_SHA", SOURCE.upper()), ("GITHUB_RUN_ATTEMPT", "2"),
                           ("GITHUB_REPOSITORY", "other/project")):
            with self.subTest(key=key, value=value), patch.dict(os.environ, {key: value}):
                with self.assertRaises(ValueError):
                    rc.identity()

    def test_annotated_tag_must_resolve_to_product_source_not_automation(self):
        rc.verify_source(Api(annotated=True), self.release)
        with self.assertRaisesRegex(ValueError, "does not resolve"):
            rc.verify_source(Api(source=ENV["AUTOMATION_SHA"], annotated=True), self.release)

    def test_public_repository_cannot_publish(self):
        with patch.object(Api, "get", return_value={"private": False}):
            with self.assertRaisesRegex(ValueError, "private repository"):
                rc.preflight(Api(), self.release)

    def test_existing_packages_must_be_private_and_linked(self):
        for package in ({**PRIVATE, "visibility": "public"},
                        {**PRIVATE, "repository": {"full_name": "other/project"}},
                        {"visibility": "private"}):
            with self.subTest(package=package), self.assertRaises(ValueError):
                rc.preflight(Api(package=package), self.release)

    def test_collision_on_later_page_burns_the_whole_candidate(self):
        version = lambda tags: {"metadata": {"container": {"tags": tags}}}
        api = Api(package=PRIVATE, versions={1: [version([])] * 100, 2: [version([ENV["RELEASE_TAG"]])]})
        with self.assertRaisesRegex(ValueError, "already exists"):
            rc.preflight(api, self.release)

    def archive(self, path, reference, extra_tag=None, extra_image=False):
        image = {"Config": "config.json", "RepoTags": [reference], "Layers": ["layer.tar"]}
        if extra_tag and not extra_image:
            image["RepoTags"].append(extra_tag)
        manifest = [image]
        if extra_image:
            manifest.append({**image, "RepoTags": [extra_tag]})
        with tarfile.open(path, "w") as archive:
            for name, content in (("manifest.json", json.dumps(manifest).encode()),
                                  ("config.json", b"{}"), ("layer.tar", b"layer fixture")):
                member = tarfile.TarInfo(name)
                member.size = len(content)
                archive.addfile(member, io.BytesIO(content))

    def candidate(self, directory):
        images = {}
        for component, dockerfile in rc.DOCKERFILES.items():
            archive = directory / f"{component}.tar"
            self.archive(archive, rc.image_ref(component, self.release))
            images[component] = {"image": rc.image_ref(component, self.release), "image_id": "sha256:" + "c" * 64,
                                 "archive_sha256": rc.checksum(archive), "dockerfile": dockerfile}
        candidate = {**self.release, "images": images}
        rc.save_json(directory / "candidate.json", candidate)
        return candidate

    def test_corrupted_archive_stops_before_docker_or_publication(self):
        with tempfile.TemporaryDirectory() as temp, patch.object(rc, "command") as command:
            directory = Path(temp)
            self.candidate(directory)
            (directory / "teacher-web.tar").write_bytes(b"changed")
            with self.assertRaisesRegex(ValueError, "checksum mismatch"):
                rc.publish(Api(), self.release, directory, directory / "evidence")
            command.assert_not_called()

    def test_foreign_destination_and_source_are_rejected(self):
        with tempfile.TemporaryDirectory() as temp:
            directory = Path(temp)
            for field in ("destination", "source", "missing-image"):
                candidate = self.candidate(directory)
                if field == "destination":
                    candidate["images"]["user-api"]["image"] = "ghcr.io/other/image:latest"
                elif field == "source":
                    candidate["source_sha"] = ENV["AUTOMATION_SHA"]
                else:
                    del candidate["images"]["teacher-web"]
                rc.save_json(directory / "candidate.json", candidate)
                with self.subTest(field=field), self.assertRaises(ValueError):
                    rc.load_candidate(self.release, directory)

    def test_later_archive_cannot_smuggle_an_earlier_image_tag(self):
        for extra_image in (False, True):
            with self.subTest(extra_image=extra_image), tempfile.TemporaryDirectory() as temp:
                directory = Path(temp)
                candidate = self.candidate(directory)
                archive = directory / "teacher-web.tar"
                self.archive(archive, rc.image_ref("teacher-web", self.release),
                             rc.image_ref("user-api", self.release), extra_image=extra_image)
                candidate["images"]["teacher-web"]["archive_sha256"] = rc.checksum(archive)
                rc.save_json(directory / "candidate.json", candidate)
                with patch.object(rc, "command") as command, self.assertRaisesRegex(ValueError, "Archive"):
                    rc.publish(Api(), self.release, directory, directory / "evidence")
                command.assert_not_called()

    def test_archive_link_and_duplicate_metadata_are_rejected(self):
        for kind in ("link", "duplicate", "traversal"):
            with self.subTest(kind=kind), tempfile.TemporaryDirectory() as temp:
                path = Path(temp) / "image.tar"
                reference = rc.image_ref("user-api", self.release)
                self.archive(path, reference)
                with tarfile.open(path, "a") as archive:
                    member = tarfile.TarInfo("../escape" if kind == "traversal" else "manifest.json")
                    if kind == "link":
                        member.type = tarfile.SYMTYPE
                        member.linkname = "/tmp/outside"
                    archive.addfile(member)
                with self.assertRaises(ValueError):
                    rc.validate_archive(path, reference)

    def test_loaded_identity_is_rechecked_after_all_loads_and_before_push(self):
        for mutate_on in ("last-load", "login"):
            with self.subTest(mutate_on=mutate_on), tempfile.TemporaryDirectory() as temp:
                directory = Path(temp)
                self.candidate(directory)
                calls = []
                changed = False

                def command(*args, **kwargs):
                    nonlocal changed
                    calls.append(args)
                    if (mutate_on == "last-load" and args[:3] == ("docker", "image", "load")
                            and args[-1].endswith("teacher-web.tar")) or (mutate_on == "login" and args[:2] == ("docker", "login")):
                        changed = True
                    if args[:3] == ("docker", "image", "inspect"):
                        altered = changed and args[3] == rc.image_ref("user-api", self.release)
                        return json.dumps([{"Id": "sha256:" + ("e" if altered else "c") * 64,
                                            "Os": "linux", "Architecture": "amd64", "Config": {"Labels": {
                                                "org.opencontainers.image.source": f"https://github.com/{rc.REPOSITORY}",
                                                "org.opencontainers.image.revision": SOURCE,
                                                "org.opencontainers.image.version": ENV["RELEASE_TAG"]}}}])

                with patch.object(rc, "command", side_effect=command):
                    with self.assertRaisesRegex(ValueError, "Loaded image differs"):
                        rc.publish(Api(), self.release, directory, directory / "evidence")
                self.assertEqual(sum(args[:3] == ("docker", "image", "load") for args in calls), 4)
                self.assertFalse(any(args[:3] == ("docker", "image", "push") for args in calls))

    def test_partial_push_preserves_exact_digest_and_never_rebuilds(self):
        with tempfile.TemporaryDirectory() as temp:
            directory = Path(temp)
            self.candidate(directory)
            digest = "sha256:" + "d" * 64
            image = {"Id": "sha256:" + "c" * 64,
                     "RepoDigests": [f"{rc.REGISTRY}/ruoyu-study-user-api@{digest}"]}
            calls = []

            def command(*args, **kwargs):
                calls.append(args)
                if args[:3] == ("docker", "image", "push") and "user-web:" in args[3]:
                    raise subprocess.CalledProcessError(1, args)

            with patch.object(rc, "command", side_effect=command), patch.object(rc, "inspect_image", return_value=image):
                with self.assertRaises(subprocess.CalledProcessError):
                    rc.publish(Api(package=PRIVATE), self.release, directory, directory / "evidence")
            result = json.loads((directory / "evidence/release.json").read_text())
            self.assertEqual(result["status"], "incomplete")
            self.assertEqual([(record["service"], record["digest"]) for record in result["images"]], [("user-api", digest)])
            self.assertTrue(result["images"][0]["private_verified"])
            self.assertFalse(any("build" in args or "buildx" in args for args in calls))
            self.assertEqual(calls[-1], ("docker", "logout", "ghcr.io"))


if __name__ == "__main__":
    unittest.main()
