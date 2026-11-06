#!/usr/bin/env bash
set -euo pipefail

# Run against the already deployed production-like test environment.
# This script intentionally does not build, start, stop, or network containers.

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
CASES_DIR="$SCRIPT_DIR/cases"

case_files=()
if [[ "$#" -eq 0 ]]; then
    case_files=("$CASES_DIR"/0[123]-*.py)
    # The administration-console account-binding check (ADR-0030) is explicitly
    # selected, never a prerequisite for ordinary Worker cases.
    if [[ "${E2E_INCLUDE_ADMIN_CASE:-false}" == true ]]; then
        case_files+=("$CASES_DIR/04-admin-bind-student.py")
    fi
else
    for selector in "$@"; do
        file="$CASES_DIR/$selector"
        [[ "$file" == *.py ]] || file="$CASES_DIR/$selector.py"
        if [[ ! -f "$file" ]]; then
            echo "未找到 E2E case: $selector" >&2
            exit 1
        fi
        case_files+=("$file")
    done
fi

for case_file in "${case_files[@]}"; do
    echo "=== $(basename "$case_file") ==="
    python3 "$case_file"
done
