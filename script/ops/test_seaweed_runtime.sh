#!/usr/bin/env bash
# Exercise a temporary copy of the launcher with an in-process Docker stub.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
scratch=$(mktemp -d)
trap 'rm -f -- "$scratch/launcher" "$scratch/args"; rmdir -- "$scratch/data" "$scratch"' EXIT
cp "$here/../env-script/02-seaweedfs/start.sh" "$scratch/launcher"

docker() {
    case "$1" in
        ps) ;;
        run) printf '%s\n' "$@" > "$scratch/args" ;;
        *) return 98 ;;
    esac
}
unset SEAWEEDFS_GO_MEMORY_MIB SEAWEEDFS_GO_MAX_PROCS
run_launcher() ( source "$scratch/launcher" )
run_launcher
grep -Fxq 512m "$scratch/args"
if grep -Eq '^GO(MEMLIMIT|MAXPROCS)=' "$scratch/args"; then exit 1; fi

SEAWEEDFS_GO_MEMORY_MIB=320 SEAWEEDFS_GO_MAX_PROCS=1 run_launcher
grep -Fxq GOMEMLIMIT=320MiB "$scratch/args"
grep -Fxq GOMAXPROCS=1 "$scratch/args"
docker() { exit 98; }
for invalid in 0 01 -1 1.5 512 999999 bad; do
    if SEAWEEDFS_GO_MEMORY_MIB=$invalid run_launcher 2>/dev/null; then exit 1; else [[ $? == 2 ]]; fi
done
for invalid in 0 01 -1 1.5 10000 bad; do
    if SEAWEEDFS_GO_MAX_PROCS=$invalid run_launcher 2>/dev/null; then exit 1; else [[ $? == 2 ]]; fi
done
echo "SeaweedFS runtime argument checks passed."
