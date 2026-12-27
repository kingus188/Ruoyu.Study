#!/usr/bin/env python3
"""Compare committed provider and gateway inputs offline. Never read deployment configuration."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import subprocess

ROOT = Path(__file__).resolve().parents[2]
GATEWAY = "src/user_portal/backend/WebApi/Mcp"
PROVIDER = "src/Host/Mcp"


def git(root, *args):
    return subprocess.check_output(["git", "-C", str(root), *args])


def verify(provider):
    gateway_id, provider_id = [git(root, "rev-parse", "--verify", "HEAD^{commit}").decode().strip()
                               for root in (ROOT, provider)]

    def remote(path):
        return git(provider, "show", f"{provider_id}:{PROVIDER}/{path}")

    def local(path):
        return git(ROOT, "show", f"{gateway_id}:{GATEWAY}/{path}")

    permissions = set()
    for filename, count in (("emenda.v1.json", 4), ("emenda.exam.v1.json", 22)):
        policy = json.loads(local("Contracts/" + filename))
        if (policy != json.loads(remote(filename)) or policy["version"] != 1
                or policy["provider"] != "emenda" or len(policy["operations"]) != count):
            raise ValueError(f"Incompatible provider contract {filename}")
        for operation in policy["operations"]:
            if operation["permission"] in permissions:
                raise ValueError("Overlapping operation permissions")
            permissions.add(operation["permission"])

    policies = re.findall(r'SkillPackage\.Policy\("emenda",\s*"(emenda-[a-z-]+)",\s*"([0-9.]+)",\s*"([0-9a-f]{64})"',
                          local("RuoyuMcp.cs").decode())
    if len(policies) != 6 or len({name for name, _, _ in policies}) != 6:
        raise ValueError("Review the gateway package inventory")
    files = 0
    for name, version, digest in policies:
        prefix = "Skills/" + name + "/"
        manifest = remote(prefix + "manifest.json")
        if hashlib.sha256(manifest).hexdigest() != digest:
            raise ValueError("Unpinned manifest " + name)
        release = json.loads(manifest)
        if (release["name"] != name or release["version"] != version
                or release["minimumProviderVersion"] != 1 or not set(release["requiredCapabilities"]) <= permissions):
            raise ValueError("Incompatible skill release " + name)
        for item in release["files"]:
            path = item["path"]
            if (not re.fullmatch(r"SKILL\.md|references/[a-z0-9-]+\.md", path)
                    or hashlib.sha256(remote(prefix + path)).hexdigest() != item["sha256"]):
                raise ValueError("Invalid package file for " + name)
            files += 1
    print(json.dumps(dict(gateway=gateway_id, emenda=provider_id, permissions=len(permissions),
                          manifests=len(policies), files=files)))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("emenda", type=Path)
    verify(parser.parse_args().emenda)
