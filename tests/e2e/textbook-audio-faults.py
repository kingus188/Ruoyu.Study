#!/usr/bin/env python3
"""Explicitly opt in to disposable owned-runtime storage fault injection."""
import argparse
import json
from pathlib import Path
import sys
from lib.textbook_audio import InputError, _file, _pairs
from lib.textbook_faults import OwnedStorage, serve


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--resources-file", required=True)
    parser.add_argument("--output-dir", required=True)
    parser.add_argument("--docker-context", required=True)
    args = parser.parse_args()
    try:
        resources = json.loads(_file(args.resources_file, private=True).read_text(), object_pairs_hook=_pairs)
        serve(OwnedStorage(resources, ["docker", "--context", args.docker_context]), args.output_dir)
        print("PASS textbook_audio_owned_faults")
        return 0
    except (InputError, OSError, ValueError):
        print("FAIL textbook_audio_owned_faults", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
