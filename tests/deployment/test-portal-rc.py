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
    "GITHUB_ACTOR": "release-test", "CANDIDATE_RUN_ID": "",
}
PRIVATE = {"id": 11, "visibility": "private", "repository": {"id": 7, "full_name": rc.REPOSITORY, "private": True}}


class Api:
    token = "synthetic-test-token"

    def __init__(self, package=None, versions=None, source=SOURCE, annotated=False):
        self.package, self.versions, self.source, self.annotated = package, versions or {}, source, annotated

    def get(self, path, missing=False):
        if path == f"/repos/{rc.REPOSITORY}":
            return {"id": 7, "full_name": rc.REPOSITORY, "private": True}
        if "/git/ref/tags/" in path:
            return {"ref": "refs/tags/" + ENV["RELEASE_TAG"], "object": {
                "type": "tag" if self.annotated else "commit", "sha": "b" * 40 if self.annotated else self.source}}
        if "/git/tags/" in path:
            return {"object": {"type": "commit", "sha": self.source}}
        if "/versions?" in path:
            return self.versions.get(int(path.rsplit("=", 1)[1]), [])
        return self.package


class ResumeApi(Api):
    def __init__(self):
        super().__init__()
        self.run = {"id": 123, "head_sha": ENV["AUTOMATION_SHA"], "run_attempt": 1,
                    "repository": {"full_name": rc.REPOSITORY, "private": True},
                    "path": ".github/workflows/portal-rc.yml", "event": "workflow_dispatch", "status": "completed"}
        self.jobs = [{"name": "build", "status": "completed", "conclusion": "success", "run_id": 123,
                      "head_sha": ENV["AUTOMATION_SHA"]}]
        self.digest = "sha256:" + "d" * 64
        self.published = {"user-api": self.digest}
        self.artifacts = [{"id": index, "name": f"portal-rc-{kind}-123", "digest": self.digest, "expired": False}
                          for index, kind in enumerate(("candidate", "evidence"), 1)]
        self.remote_id = "sha256:" + "c" * 64
        self.remote_labels = {}
        self.calls = []
        self.package_repository = PRIVATE["repository"]
        self.visibility = "private"

    def get(self, path, missing=False):
        if path.endswith("/actions/runs/123"):
            return self.run
        if "/attempts/1/jobs?" in path:
            return {"jobs": self.jobs}
        if "/artifacts?" in path:
            return {"artifacts": self.artifacts}
        if "/packages/container/ruoyu-study-" in path:
            component = path.split("/packages/container/ruoyu-study-", 1)[1].split("/", 1)[0]
            if "/versions?" in path:
                return ([{"name": self.published[component], "metadata": {"container": {"tags": [ENV["RELEASE_TAG"]]}}}]
                        if component in self.published else [])
            return ({**PRIVATE, "id": list(rc.DOCKERFILES).index(component) + 11,
                     "repository": self.package_repository, "visibility": self.visibility}
                    if component in self.published else None)
        return super().get(path, missing)

    def command(self, *args, **kwargs):
        self.calls.append(args)
        if args[:3] == ("docker", "image", "inspect"):
            reference = args[3]
            repository = reference.split("@", 1)[0] if "@" in reference else reference.rsplit(":", 1)[0]
            labels = {"org.opencontainers.image.source": f"https://github.com/{rc.REPOSITORY}",
                      "org.opencontainers.image.revision": SOURCE, "org.opencontainers.image.version": ENV["RELEASE_TAG"]}
            if "@" in reference:
                labels.update(self.remote_labels)
            return json.dumps([{"Id": self.remote_id if "@" in reference else "sha256:" + "c" * 64,
                                "Os": "linux", "Architecture": "amd64", "Config": {"Labels": labels},
                                "RepoDigests": [f"{repository}@{self.digest}"]}])
        if args[:3] == ("docker", "image", "push"):
            component = args[3].split("/ruoyu-study-", 1)[1].split(":", 1)[0]
            self.published[component] = self.digest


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

    def test_existing_packages_must_be_private_without_conflicting_association(self):
        for package in ({**PRIVATE, "visibility": "public"},
                        {**PRIVATE, "repository": {"full_name": "other/project"}}):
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
            if component.endswith("-web"):
                images[component]["frontend_build_id"] = "12345678-1234-4234-8234-123456789abc"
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
            self.assertFalse(result["images"][0]["private_verified"])
            self.assertTrue(result["images"][0]["visibility_verified"])
            self.assertFalse(any("build" in args or "buildx" in args for args in calls))
            self.assertEqual(calls[-1], ("docker", "logout", "ghcr.io"))

    def resume_fixture(self, directory):
        candidate = self.candidate(directory)
        api = ResumeApi()
        record = rc.publication_record("user-api", candidate["images"]["user-api"], self.release, api.digest)
        receipt = {**self.release, "status": "incomplete", "images": [record]}
        path = directory / "previous.json"
        rc.save_json(path, receipt)
        current = {**self.release, "run_id": "456", "workflow_sha": "f" * 40}
        return api, current, candidate, receipt, path

    def test_resume_uses_original_bytes_skips_existing_push_and_preserves_origins(self):
        with tempfile.TemporaryDirectory() as temp:
            directory = Path(temp)
            api, current, candidate, receipt, path = self.resume_fixture(directory)
            original = (directory / "candidate.json").read_bytes()
            with patch.object(rc, "command", side_effect=api.command), patch.dict(os.environ, {"GITHUB_STEP_SUMMARY": str(directory / "summary")}):
                rc.publish(api, current, directory, directory / "evidence", candidate_run_id="123", receipt=path)
            result = json.loads((directory / "evidence/release.json").read_text())
            self.assertEqual(result["status"], "uploaded")
            self.assertEqual((result["run_id"], result["workflow_sha"]), ("123", ENV["AUTOMATION_SHA"]))
            self.assertEqual((result["publication_run_id"], result["publication_workflow_sha"]), ("456", "f" * 40))
            self.assertEqual([(r["service"], r["digest"], r["private_verified"]) for r in result["images"]],
                             [(component, api.digest, False) for component in rc.DOCKERFILES])
            pushes = [args[3] for args in api.calls if args[:3] == ("docker", "image", "push")]
            self.assertEqual(pushes, [rc.image_ref(component, self.release) for component in rc.DOCKERFILES if component != "user-api"])
            self.assertIn(("docker", "image", "pull", "--platform", rc.PLATFORM, receipt["images"][0]["immutable_image"]), api.calls)
            self.assertFalse(any("build" in args or "buildx" in args or "tag" in args for args in api.calls))
            self.assertEqual((directory / "candidate.json").read_bytes(), original)

    def test_resume_rejects_foreign_runs_and_unsuccessful_original_builds(self):
        variants = [("run", "path", "other.yml"), ("run", "event", "pull_request"),
                    ("run", "status", "in_progress"), ("run", "run_attempt", 2), ("run", "id", 999),
                    ("run", "head_sha", "b" * 40), ("run", "repository", {"full_name": "other/repo", "private": True}),
                    ("run", "repository", {"full_name": rc.REPOSITORY, "private": False}),
                    ("job", "conclusion", "failure"), ("job", "status", "queued"),
                    ("job", "run_id", 999), ("job", "head_sha", "b" * 40), ("job", "name", "other")]
        for target, field, value in variants:
            with self.subTest(target=target, field=field), tempfile.TemporaryDirectory() as temp:
                directory = Path(temp)
                api, current, candidate, receipt, path = self.resume_fixture(directory)
                (api.run if target == "run" else api.jobs[0])[field] = value
                with patch.object(rc, "command") as command, self.assertRaises(ValueError):
                    rc.publish(api, current, directory, directory / "evidence", candidate_run_id="123", receipt=path)
                command.assert_not_called()

    def test_resume_rejects_changed_candidate_and_incomplete_receipt(self):
        variants = ("source", "tag", "workflow", "run", "tar", "receipt-source", "receipt-run", "receipt-workflow",
                    "receipt-config", "receipt-archive", "receipt-destination", "receipt-duplicate", "receipt-published")
        for variant in variants:
            with self.subTest(variant=variant), tempfile.TemporaryDirectory() as temp:
                directory = Path(temp)
                api, current, candidate, receipt, path = self.resume_fixture(directory)
                if variant in {"source", "tag", "workflow", "run"}:
                    candidate[{"source": "source_sha", "tag": "release_tag", "workflow": "workflow_sha", "run": "run_id"}[variant]] = "changed"
                elif variant == "tar":
                    (directory / "teacher-web.tar").write_bytes(b"changed")
                elif variant in {"receipt-source", "receipt-run", "receipt-workflow"}:
                    receipt[{"receipt-source": "source_sha", "receipt-run": "run_id", "receipt-workflow": "workflow_sha"}[variant]] = "changed"
                elif variant == "receipt-duplicate":
                    receipt["images"].append(receipt["images"][0])
                elif variant == "receipt-published":
                    receipt["status"] = "published"
                else:
                    receipt["images"][0][{"receipt-config": "image_id", "receipt-archive": "archive_sha256",
                                          "receipt-destination": "reference"}[variant]] = "changed"
                rc.save_json(directory / "candidate.json", candidate)
                rc.save_json(path, receipt)
                with patch.object(rc, "command") as command, self.assertRaises(ValueError):
                    rc.publish(api, current, directory, directory / "evidence", candidate_run_id="123", receipt=path)
                command.assert_not_called()

    def test_resume_rejects_changed_registry_digest_config_and_source_before_any_push(self):
        for variant in ("digest", "config", "source", "foreign-existing", "public"):
            with self.subTest(variant=variant), tempfile.TemporaryDirectory() as temp:
                directory = Path(temp)
                api, current, candidate, receipt, path = self.resume_fixture(directory)
                if variant == "digest":
                    api.published["user-api"] = "sha256:" + "e" * 64
                elif variant == "config":
                    api.remote_id = "sha256:" + "e" * 64
                elif variant == "source":
                    api.remote_labels["org.opencontainers.image.revision"] = "b" * 40
                elif variant == "foreign-existing":
                    api.published["teacher-web"] = api.digest
                else:
                    original_get = api.get
                    api.get = lambda path, missing=False: ({**PRIVATE, "visibility": "public"}
                              if path == rc.package_path("user-api") else original_get(path, missing))
                with patch.object(rc, "command", side_effect=api.command), self.assertRaises(ValueError):
                    rc.publish(api, current, directory, directory / "evidence", candidate_run_id="123", receipt=path)
                self.assertFalse(any(args[:3] == ("docker", "image", "push") for args in api.calls))

    def test_resume_rechecks_missing_tag_immediately_before_its_push(self):
        with tempfile.TemporaryDirectory() as temp:
            directory = Path(temp)
            api, current, candidate, receipt, path = self.resume_fixture(directory)
            def command(*args, **kwargs):
                result = api.command(*args, **kwargs)
                if args[:3] == ("docker", "image", "pull"):
                    api.published["user-web"] = api.digest
                return result
            with patch.object(rc, "command", side_effect=command), self.assertRaisesRegex(ValueError, "already exists"):
                rc.publish(api, current, directory, directory / "evidence", candidate_run_id="123", receipt=path)
            self.assertFalse(any(args[:3] == ("docker", "image", "push") for args in api.calls))

    def test_artifact_selection_requires_both_unexpired_original_artifacts(self):
        for variant in ("valid", "expired", "missing", "duplicate"):
            with self.subTest(variant=variant), tempfile.TemporaryDirectory() as temp:
                directory = Path(temp)
                api, current, candidate, receipt, path = self.resume_fixture(directory)
                if variant == "expired":
                    api.artifacts[0]["expired"] = True
                elif variant == "missing":
                    api.artifacts.pop()
                elif variant == "duplicate":
                    api.artifacts.append(api.artifacts[0])
                output = directory / "output"
                with patch.dict(os.environ, {"GITHUB_OUTPUT": str(output)}):
                    if variant == "valid":
                        rc.select_candidate(api, current, "123")
                        self.assertEqual(dict(line.split("=", 1) for line in output.read_text().splitlines()),
                                         {"candidate_id": "1", "candidate_digest": api.digest, "evidence_id": "2", "evidence_digest": api.digest})
                    else:
                        with self.assertRaises(ValueError):
                            rc.select_candidate(api, current, "123")
                        self.assertFalse(output.exists())

    def test_resume_cannot_call_build_or_accept_whole_run_rerun(self):
        for operation, attempt in (("build", "1"), ("preflight", "1"), ("publish", "2")):
            with self.subTest(operation=operation, attempt=attempt), patch.dict(os.environ, {"CANDIDATE_RUN_ID": "123", "GITHUB_RUN_ATTEMPT": attempt}), patch("sys.argv", ["portal_rc.py", operation]):
                with patch.object(rc, "build") as build, patch.object(rc, "command") as command, self.assertRaises(ValueError):
                    rc.main()
                build.assert_not_called()
                command.assert_not_called()

    def uploaded_fixture(self, directory):
        candidate = self.candidate(directory)
        api = ResumeApi()
        api.published = dict.fromkeys(rc.DOCKERFILES, api.digest)
        records = [{**rc.publication_record(component, record, self.release, api.digest),
                    **rc.visibility_observation({"visibility": "private", "repository": None})}
                   for component, record in candidate["images"].items()]
        uploaded = {**self.release, "publication_run_id": "456", "publication_workflow_sha": "f" * 40,
                    "status": "uploaded", "images": records,
                    "artifact_transport": {"candidate": {"id": "1", "digest": api.digest}}}
        return api, uploaded

    def test_ci_missing_association_remains_uploaded_unverified_and_never_repushes(self):
        with tempfile.TemporaryDirectory() as temp:
            directory = Path(temp)
            api, current, candidate, receipt, path = self.resume_fixture(directory)
            api.package_repository = None
            with patch.object(rc, "command", side_effect=api.command), patch.dict(os.environ, {"GITHUB_STEP_SUMMARY": str(directory / "summary")}):
                rc.publish(api, current, directory, directory / "evidence", candidate_run_id="123", receipt=path)
            uploaded = json.loads((directory / "evidence/release.json").read_text())
            self.assertEqual(uploaded["status"], "uploaded")
            for record in uploaded["images"]:
                self.assertFalse(record["private_verified"])
                self.assertTrue(record["visibility_verified"])
                self.assertEqual(record["association_observation"], {"status": "unverified", "repository_full_name": None})
            self.assertEqual([args[3] for args in api.calls if args[:3] == ("docker", "image", "push")],
                             [rc.image_ref(component, self.release) for component in rc.DOCKERFILES if component != "user-api"])

    def test_ci_postpush_public_or_conflicting_package_fails_without_claiming_publication(self):
        for category in ("not_private", "conflicting_repository"):
            with self.subTest(category=category), tempfile.TemporaryDirectory() as temp:
                directory = Path(temp)
                self.candidate(directory)
                api = ResumeApi()
                api.published = {}
                def command(*args, **kwargs):
                    result = api.command(*args, **kwargs)
                    if args[:3] == ("docker", "image", "push"):
                        if category == "not_private":
                            api.visibility = "public"
                        else:
                            api.package_repository = {"full_name": "other/repo"}
                    return result
                with patch.object(rc, "command", side_effect=command), self.assertRaises(rc.PackagePolicyError):
                    rc.publish(api, self.release, directory, directory / "evidence")
                result = json.loads((directory / "evidence/release.json").read_text())
                self.assertEqual(result["status"], "incomplete")
                self.assertEqual(result["package_failure"]["category"], category)
                self.assertFalse(result["images"][0]["private_verified"])
                self.assertEqual(sum(args[:3] == ("docker", "image", "push") for args in api.calls), 1)
                self.assertNotIn(api.token, json.dumps(result))

    def test_operator_finalization_preserves_input_and_all_provenance_with_four_proofs(self):
        with tempfile.TemporaryDirectory() as temp:
            api, uploaded = self.uploaded_fixture(Path(temp))
            original = json.dumps(uploaded)
            with patch.object(rc, "command") as command, patch.dict(os.environ, {}, clear=True):
                finalized = rc.finalize_associations(api, uploaded)
            command.assert_not_called()
            self.assertEqual(finalized["status"], "published")
            for record in finalized["images"]:
                self.assertTrue(record["private_verified"])
                self.assertEqual(record["association_proof"], {
                    "method": "authenticated-github-rest", "package_id": list(rc.DOCKERFILES).index(record["service"]) + 11,
                    "repository_id": 7, "repository_full_name": rc.REPOSITORY, "visibility": "private",
                    "release_tag": ENV["RELEASE_TAG"], "digest": api.digest})
            preserved = {**finalized, "status": "uploaded", "images": [
                {**{key: value for key, value in record.items() if key != "association_proof"}, "private_verified": False}
                for record in finalized["images"]]}
            self.assertEqual(preserved, uploaded)
            self.assertEqual(json.dumps(uploaded), original)
            finalized["artifact_transport"]["candidate"]["id"] = "changed"
            finalized["images"][0]["association_observation"]["repository_full_name"] = "changed"
            self.assertEqual(json.dumps(uploaded), original)

    def test_operator_finalization_rejects_missing_public_conflicting_and_retagged_packages(self):
        variants = ("missing", "public", "foreign", "wrong-id", "linked-public", "no-package-id", "retag", "missing-tag")
        for variant in variants:
            with self.subTest(variant=variant), tempfile.TemporaryDirectory() as temp:
                api, uploaded = self.uploaded_fixture(Path(temp))
                original = json.dumps(uploaded)
                original_get = api.get
                def get(path, missing=False):
                    value = original_get(path, missing)
                    if path == rc.package_path("teacher-web"):
                        if variant == "missing":
                            value["repository"] = None
                        elif variant == "public":
                            value["visibility"] = "public"
                        elif variant == "foreign":
                            value["repository"] = {**PRIVATE["repository"], "full_name": "other/repo"}
                        elif variant == "wrong-id":
                            value["repository"] = {**PRIVATE["repository"], "id": 999}
                        elif variant == "linked-public":
                            value["repository"] = {**PRIVATE["repository"], "private": False}
                        elif variant == "no-package-id":
                            del value["id"]
                    if path.startswith(rc.package_path("teacher-web") + "/versions?"):
                        if variant == "retag":
                            value[0]["name"] = "sha256:" + "e" * 64
                        elif variant == "missing-tag":
                            value = []
                    return value
                api.get = get
                with self.assertRaises(ValueError):
                    rc.finalize_associations(api, uploaded)
                self.assertEqual(json.dumps(uploaded), original)

    def test_operator_finalization_rejects_invalid_uploaded_identity_and_configuration(self):
        header_changes = [("repository", "other/repo"), ("platform", "linux/arm64"), ("status", "incomplete"),
                          ("source_sha", "master"), ("release_tag", "latest"), ("workflow_sha", "invalid"),
                          ("publication_workflow_sha", "invalid"), ("run_id", "0"), ("publication_run_id", "0")]
        image_changes = [("service", "foreign"), ("image_id", "invalid"), ("archive_sha256", "invalid"),
                         ("digest", "invalid"), ("reference", "ghcr.io/other/image:latest"), ("immutable_image", "invalid"),
                         ("source", "b" * 40), ("platform", "linux/arm64"), ("dockerfile", "other/Dockerfile"),
                         ("private_verified", True), ("visibility_verified", False),
                         ("association_observation", {"status": "verified", "repository_full_name": rc.REPOSITORY})]
        for target, field, value in [("header", *change) for change in header_changes] + [("image", *change) for change in image_changes]:
            with self.subTest(target=target, field=field), tempfile.TemporaryDirectory() as temp:
                api, uploaded = self.uploaded_fixture(Path(temp))
                (uploaded if target == "header" else uploaded["images"][0])[field] = value
                with self.assertRaises(ValueError):
                    rc.finalize_associations(api, uploaded)
        for variant in ("duplicate", "missing", "frontend-id", "source-tag-drift"):
            with self.subTest(variant=variant), tempfile.TemporaryDirectory() as temp:
                api, uploaded = self.uploaded_fixture(Path(temp))
                if variant == "duplicate":
                    uploaded["images"][-1] = uploaded["images"][0]
                elif variant == "missing":
                    uploaded["images"].pop()
                elif variant == "frontend-id":
                    uploaded["images"][1]["frontend_build_id"] = "not-a-uuid"
                else:
                    api.source = "b" * 40
                with self.assertRaises(ValueError):
                    rc.finalize_associations(api, uploaded)


if __name__ == "__main__":
    unittest.main()
