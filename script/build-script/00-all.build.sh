#!/bin/bash
#
# 00-all.build.sh - Run all numbered build scripts in order.
# Stops immediately on the first failure.
#
# Usage:  sudo ./script/build-script/00-all.build.sh
#
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
SELF="$(basename "${BASH_SOURCE[0]}")"

passed=()
total=0
start_ts=$(date +%s)

echo "=========================================="
echo " Building all services in numeric order"
echo "=========================================="
echo ""

# Pre-scan: list scripts that will be executed
pending=()
for script in "$SCRIPT_DIR"/[0-9]*-*.build.sh; do
    name="$(basename "$script")"
    [ "$name" = "$SELF" ] && continue
    pending+=("$name")
done

echo "Scripts to be executed (${#pending[@]} total):"
for s in "${pending[@]}"; do
    echo "  - $s"
done
echo ""
echo "=========================================="
echo ""

for script in "$SCRIPT_DIR"/[0-9]*-*.build.sh; do
    name="$(basename "$script")"

    # skip self
    if [ "$name" = "$SELF" ]; then
        continue
    fi

    total=$((total + 1))

    echo "------------------------------------------"
    echo "[$total] [$name] START  $(date '+%H:%M:%S')"
    echo "------------------------------------------"

    set +e
    bash "$script"
    exit_code=$?
    set -e

    if [ $exit_code -ne 0 ]; then
        echo ""
        echo "=========================================="
        echo " STOPPED: [$name] FAILED (exit code $exit_code)"
        echo "=========================================="
        exit 1
    fi

    passed+=("$name")
    echo ""
    echo "[$total] [$name] OK  $(date '+%H:%M:%S')"
    echo ""
done

end_ts=$(date +%s)
elapsed=$(( end_ts - start_ts ))

echo "=========================================="
echo " All ${#passed[@]} scripts passed (elapsed ${elapsed}s):"
for s in "${passed[@]}"; do
    echo "   ✓ $s"
done
echo "=========================================="
