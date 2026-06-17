#!/bin/bash
set -euo pipefail

# =============================================================================
# run-integration-tests.sh — 运行集成测试（兼容旧入口，转发到 run-e2e.sh）
#
# 用法:
#   ./tests/integration/scripts/run-integration-tests.sh
#   ./tests/integration/scripts/run-integration-tests.sh --no-build
#   ./tests/integration/scripts/run-integration-tests.sh 01 03
# =============================================================================

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"

exec "$SCRIPT_DIR/run-e2e.sh" "$@"
