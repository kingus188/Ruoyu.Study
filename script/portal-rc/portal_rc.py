#!/usr/bin/env python3
"""Publish only saved Portal RC images; never deploy or rebuild during publication."""
import argparse
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import re
import subprocess
import sys
import tarfile
from urllib.error import HTTPError
from urllib.request import Request, urlopen
from uuid import UUID

REPOSITORY = "kingus188/Ruoyu.Study"
REGISTRY = "ghcr.io/kingus188"
PLATFORM = "linux/amd64"
DOCKERFILES = {
    "user-api": "src/user_portal/backend/WebApi/Dockerfile",
    "user-web": "src/user_portal/frontend/Dockerfile",
    "teacher-api": "src/teacher_portal/backend/TeacherWebApi/Dockerfile",
    "teacher-web": "src/teacher_portal/frontend/Dockerfile",
}
RC_TAG = re.compile(r"v(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)-rc\.[1-9][0-9]*")
SHA = re.compile(r"[0-9a-f]{40}")
DIGEST = re.compile(r"sha256:[0-9a-f]{64}")


def require(condition, message):
    if not condition:
        raise ValueError(message)


def identity():
    tag, source = os.environ["RELEASE_TAG"], os.environ["SOURCE_SHA"]
    require(RC_TAG.fullmatch(tag) is not None and len(tag) <= 128, "Expected vX.Y.Z-rc.N (N >= 1)")
    require(SHA.fullmatch(source) is not None, "source_sha must be a full lowercase commit SHA")
    require(os.environ["GITHUB_REPOSITORY"] == REPOSITORY, "Unauthorized repository")
    require(os.environ["GITHUB_SERVER_URL"] == "https://github.com", "GitHub.com only")
    require(os.environ["GITHUB_RUN_ATTEMPT"] == "1", "Do not rerun builds or partial publications; use a new RC tag")
    return {
        "schema_version": 1,
        "repository": REPOSITORY,
        "release_tag": tag,
        "source_sha": source,
        "platform": PLATFORM,
        "workflow_sha": os.environ["AUTOMATION_SHA"],
        "run_id": os.environ["GITHUB_RUN_ID"],
    }


class GitHub:
    def __init__(self, token):
        self.token = token

    def get(self, path, missing=False):
        request = Request("https://api.github.com" + path, headers={
            "Authorization": "Bearer " + self.token,
            "Accept": "application/vnd.github+json",
            "X-GitHub-Api-Version": "2022-11-28",
        })
        try:
            with urlopen(request, timeout=30) as response:
                return json.load(response)
        except HTTPError as error:
            if missing and error.code == 404:
                return None
            # Do not include response bodies, request headers or credentials in errors.
            raise ValueError(f"GitHub preflight failed: HTTP {error.code} for {path}") from None


def verify_source(api, release):
    repository = api.get(f"/repos/{REPOSITORY}")
    require(repository["private"] is True, "Publication requires a private repository")
    tag = release["release_tag"]
    ref = api.get(f"/repos/{REPOSITORY}/git/ref/tags/{tag}")
    require(ref["ref"] == f"refs/tags/{tag}", "Expected exact tag ref")
    obj = ref["object"]
    seen = set()
    while obj["type"] == "tag":
        require(obj["sha"] not in seen, "Cyclic annotated tag")
        seen.add(obj["sha"])
        obj = api.get(f"/repos/{REPOSITORY}/git/tags/{obj['sha']}")["object"]
    require(obj["type"] == "commit" and obj["sha"] == release["source_sha"],
            "RC tag does not resolve to source_sha")


def package_path(component):
    return f"/users/kingus188/packages/container/ruoyu-study-{component}"


def private_package(api, component, must_exist=False):
    package = api.get(package_path(component), missing=not must_exist)
    if package is not None:
        require(package["visibility"] == "private", f"{component}: package is not private")
        require((package.get("repository") or {}).get("full_name") == REPOSITORY,
                f"{component}: package must be linked to {REPOSITORY}")
    return package


def available(api, component, tag):
    if private_package(api, component) is None:
        # GitHub creates new container packages private; existing inaccessible packages
        # cannot be published with this repository's GITHUB_TOKEN.
        return
    page = 1
    while True:
        versions = api.get(f"{package_path(component)}/versions?per_page=100&page={page}")
        for version in versions:
            require(tag not in version["metadata"]["container"]["tags"],
                    f"{component}:{tag} already exists; allocate a new RC tag")
        if len(versions) < 100:
            return
        page += 1


def preflight(api, release):
    verify_source(api, release)
    for component in DOCKERFILES:
        available(api, component, release["release_tag"])


def command(*args, capture=False, stdin=None):
    # Build tools and Docker never inherit the GitHub API token.
    env = {key: value for key, value in os.environ.items() if key != "GH_TOKEN"}
    result = subprocess.run(args, check=True, text=True, input=stdin,
                            stdout=subprocess.PIPE if capture else None, env=env)
    return result.stdout


def image_ref(component, release):
    return f"{REGISTRY}/ruoyu-study-{component}:{release['release_tag']}"


def checksum(path):
    with path.open("rb") as stream:
        return "sha256:" + hashlib.file_digest(stream, "sha256").hexdigest()


def inspect_image(reference, release):
    image = json.loads(command("docker", "image", "inspect", reference, capture=True))[0]
    require(f"{image['Os']}/{image['Architecture']}" == PLATFORM, "Unexpected image platform")
    labels = image["Config"]["Labels"]
    require(labels.get("org.opencontainers.image.revision") == release["source_sha"], "Image source mismatch")
    require(labels.get("org.opencontainers.image.version") == release["release_tag"], "Image version mismatch")
    require(labels.get("org.opencontainers.image.source") == f"https://github.com/{REPOSITORY}", "Image repository mismatch")
    return image


def save_json(path, value):
    path.write_text(json.dumps(value, indent=2) + "\n")


def build(release, source, artifacts):
    head = command("git", "-C", str(source), "rev-parse", "HEAD", capture=True).strip()
    require(head == release["source_sha"], "Checked-out source is not source_sha")
    require(not command("git", "-C", str(source), "status", "--porcelain", capture=True).strip(),
            "Source checkout must be clean")
    artifacts.mkdir(parents=True, exist_ok=False)
    images = {}
    for component, dockerfile in DOCKERFILES.items():
        reference = image_ref(component, release)
        args = ["docker", "buildx", "build", "--platform", PLATFORM, "--load",
                "--provenance=false", "--sbom=false", "--file", str(source / dockerfile),
                "--tag", reference,
                "--label", f"org.opencontainers.image.source=https://github.com/{REPOSITORY}",
                "--label", f"org.opencontainers.image.revision={release['source_sha']}",
                "--label", f"org.opencontainers.image.version={release['release_tag']}"]
        if component.endswith("-web"):
            # Vite generates a random UUID. Never reuse a previous frontend build layer.
            args += ["--no-cache-filter", "frontend-build"]
        command(*args, str(source))
        image = inspect_image(reference, release)
        record = {"image": reference, "image_id": image["Id"], "dockerfile": dockerfile}
        if component.endswith("-web"):
            container = command("docker", "create", reference, capture=True).strip()
            try:
                version_file = artifacts / f"{component}-version.json"
                command("docker", "cp", f"{container}:/usr/share/nginx/html/version.json", str(version_file))
                build_id = json.loads(version_file.read_text())["buildId"]
                require(str(UUID(build_id, version=4)) == build_id, "Expected frontend UUID v4")
                record["frontend_build_id"] = build_id
            finally:
                command("docker", "rm", container)
        archive = artifacts / f"{component}.tar"
        command("docker", "image", "save", "--output", str(archive), reference)
        record["archive_sha256"] = checksum(archive)
        images[component] = record
    save_json(artifacts / "candidate.json", {**release, "images": images})


def validate_archive(path, reference):
    # Inspect only: never extract archive-controlled paths into the runner filesystem.
    with tarfile.open(path, "r:") as archive:
        members = {}
        for member in archive:
            name = PurePosixPath(member.name)
            require(not name.is_absolute() and ".." not in name.parts and str(name) != ".",
                    "Unsafe archive member path")
            require(member.isfile() or member.isdir(), "Archive links and special members are forbidden")
            require(str(name) not in members, "Duplicate archive member")
            members[str(name)] = member
        metadata = members.get("manifest.json")
        require(metadata is not None and metadata.isfile() and metadata.size <= 1024 * 1024,
                "Expected a bounded regular manifest.json")
        with archive.extractfile(metadata) as stream:
            manifest = json.load(stream)
        require(isinstance(manifest, list) and len(manifest) == 1, "Archive must contain exactly one image")
        image = manifest[0]
        require(image["RepoTags"] == [reference], "Archive contains an unexpected image destination")
        for name in [image["Config"], *image["Layers"]]:
            member = members.get(name)
            require(member is not None and member.isfile(), "Image metadata and layers must be regular archive members")


def verify_candidate_image(record, release):
    image = inspect_image(record["image"], release)
    require(image["Id"] == record["image_id"], "Loaded image differs from saved candidate")
    return image


def load_candidate(release, artifacts):
    candidate = json.loads((artifacts / "candidate.json").read_text())
    require(all(candidate.get(key) == value for key, value in release.items()), "Candidate identity mismatch")
    require(set(candidate["images"]) == set(DOCKERFILES), "Expected exactly four Portal images")
    # Validate every archive before loading or publishing any image.
    for component, record in candidate["images"].items():
        require(record["image"] == image_ref(component, release), "Unexpected image destination")
        require(record["archive_sha256"] == checksum(artifacts / f"{component}.tar"), "Archive checksum mismatch")
        validate_archive(artifacts / f"{component}.tar", record["image"])
    return candidate


def publish(api, release, artifacts, evidence):
    preflight(api, release)
    candidate = load_candidate(release, artifacts)
    for component, record in candidate["images"].items():
        command("docker", "image", "load", "--input", str(artifacts / f"{component}.tar"))
        verify_candidate_image(record, release)
    # A later load must not silently retag an image accepted earlier in this batch.
    for record in candidate["images"].values():
        verify_candidate_image(record, release)
    evidence.mkdir(parents=True, exist_ok=False)
    result = {**release, "status": "incomplete", "images": []}
    output = evidence / "release.json"
    save_json(output, result)
    try:
        command("docker", "login", "ghcr.io", "--username", os.environ["GITHUB_ACTOR"],
                "--password-stdin", stdin=api.token + "\n")
        for component, record in candidate["images"].items():
            verify_source(api, release)
            available(api, component, release["release_tag"])
            reference = record["image"]
            verify_candidate_image(record, release)
            command("docker", "image", "push", reference)
            image = verify_candidate_image(record, release)
            repository = reference.rsplit(":", 1)[0]
            digests = [ref.split("@", 1)[1] for ref in image["RepoDigests"] if ref.startswith(repository + "@")]
            require(len(digests) == 1 and DIGEST.fullmatch(digests[0]) is not None, "Expected one registry digest")
            published = {**record, "service": component, "reference": reference, "source": release["source_sha"],
                         "digest": digests[0], "immutable_image": f"{repository}@{digests[0]}",
                         "platform": PLATFORM, "private_verified": False}
            del published["image"]
            result["images"].append(published)
            save_json(output, result)
            private_package(api, component, must_exist=True)
            published["private_verified"] = True
            save_json(output, result)
        verify_source(api, release)
        result["status"] = "published"
        save_json(output, result)
        with open(os.environ["GITHUB_STEP_SUMMARY"], "a") as summary:
            summary.write(f"## Portal RC {release['release_tag']}\n\nSource: `{release['source_sha']}`\n\n")
            for record in result["images"]:
                summary.write(f"- `{record['immutable_image']}` ({PLATFORM})\n")
    finally:
        command("docker", "logout", "ghcr.io")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("operation", choices=("preflight", "build", "publish"))
    parser.add_argument("--source", type=Path, default=Path("source"))
    parser.add_argument("--artifacts", type=Path, default=Path("candidate"))
    parser.add_argument("--evidence", type=Path, default=Path("evidence"))
    args = parser.parse_args()
    release = identity()
    if args.operation == "build":
        build(release, args.source, args.artifacts)
    else:
        api = GitHub(os.environ["GH_TOKEN"])
        if args.operation == "preflight":
            preflight(api, release)
        else:
            publish(api, release, args.artifacts, args.evidence)


if __name__ == "__main__":
    try:
        main()
    except (ValueError, subprocess.CalledProcessError) as error:
        print(f"Portal RC stopped: {error}", file=sys.stderr)
        sys.exit(1)
