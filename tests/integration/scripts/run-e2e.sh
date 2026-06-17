#!/bin/bash
set -euo pipefail

# =============================================================================
# run-e2e.sh — 一键运行 E2E 测试（构建 → 启动 → 测试 → 停止）
#
# 用法:
#   ./tests/integration/scripts/run-e2e.sh              # 运行全部 E2E 测试
#   ./tests/integration/scripts/run-e2e.sh 01           # 仅运行 01-manual-assignment
#   ./tests/integration/scripts/run-e2e.sh 01 03        # 运行 01 和 03
#   ./tests/integration/scripts/run-e2e.sh --no-build   # 跳过构建
#   ./tests/integration/scripts/run-e2e.sh --keep-env   # 测试后不停止服务（调试用）
# =============================================================================

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
TEST_DIR="$SCRIPT_DIR/.."
E2E_DIR="$TEST_DIR/e2e"

NO_BUILD=false
KEEP_ENV=false
TEST_FILTERS=()

# 解析参数
for arg in "$@"; do
    case "$arg" in
        --no-build) NO_BUILD=true ;;
        --keep-env) KEEP_ENV=true ;;
        [0-9]*)     TEST_FILTERS+=("$arg") ;;
        *) echo "未知参数: $arg"; exit 1 ;;
    esac
done

log() { echo "[$(date +%H:%M:%S)] $*"; }

# --- 1. 启动环境 -------------------------------------------------------------

BUILD_ARG=""
if [[ "$NO_BUILD" == true ]]; then
    BUILD_ARG="--no-build"
fi

log "=== [1/3] 启动 E2E 测试环境 ==="
"$SCRIPT_DIR/start-all.sh" $BUILD_ARG

# 确保测试后清理
cleanup() {
    if [[ "$KEEP_ENV" == false ]]; then
        log "=== [3/3] 停止 E2E 测试环境 ==="
        "$SCRIPT_DIR/stop-all.sh" || true
    else
        log "保留环境运行（--keep-env），手动停止请运行: $SCRIPT_DIR/stop-all.sh"
    fi
}
trap cleanup EXIT

# --- 2. 运行 E2E 测试 --------------------------------------------------------

log "=== [2/3] 运行 E2E 测试 ==="
log ""

PASS=0
FAIL=0
RESULTS=()

run_test() {
    local test_file="$1"
    local test_name=$(basename "$test_file" .py)
    log "运行: $test_name"
    if python3 "$test_file"; then
        RESULTS+=("✅ PASS: $test_name")
        PASS=$((PASS + 1))
    else
        RESULTS+=("❌ FAIL: $test_name")
        FAIL=$((FAIL + 1))
    fi
    log ""
}

cd "$E2E_DIR"

if [[ ${#TEST_FILTERS[@]} -gt 0 ]]; then
    # 运行指定测试
    for filter in "${TEST_FILTERS[@]}"; do
        # 支持 "01" 或 "01-manual-assignment" 格式
        local_file=$(ls ${filter}*.py 2>/dev/null | head -1)
        if [[ -z "$local_file" ]]; then
            # 尝试补全为 0X 开头
            local_file=$(ls 0${filter}*.py 2>/dev/null | head -1)
        fi
        if [[ -n "$local_file" && "$local_file" != "setup-test-data.py" ]]; then
            run_test "$local_file"
        else
            log "⚠️  未找到匹配 '$filter' 的测试文件"
            FAIL=$((FAIL + 1))
            RESULTS+=("❌ SKIP: 未找到匹配 '$filter' 的测试")
        fi
    done
else
    # 运行全部 E2E 测试（跳过 __init__.py 和 setup-test-data.py）
    for test_file in *.py; do
        if [[ "$test_file" == "__init__.py" || "$test_file" == "setup-test-data.py" ]]; then
            continue
        fi
        run_test "$test_file"
    done
fi

# --- 3. 汇总 -----------------------------------------------------------------

log "=== E2E 测试结果 ==="
for result in "${RESULTS[@]}"; do
    log "  $result"
done
log ""
log "通过: $PASS, 失败: $FAIL"

if [[ $FAIL -gt 0 ]]; then
    exit 1
fi
