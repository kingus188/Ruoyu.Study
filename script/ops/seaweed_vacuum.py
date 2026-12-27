"""Inspect a single local SeaweedFS 4.21 node. Compact one explicit volume offline from writes."""
import argparse
import json
from pathlib import Path
import re
import shutil
import subprocess
import time

GIB = 1024 ** 3


def inventory(output, collection):
    if not re.fullmatch(r"[a-zA-Z0-9][a-zA-Z0-9_.-]{0,62}", collection):
        raise ValueError("Specify one literal collection")
    nodes = re.findall(r"^\s*DataNode (\S+) .*?volume:", output, re.M)
    topology = re.search(r"^Topology .*?volume:(\d+)/.*?remote:0\)", output, re.M)
    if len(nodes) != 1 or not topology:
        raise ValueError("Expected one local volume node")
    seen, result = set(), {}
    for line in output.splitlines():
        if not line.strip().startswith("volume "):
            continue
        fields = dict(re.findall(r"(\w+):([^,\s]*)", line))
        vid = int(fields["Id"])
        if vid < 1 or vid in seen:
            raise ValueError("Invalid or replicated volume")
        seen.add(vid)
        if fields["Collection"] != collection:
            continue
        if fields["ReplicaPlacement"] != "000" or fields["Ttl"] or fields["ReadOnly"] != "false":
            raise ValueError("Only writable, unreplicated volumes without TTL are supported")
        size, deleted = int(fields["Size"]), int(fields["DeletedByteCount"])
        if not 0 <= deleted <= size:
            raise ValueError("Inconsistent volume size")
        result[vid] = {"bytes": size, "deleted": deleted}
    if len(seen) != int(topology[1]) or not result:
        raise ValueError("Incomplete inventory or unknown collection")
    return result


def shell(args, command):
    if args.weed:
        cmd = [args.weed, "shell", "-master=127.0.0.1:" + args.master,
               "-filer=127.0.0.1:" + args.filer]
    else:
        cmd = ["docker", "exec", "-i", "ruoyu-seaweedfs", "weed", "shell"]
    process = subprocess.run(cmd, input=command + "\nexit\n", text=True, capture_output=True,
                             timeout=900, check=True)
    output = process.stdout + "\n" + process.stderr
    if re.search(r"(?i)\b(error|failed|failure|usage|unknown command)\b", output):
        raise ValueError("SeaweedFS returned an error. Check server logs before retrying")
    return output


def file_size(path):
    if not path.is_file() or path.is_symlink():
        raise ValueError("Expected the volume file in the local data directory")
    with path.open("rb") as handle:
        return handle.seek(0, 2)


def validate(row, actual, free, reserve, threshold):
    if actual != row["bytes"]:
        raise ValueError("Inventory changed. Quiesce writes and wait for a heartbeat")
    if row["deleted"] * 100 <= actual * threshold:
        raise ValueError("Below compaction threshold")
    if free < 2 * actual + reserve:
        raise ValueError("Insufficient local space for compaction and reserve")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("collection")
    parser.add_argument("--apply", type=int, metavar="VOLUME_ID")
    parser.add_argument("--threshold", type=int, default=30)
    parser.add_argument("--reserve-gib", type=int, default=5)
    parser.add_argument("--data", type=Path, default=Path(__file__).resolve().parents[1]
                        / "env-script/02-seaweedfs/data")
    parser.add_argument("--weed", help="Local binary for native installations")
    parser.add_argument("--master", default="9333")
    parser.add_argument("--filer", default="8888")
    args = parser.parse_args()
    if args.reserve_gib < 1 or not 1 <= args.threshold < 100:
        parser.error("Require a positive reserve and a threshold from 1 to 99 percent")
    try:
        volumes = inventory(shell(args, "volume.list"), args.collection)
        print(json.dumps(volumes), flush=True)
        if args.apply is None:
            return
        vid = args.apply
        if vid not in volumes:
            raise ValueError("Volume does not belong to this collection")
        path = args.data / f"{args.collection}_{vid}.dat"
        before = file_size(path)
        validate(volumes[vid], before, shutil.disk_usage(args.data).free,
                 args.reserve_gib * GIB, args.threshold)
        shell(args, f"lock\nvolume.vacuum -collection={args.collection} -volumeId={vid} "
                    f"-garbageThreshold={args.threshold / 100:.2f}\nunlock")
        for _ in range(30):
            time.sleep(1)
            after = file_size(path)
            if 8 <= after < before:
                print(json.dumps({"volume": vid, "file_bytes_reduced": before - after}))
                return
        raise ValueError("No confirmed reduction. Check master logs for active vacuum and wait for completion before retrying")
    except (OSError, KeyError, ValueError, subprocess.SubprocessError) as error:
        parser.error(str(error))


if __name__ == "__main__":
    main()
