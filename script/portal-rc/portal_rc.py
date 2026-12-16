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
import time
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
    require(os.environ["GITHUB_RUN_ATTEMPT"] == "1", "Do not rerun; dispatch a new run to build or resume saved artifacts")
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

    def get(self, path, missing=False, *, timeout=30):
        request = Request("https://api.github.com" + path, headers={
            "Authorization": "Bearer " + self.token,
            "Accept": "application/vnd.github+json",
            "X-GitHub-Api-Version": "2022-11-28",
        })
        try:
            with urlopen(request, timeout=timeout) as response:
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


class PackagePolicyError(ValueError):
    def __init__(self, component, category, package):
        self.observation = {"service": component, "category": category,
                            "visibility": package.get("visibility"),
                            "repository_full_name": (package.get("repository") or {}).get("full_name")}
        super().__init__(f"{component}: {category}; visibility={self.observation['visibility']!r}; "
                         f"repository={self.observation['repository_full_name']!r}")


def private_package(api, component, must_exist=False, *, wait_for_link=False):
    # Only a private package's absent association may be eventual metadata. Never retry
    # public/conflicting associations, missing packages, authentication failures or pushes.
    deadline = time.monotonic() + 30 if wait_for_link else None
    package = {}
    for delay in ((0, 2, 4, 8, 16) if wait_for_link else (0,)):
        timeout = 30
        if deadline is not None:
            remaining = deadline - time.monotonic()
            if remaining <= 0:
                raise PackagePolicyError(component, "association_deadline", package)
            if delay:
                time.sleep(min(delay, remaining))
            timeout = deadline - time.monotonic()
            if timeout <= 0:
                raise PackagePolicyError(component, "association_deadline", package)
        package = api.get(package_path(component), missing=not must_exist, timeout=timeout)
        if package is None:
            return None
        if package["visibility"] != "private":
            raise PackagePolicyError(component, "not_private", package)
        repository = (package.get("repository") or {}).get("full_name")
        if repository and repository != REPOSITORY:
            raise PackagePolicyError(component, "conflicting_repository", package)
        if deadline is not None and time.monotonic() >= deadline:
            raise PackagePolicyError(component, "association_deadline", package)
        if repository == REPOSITORY:
            return package
    raise PackagePolicyError(component, "missing_repository", package)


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


def recorded_tag(api, component, tag, digest):
    private_package(api, component, must_exist=True)
    page, matches = 1, []
    while True:
        versions = api.get(f"{package_path(component)}/versions?per_page=100&page={page}")
        matches.extend(version["name"] for version in versions if tag in version["metadata"]["container"]["tags"])
        if len(versions) < 100:
            break
        page += 1
    require(matches == [digest], f"{component}: existing RC tag differs from recorded digest")


def candidate_run(api, release, run_id):
    require(re.fullmatch(r"[1-9][0-9]*", run_id) is not None and run_id != release["run_id"],
            "candidate_run_id must identify a previous run")
    verify_source(api, release)
    run = api.get(f"/repos/{REPOSITORY}/actions/runs/{run_id}")
    require(str(run["id"]) == run_id and run["repository"]["full_name"] == REPOSITORY
            and run["repository"]["private"] is True, "Foreign candidate run")
    require(run["path"] == ".github/workflows/portal-rc.yml" and run["event"] == "workflow_dispatch",
            "Candidate must come from this dispatch workflow")
    require(run["status"] == "completed" and run["run_attempt"] == 1, "Candidate run must be completed attempt 1")
    require(SHA.fullmatch(run["head_sha"]) is not None, "Invalid candidate workflow SHA")
    page, builds = 1, []
    while True:
        jobs = api.get(f"/repos/{REPOSITORY}/actions/runs/{run_id}/attempts/1/jobs?per_page=100&page={page}")["jobs"]
        builds.extend(job for job in jobs if job["name"] == "build")
        if len(jobs) < 100:
            break
        page += 1
    require(len(builds) == 1 and builds[0]["status"] == "completed" and builds[0]["conclusion"] == "success"
            and str(builds[0]["run_id"]) == run_id and builds[0]["head_sha"] == run["head_sha"],
            "Selected run has no successful original build")
    return {**release, "run_id": run_id, "workflow_sha": run["head_sha"]}


def select_candidate(api, release, run_id):
    candidate_run(api, release, run_id)
    names = {f"portal-rc-{kind}-{run_id}": kind for kind in ("candidate", "evidence")}
    selected, page = {}, 1
    while True:
        artifacts = api.get(f"/repos/{REPOSITORY}/actions/runs/{run_id}/artifacts?per_page=100&page={page}")["artifacts"]
        for artifact in artifacts:
            if artifact["name"] in names:
                kind = names[artifact["name"]]
                require(kind not in selected and artifact["expired"] is False, "Missing or ambiguous original artifact")
                require(isinstance(artifact["id"], int) and artifact["id"] > 0
                        and DIGEST.fullmatch(artifact["digest"]) is not None, "Invalid original artifact identity")
                selected[kind] = artifact
        if len(artifacts) < 100:
            break
        page += 1
    require(set(selected) == {"candidate", "evidence"}, "Original candidate and evidence artifacts are required")
    with open(os.environ["GITHUB_OUTPUT"], "a") as output:
        for kind, artifact in selected.items():
            output.write(f"{kind}_id={artifact['id']}\n{kind}_digest={artifact['digest']}\n")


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
        require(record["dockerfile"] == DOCKERFILES[component] and DIGEST.fullmatch(record["image_id"]) is not None,
                "Unexpected candidate image identity")
        require(record["image"] == image_ref(component, release), "Unexpected image destination")
        require(record["archive_sha256"] == checksum(artifacts / f"{component}.tar"), "Archive checksum mismatch")
        validate_archive(artifacts / f"{component}.tar", record["image"])
    return candidate


def publication_record(component, record, release, digest, private_verified=False):
    published = {**record, "service": component, "reference": record["image"], "source": release["source_sha"],
                 "digest": digest, "immutable_image": f"{record['image'].rsplit(':', 1)[0]}@{digest}",
                 "platform": PLATFORM, "private_verified": private_verified}
    del published["image"]
    return published


def load_receipt(path, release, candidate):
    receipt = json.loads(path.read_text())
    require(all(receipt.get(key) == value for key, value in release.items()) and receipt.get("status") == "incomplete",
            "Previous receipt identity or status mismatch")
    extra = set(receipt) - set(release) - {"status", "images", "package_failure"}
    require(extra in (set(), {"publication_run_id", "publication_workflow_sha"}), "Unexpected receipt header")
    if extra:
        require(receipt["publication_run_id"] == release["run_id"]
                and receipt["publication_workflow_sha"] == release["workflow_sha"], "Receipt is not from the original run")
    previous = {}
    require(isinstance(receipt["images"], list), "Invalid previous image records")
    for record in receipt["images"]:
        component = record["service"]
        require(component in DOCKERFILES and component not in previous, "Unexpected previous image service")
        require(DIGEST.fullmatch(record["digest"]) is not None and type(record["private_verified"]) is bool,
                "Invalid previous registry identity")
        require(record == publication_record(component, candidate["images"][component], release,
                                             record["digest"], record["private_verified"]), "Previous image record differs from candidate")
        previous[component] = record
    if "package_failure" in receipt:
        failure = receipt["package_failure"]
        require(set(failure) == {"service", "category", "visibility", "repository_full_name"}
                and failure["service"] in previous
                and failure["category"] in {"not_private", "conflicting_repository", "missing_repository", "association_deadline"},
                "Unexpected package failure observation")
    return previous


def verify_previous_image(api, component, record, candidate, release):
    recorded_tag(api, component, release["release_tag"], record["digest"])
    command("docker", "image", "pull", "--platform", PLATFORM, record["immutable_image"])
    remote = inspect_image(record["immutable_image"], release)
    require(remote["Id"] == candidate["image_id"] and record["immutable_image"] in remote["RepoDigests"],
            "Remote image differs from saved candidate")
    recorded_tag(api, component, release["release_tag"], record["digest"])


def publish(api, release, artifacts, evidence, *, candidate_run_id="", receipt=None):
    publication = release
    if candidate_run_id:
        release = candidate_run(api, release, candidate_run_id)
        candidate = load_candidate(release, artifacts)
        previous = load_receipt(receipt, release, candidate)
        for component in DOCKERFILES:
            if component in previous:
                recorded_tag(api, component, release["release_tag"], previous[component]["digest"])
            else:
                available(api, component, release["release_tag"])
    else:
        preflight(api, release)
        candidate = load_candidate(release, artifacts)
        previous = {}
    for component, record in candidate["images"].items():
        command("docker", "image", "load", "--input", str(artifacts / f"{component}.tar"))
        verify_candidate_image(record, release)
    # A later load must not silently retag an image accepted earlier in this batch.
    for record in candidate["images"].values():
        verify_candidate_image(record, release)
    evidence.mkdir(parents=True, exist_ok=False)
    result = {**release, "publication_run_id": publication["run_id"],
              "publication_workflow_sha": publication["workflow_sha"], "status": "incomplete", "images": []}
    output = evidence / "release.json"
    save_json(output, result)
    try:
        command("docker", "login", "ghcr.io", "--username", os.environ["GITHUB_ACTOR"],
                "--password-stdin", stdin=api.token + "\n")
        # Validate every previously published image before publishing any missing one.
        for component, record in previous.items():
            verify_previous_image(api, component, record, candidate["images"][component], release)
            result["images"].append({**record, "private_verified": True})
            save_json(output, result)
        for component, record in candidate["images"].items():
            if component in previous:
                continue  # Never repush even an identical, verified existing RC tag.
            verify_source(api, release)
            available(api, component, release["release_tag"])
            reference = record["image"]
            verify_candidate_image(record, release)
            command("docker", "image", "push", reference)
            image = verify_candidate_image(record, release)
            repository = reference.rsplit(":", 1)[0]
            digests = [ref.split("@", 1)[1] for ref in image["RepoDigests"] if ref.startswith(repository + "@")]
            require(len(digests) == 1 and DIGEST.fullmatch(digests[0]) is not None, "Expected one registry digest")
            published = publication_record(component, record, release, digests[0])
            result["images"].append(published)
            save_json(output, result)
            private_package(api, component, must_exist=True, wait_for_link=True)
            published["private_verified"] = True
            save_json(output, result)
        verify_source(api, release)
        result["status"] = "published"
        save_json(output, result)
        with open(os.environ["GITHUB_STEP_SUMMARY"], "a") as summary:
            summary.write(f"## Portal RC {release['release_tag']}\n\nSource: `{release['source_sha']}`\n\n")
            for record in result["images"]:
                summary.write(f"- `{record['immutable_image']}` ({PLATFORM})\n")
    except PackagePolicyError as error:
        result["package_failure"] = error.observation
        save_json(output, result)
        raise
    finally:
        command("docker", "logout", "ghcr.io")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("operation", choices=("preflight", "build", "select-candidate", "publish"))
    parser.add_argument("--source", type=Path, default=Path("source"))
    parser.add_argument("--artifacts", type=Path, default=Path("candidate"))
    parser.add_argument("--evidence", type=Path, default=Path("evidence"))
    parser.add_argument("--receipt", type=Path, default=Path("previous-evidence/release.json"))
    args = parser.parse_args()
    release = identity()
    run_id = os.environ.get("CANDIDATE_RUN_ID", "")
    require(not run_id or args.operation in {"select-candidate", "publish"}, "Resume cannot execute a build or fresh preflight")
    if args.operation == "build":
        build(release, args.source, args.artifacts)
    else:
        api = GitHub(os.environ["GH_TOKEN"])
        if args.operation == "preflight":
            preflight(api, release)
        elif args.operation == "select-candidate":
            select_candidate(api, release, run_id)
        else:
            publish(api, release, args.artifacts, args.evidence, candidate_run_id=run_id, receipt=args.receipt)


if __name__ == "__main__":
    try:
        main()
    except (ValueError, subprocess.CalledProcessError) as error:
        print(f"Portal RC stopped: {error}", file=sys.stderr)
        sys.exit(1)
