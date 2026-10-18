"""Bounded storage faults on exact, explicitly owned disposable containers."""
import json
from pathlib import Path
import re
import subprocess
import time
from .textbook_audio import InputError, _file, _shape


class OwnedStorage:
    def __init__(self, resources, docker, command=None):
        _shape(resources, {"owner", "networkId", "proxy", "storage", "emptyStorage", "normalConfig", "missingConfig"})
        if (not isinstance(resources["owner"], str) or not re.fullmatch(r"[a-z][a-z0-9-]{7,62}", resources["owner"])
                or not isinstance(resources["networkId"], str) or not re.fullmatch(r"[0-9a-f]{64}", resources["networkId"])):
            raise InputError("invalid_resource_identity")
        self.resources, self.docker = resources, docker
        self.command = command or self._command
        for name in ("normalConfig", "missingConfig"):
            _file(resources[name], private=True, maximum=65536)

    @staticmethod
    def _command(arguments):
        result = subprocess.run(arguments, capture_output=True, timeout=75, check=False)
        if result.returncode:
            # Docker/nginx messages may contain a request URL or configuration.
            raise InputError("owned_storage_command_failed")
        return result.stdout.decode()

    def inspect(self, kind):
        identity = self.resources[kind]
        _shape(identity, {"id", "image"})
        if (not isinstance(identity["id"], str) or not re.fullmatch(r"[0-9a-f]{64}", identity["id"])
                or not isinstance(identity["image"], str) or not re.fullmatch(r"sha256:[0-9a-f]{64}", identity["image"])):
            raise InputError("invalid_resource_identity")
        value = json.loads(self.command(self.docker + ["inspect", identity["id"]]))[0]
        if (value["Id"] != identity["id"] or value["Image"] != identity["image"]
                or value["Config"].get("Labels", {}).get("ruoyu.textbook.owner") != self.resources["owner"]
                or self.resources["networkId"] not in {network["NetworkID"] for network in value["NetworkSettings"]["Networks"].values()}):
            raise InputError("owned_storage_identity_mismatch")
        return value

    def apply(self, kind):
        if kind not in {"selected-object-missing", "storage-outage", "restore"}:
            raise InputError("unsupported_storage_fault")
        # Verify every participating resource before any mutation. No discovery,
        # name-prefix deletion, bucket purge or published-object delete exists.
        proxy, storage, _ = [self.inspect(name) for name in ("proxy", "storage", "emptyStorage")]
        if kind == "storage-outage":
            if storage["State"]["Running"]:
                self.command(self.docker + ["stop", "--time", "5", storage["Id"]])
            return
        if kind == "restore" and not storage["State"]["Running"]:
            self.command(self.docker + ["start", storage["Id"]])
        source = self.resources["missingConfig" if kind == "selected-object-missing" else "normalConfig"]
        _file(source, private=True, maximum=65536)
        self.command(self.docker + ["cp", source, proxy["Id"] + ":/etc/nginx/conf.d/default.conf"])
        self.command(self.docker + ["exec", proxy["Id"], "nginx", "-t"])
        self.command(self.docker + ["exec", proxy["Id"], "nginx", "-s", "reload"])
        if kind == "restore":
            until = time.monotonic() + 60
            while time.monotonic() < until:
                # A genuine anonymous 403 proves the private S3 API is back;
                # container liveness alone does not prove its filer is ready.
                status = self.command(self.docker + ["exec", proxy["Id"], "sh", "-c",
                    "wget -T 2 -S -O /dev/null \"http://$1:8333/\" 2>&1 | awk '$1 ~ /^HTTP\\// {print $2; exit}'",
                    "owned-s3-readiness", storage["Name"].lstrip("/")])
                if status.strip() == "403":
                    break
                time.sleep(0.5)
            else:
                raise InputError("owned_storage_not_ready")


def serve(storage, output, *, deadline_seconds=600):
    """Respond to one browser's three fixed fault commands, always restoring."""
    root = Path(output)
    if not root.is_absolute() or root.resolve() != root or root.is_symlink() or root.stat().st_mode & 0o077:
        raise InputError("unsafe_output_directory")
    seen = set()
    until = time.monotonic() + deadline_seconds
    try:
        while time.monotonic() < until:
            request = root / "fault-request.json"
            if request.exists():
                _file(str(request), private=True)
                value = json.loads(request.read_text())
                _shape(value, {"id", "kind"})
                if value["id"] not in seen:
                    storage.apply(value["kind"])
                    # A reload swaps to real S3; let old proxy workers drain.
                    time.sleep(0.5)
                    ready = root / "fault-ready.json"
                    if ready.is_symlink():
                        raise InputError("unsafe_output_file")
                    next_path = root / "fault-ready.next"
                    if next_path.exists() or next_path.is_symlink():
                        raise InputError("unsafe_output_file")
                    with next_path.open("x") as stream:
                        stream.write(json.dumps({**value, "ready": True}))
                    next_path.chmod(0o600)
                    next_path.replace(ready)
                    seen.add(value["id"])
            if (root / "browser-result.json").exists():
                return
            time.sleep(0.25)
        raise InputError("owned_fault_deadline")
    finally:
        storage.apply("restore")
