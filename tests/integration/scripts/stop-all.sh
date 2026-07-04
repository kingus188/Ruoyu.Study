#!/bin/bash
set -uo pipefail

# =============================================================================
# stop-all.sh — 停止 E2E 测试环境中的全部服务
#
# 用法:
#   ./tests/integration/scripts/stop-all.sh
# =============================================================================

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
TEST_DIR="$SCRIPT_DIR/.."
PID_DIR="$TEST_DIR"

log() { echo "[$(date +%H:%M:%S)] $*"; }

log "=== 停止 E2E 测试环境 ==="

PID_FILES=(
    "$PID_DIR/pid_mock_s3"
    "$PID_DIR/pid_mock_identity"
    "$PID_DIR/pid_student"
    "$PID_DIR/pid_mistake"
    "$PID_DIR/pid_user_portal"
    "$PID_DIR/pid_teacher_portal"
    "$PID_DIR/pid_admin_portal"
    "$PID_DIR/pid_assistant_portal"
)

# 兼容旧脚本生成的 PID 文件
PID_FILES+=(
    "$SCRIPT_DIR/.mock-s3.pid"
    "$SCRIPT_DIR/.mock-identity.pid"
)

stopped=0
failed=0

for pid_file in "${PID_FILES[@]}"; do
    if [[ -f "$pid_file" ]]; then
        pid=$(cat "$pid_file" 2>/dev/null || echo "")
        if [[ -n "$pid" ]] && kill -0 "$pid" 2>/dev/null; then
            name=$(basename "$pid_file" | sed 's/^pid_//' | sed 's/^\.//' | sed 's/\.pid$//')
            log "停止 $name (PID: $pid)..."
            kill "$pid" 2>/dev/null || true
            stopped=$((stopped + 1))
        fi
        rm -f "$pid_file"
    fi
done

# 等待进程退出（最多 10 秒）
log "等待进程退出..."
for i in $(seq 1 10); do
    all_dead=true
    for pid_file in "${PID_FILES[@]}"; do
        pid=$(cat "$pid_file" 2>/dev/null || echo "")
        if [[ -n "$pid" ]] && kill -0 "$pid" 2>/dev/null; then
            all_dead=false
            break
        fi
    done
    if $all_dead; then
        break
    fi
    sleep 1
done

# 强制 kill 仍存活的进程
for pid_file in "${PID_FILES[@]}"; do
    pid=$(cat "$pid_file" 2>/dev/null || echo "")
    if [[ -n "$pid" ]] && kill -0 "$pid" 2>/dev/null; then
        log "  强制终止 PID: $pid"
        kill -9 "$pid" 2>/dev/null || true
        failed=$((failed + 1))
    fi
done

log ""
if [[ $failed -gt 0 ]]; then
    log "⚠️  $stopped 个服务已停止，$failed 个被强制终止"
else
    log "✅ 全部服务已停止 (共 $stopped 个)"
fi
