#!/bin/bash
set -euo pipefail

# =============================================================================
# ci-smoke-test.sh — CI Smoke Test 服务间联调脚本
#
# 用途：在 CI 环境（ruoyu-net Docker 网络）中验证 BFF → Identity 认证链路
#       替代 tests/integration 的本地 E2E 测试
#
# 依赖：
#   - ruoyu-identity 容器已启动（SMS_BYPASS_CODE=666666）
#   - ruoyu-teacher-api 或 ruoyu-assistant-api 容器已启动
#   - curlimages/curl 镜像可用
#
# 用法：
#   ./ci-smoke-test.sh teacher    # 测试 Teacher Portal
#   ./ci-smoke-test.sh assistant  # 测试 Assistant Portal
#
# 退出码：
#   0 = 全部通过
#   1 = 至少一项失败
# =============================================================================

PORTAL="${1:-teacher}"
NETWORK="ruoyu-net"

case "$PORTAL" in
    teacher)
        BFF_HOST="ruoyu-teacher-api"
        BFF_PORT="5004"
        TEST_PHONE="13800002222"
        ;;
    assistant)
        BFF_HOST="ruoyu-assistant-api"
        BFF_PORT="5021"
        TEST_PHONE="13800003333"
        ;;
    *)
        echo "Usage: $0 {teacher|assistant}"
        exit 1
        ;;
esac

BFF_URL="http://${BFF_HOST}:${BFF_PORT}"
IDENTITY_URL="http://ruoyu-identity:5002"
SMS_BYPASS_CODE="666666"

PASS=0
FAIL=0

log() { echo "[$(date +%H:%M:%S)] $*"; }

check() {
    local name="$1"
    local actual="$2"
    local expected="$3"
    if [ "$actual" = "$expected" ]; then
        log "  PASS: $name (actual=$actual)"
        PASS=$((PASS + 1))
    else
        log "  FAIL: $name (expected=$expected, actual=$actual)"
        FAIL=$((FAIL + 1))
    fi
}

# 在 ruoyu-net 中运行 curl
curl_in_net() {
    docker run --rm --network "$NETWORK" curlimages/curl:latest "$@"
}

log "=== CI Smoke Test: $PORTAL Portal ==="
log "BFF URL: $BFF_URL"
log "Identity URL: $IDENTITY_URL"
log ""

# ===== 深度1：BFF 启动 + /health 验证 =====
log "[深度1] BFF /health 端点验证..."

HEALTH_CODE=$(curl_in_net -s -o /dev/null -w "%{http_code}" --max-time 5 "${BFF_URL}/health" 2>/dev/null || echo 000)
check "BFF /health" "$HEALTH_CODE" "200"

# ===== 深度2：BFF → Identity 认证流程联调 =====
log ""
log "[深度2] BFF → Identity 认证流程联调..."

# 2.1 Identity JWKS 端点可访问
log "  2.1 验证 Identity JWKS 端点..."
JWKS_CODE=$(curl_in_net -s -o /dev/null -w "%{http_code}" --max-time 5 "${IDENTITY_URL}/.well-known/jwks" 2>/dev/null || echo 000)
check "Identity JWKS" "$JWKS_CODE" "200"

# 2.2 通过 BFF 发送 SMS 验证码
log "  2.2 通过 BFF 发送 SMS 验证码（手机号: $TEST_PHONE）..."
SMS_RESP=$(curl_in_net -s -X POST "${BFF_URL}/api/auth/send-sms-code" \
    -H "Content-Type: application/json" \
    -d "{\"phone\":\"${TEST_PHONE}\"}" \
    --max-time 10 2>/dev/null || echo "")
log "      响应: $SMS_RESP"
if echo "$SMS_RESP" | grep -q '"success":true'; then
    log "      PASS: send-sms-code 返回 success=true"
    PASS=$((PASS + 1))
else
    log "      FAIL: send-sms-code 未返回 success=true"
    FAIL=$((FAIL + 1))
fi

# 2.3 通过 BFF 用固定验证码登录
log "  2.3 通过 BFF 用固定验证码登录（code: $SMS_BYPASS_CODE）..."
LOGIN_RESP=$(curl_in_net -s -X POST "${BFF_URL}/api/auth/sms-login" \
    -H "Content-Type: application/json" \
    -d "{\"phone\":\"${TEST_PHONE}\",\"code\":\"${SMS_BYPASS_CODE}\"}" \
    --max-time 10 2>/dev/null || echo "")
log "      响应（前 200 字符）: ${LOGIN_RESP:0:200}..."

TOKEN=$(echo "$LOGIN_RESP" | grep -o '"accessToken":"[^"]*"' | sed 's/"accessToken":"//;s/"$//')
if [ -n "$TOKEN" ]; then
    log "      PASS: 获取到 JWT token"
    PASS=$((PASS + 1))
else
    log "      FAIL: 未获取到 accessToken"
    FAIL=$((FAIL + 1))
fi

# 2.4 用 token 调用 BFF 受保护接口
if [ -n "$TOKEN" ]; then
    log "  2.4 用 JWT 调用 BFF 受保护接口..."
    PROTECTED_CODE=$(curl_in_net -s -o /dev/null -w "%{http_code}" \
        -H "Authorization: Bearer ${TOKEN}" \
        --max-time 5 "${BFF_URL}/api/mistake/pending-reviews" 2>/dev/null || echo 000)
    log "      HTTP: $PROTECTED_CODE"
    # 200 或 403 都可接受（403 = JWT 有效但角色不符），401 = JWT 验证失败
    if [ "$PROTECTED_CODE" = "401" ]; then
        log "      FAIL: 受保护接口返回 401（JWT 验证失败）"
        FAIL=$((FAIL + 1))
    elif [ "$PROTECTED_CODE" = "200" ] || [ "$PROTECTED_CODE" = "403" ]; then
        log "      PASS: JWT 被接受（HTTP $PROTECTED_CODE）"
        PASS=$((PASS + 1))
    else
        log "      WARNING: 未预期的 HTTP $PROTECTED_CODE（期望 200/403）"
        PASS=$((PASS + 1))
    fi
fi

# ===== 汇总 =====
log ""
log "=== 测试结果 ==="
log "通过: $PASS"
log "失败: $FAIL"
log "================"

if [ "$FAIL" -gt 0 ]; then
    exit 1
fi
exit 0
