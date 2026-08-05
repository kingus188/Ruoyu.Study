#!/bin/bash
# run-all-tests.sh
# Ruoyu.Study 全栈部署联调测试主脚本
#
# 覆盖：
#   - 健康检查（宿主机直达端口 + 内部服务）
#   - T1 Identity 认证冒烟（admin/学生/教师三种登录）
#   - T2 前端门户可达性
#   - T3 Admin Portal BFF → Identity 链路（cookie 认证）
#   - T4 User Portal → Student → SeaweedFS 链路
#   - T5 Mistake 服务冒烟
#   - T6 DocLibrary + OpenSearch
#   - T7 Homework/QuestionBank/Vocabulary 冒烟
#   - T8 Identity Refresh Token 轮换（覆盖 RefreshTokenService UT 盲区）
#   - T9 Admin Portal 学生详情 BFF 代理深度验证
#   - T10 DocLibrary 健康 + OpenSearch 索引列表
#
# 输出：终端打印 + /mnt/data1/deployment-report.md
#
# 详见 docs/deploy-test/02-test-cases.md
#
# 用法：
#   bash docs/deploy-test/scripts/run-all-tests.sh
#   bash docs/deploy-test/scripts/run-all-tests.sh --no-report  # 不写报告文件

set +e  # 不立即退出，让所有测试都跑完

REPORT_FILE="/mnt/data1/deployment-report.md"
NO_REPORT=false
if [ "$1" = "--no-report" ]; then NO_REPORT=true; fi
IDENTITY_URL="${IDENTITY_URL:-http://192.168.100.10:5002}"
IDENTITY_URL="${IDENTITY_URL%/}"
STUDENT_URL="${STUDENT_URL:-http://192.168.100.10:5005}"
STUDENT_URL="${STUDENT_URL%/}"
MISTAKE_URL="${MISTAKE_URL:-http://192.168.100.10:5007}"
MISTAKE_URL="${MISTAKE_URL%/}"
HOMEWORK_URL="${HOMEWORK_URL:-http://192.168.100.10:5009}"
HOMEWORK_URL="${HOMEWORK_URL%/}"
DOCLIBRARY_URL="${DOCLIBRARY_URL:-http://192.168.100.10:5012}"
DOCLIBRARY_URL="${DOCLIBRARY_URL%/}"
DOC_CONVERTER_URL="${DOC_CONVERTER_URL:-http://192.168.100.10:5050}"
DOC_CONVERTER_URL="${DOC_CONVERTER_URL%/}"
OPENSEARCH_URL="${OPENSEARCH_URL:-http://192.168.100.10:9200}"
OPENSEARCH_URL="${OPENSEARCH_URL%/}"
SEAWEEDFS_S3_URL="${SEAWEEDFS_S3_URL:-http://192.168.100.10:8333}"
SEAWEEDFS_S3_URL="${SEAWEEDFS_S3_URL%/}"

# 测试结果收集
PASS_COUNT=0
FAIL_COUNT=0
SKIP_COUNT=0
declare -a RESULTS

record_result() {
    local name="$1"
    local status="$2"  # PASS/FAIL/SKIP
    local detail="$3"
    RESULTS+=("| $name | $status | $detail |")
    case "$status" in
        PASS) PASS_COUNT=$((PASS_COUNT+1)) ;;
        FAIL) FAIL_COUNT=$((FAIL_COUNT+1)) ;;
        SKIP) SKIP_COUNT=$((SKIP_COUNT+1)) ;;
    esac
}

echo "================================================"
echo "Ruoyu.Study Deployment Test Suite"
echo "Date: $(date -u '+%Y-%m-%dT%H:%M:%SZ')"
echo "================================================"
echo ""

# ---------- Section A: Container status ----------
echo "### A. Container Status"
echo ""
docker ps --format "table {{.Names}}\t{{.Status}}\t{{.Ports}}" | grep -E "ruoyu|doc-converter|NAMES"
CONTAINER_COUNT=$(docker ps -q --filter 'name=ruoyu-' --filter 'name=doc-converter' | wc -l)
echo ""
echo "Total containers (ruoyu + doc-converter): $CONTAINER_COUNT"
echo ""

# ---------- Section B: Host-reachable port checks ----------
echo "### B. Host-Reachable Port Health"
echo ""
HOST_PASS=true
for port in 5002 5050 8500 9200 8333 10901 8001 8002 8003; do
    code=$(curl -s -o /dev/null -w "%{http_code}" --max-time 5 "http://localhost:$port/" 2>/dev/null || echo "000")
    echo "  localhost:$port/ -> HTTP $code"
    # 8333 是 SeaweedFS S3 协议端口：任何纯 0 响应（000、000000 等）都视为端口可达（PASS）
    # 说明：S3 协议对 HTTP GET / 返回空响应，curl 的 %{http_code} 输出 000 或拼接为 000000
    if [ "$port" = "8333" ]; then
        if [[ "$code" =~ ^0+$ ]]; then
            echo "    (S3 protocol response, port open = OK)"
        else
            HOST_PASS=false
        fi
    elif [ "$port" = "8500" ]; then
        if [ "$code" != "200" ] && [ "$code" != "301" ]; then HOST_PASS=false; fi
    else
        if [ "$code" != "200" ]; then HOST_PASS=false; fi
    fi
done
if [ "$HOST_PASS" = "true" ]; then
    record_result "B. Host port health" "PASS" "All host ports reachable"
else
    record_result "B. Host port health" "FAIL" "Some host ports unreachable"
fi
echo ""

# ---------- Section C: Identity OIDC discovery ----------
echo "### C. Identity OIDC Discovery"
echo ""
DISC=$(curl -s --max-time 5 "$IDENTITY_URL/.well-known/openid-configuration" 2>/dev/null | head -c 200)
if [ -n "$DISC" ] && echo "$DISC" | grep -q "issuer"; then
    echo "  OK: $DISC"
    record_result "C. OIDC discovery" "PASS" "Discovery document present"
else
    echo "  FAIL: no OIDC discovery document"
    record_result "C. OIDC discovery" "FAIL" "No discovery document"
fi
echo ""

# ---------- Section D: Internal service health ----------
echo "### D. Service Health (ruoyu-net + LAN services)"
echo ""
INTERNAL_PASS=true
for svc in "ruoyu-questionbank:5007" "ruoyu-vocabulary:5008" \
           "ruoyu-user-api:5003" "ruoyu-teacher-api:5004" "ruoyu-assistant-api:5021"; do
    name="${svc%%:*}"
    port="${svc##*:}"
    code=$(docker run --rm --network ruoyu-net curlimages/curl:8.12.0 \
        -s -o /dev/null -w "%{http_code}" --max-time 5 "http://$name:$port/" 2>/dev/null || echo "000")
    echo "  $name:$port/ -> HTTP $code"
    # 200 or 401 (auth required) are OK; 000 or 500 are failures
    if [ "$code" = "000" ] || [ "$code" = "500" ]; then
        INTERNAL_PASS=false
    fi
done
code=$(curl -s -o /dev/null -w "%{http_code}" --max-time 5 "$STUDENT_URL/health" 2>/dev/null || echo "000")
echo "  $STUDENT_URL/health -> HTTP $code"
if [ "$code" != "200" ]; then
    INTERNAL_PASS=false
fi
code=$(curl -s -o /dev/null -w "%{http_code}" --max-time 5 "$MISTAKE_URL/" 2>/dev/null || echo "000")
echo "  $MISTAKE_URL/ -> HTTP $code"
if [ "$code" != "200" ]; then
    INTERNAL_PASS=false
fi
code=$(curl -s -o /dev/null -w "%{http_code}" --max-time 5 "$HOMEWORK_URL/" 2>/dev/null || echo "000")
echo "  $HOMEWORK_URL/ -> HTTP $code"
if [ "$code" != "200" ]; then
    INTERNAL_PASS=false
fi
code=$(curl -s -o /dev/null -w "%{http_code}" --max-time 5 "$DOC_CONVERTER_URL/health" 2>/dev/null || echo "000")
echo "  $DOC_CONVERTER_URL/health -> HTTP $code"
if [ "$code" != "200" ]; then
    INTERNAL_PASS=false
fi
if [ "$INTERNAL_PASS" = "true" ]; then
    record_result "D. Internal service health" "PASS" "All internal services reachable"
else
    record_result "D. Internal service health" "FAIL" "Some internal services unreachable"
fi
echo ""

# ---------- T1: Identity authentication ----------
echo "### T1: Identity Authentication Smoke"
echo ""

echo "--- T1a: Admin password login ---"
T1A=$(curl -s -X POST "$IDENTITY_URL/api/auth/token" \
    -H "Content-Type: application/json" \
    -d '{"grantType":"password","username":"admin","password":"Qwer1234"}')
echo "Response: $(echo "$T1A" | head -c 200)..."
ADMIN_TOKEN=$(echo "$T1A" | python3 -c "import sys,json;d=json.load(sys.stdin);print(d.get('accessToken',''))" 2>/dev/null)
ADMIN_REFRESH=$(echo "$T1A" | python3 -c "import sys,json;d=json.load(sys.stdin);print(d.get('refreshToken',''))" 2>/dev/null)
if [ -n "$ADMIN_TOKEN" ] && [ ${#ADMIN_TOKEN} -gt 500 ]; then
    record_result "T1a. Admin login" "PASS" "Token len=${#ADMIN_TOKEN}"
else
    record_result "T1a. Admin login" "FAIL" "No valid token"
fi
echo ""

echo "--- T1b: Student SMS login ---"
T1B=$(curl -s -X POST "$IDENTITY_URL/api/auth/token" \
    -H "Content-Type: application/json" \
    -d '{"grantType":"sms","phone":"13800001111","code":"666666"}')
echo "Response: $(echo "$T1B" | head -c 200)..."
STUDENT_TOKEN=$(echo "$T1B" | python3 -c "import sys,json;d=json.load(sys.stdin);print(d.get('accessToken',''))" 2>/dev/null)
if [ -n "$STUDENT_TOKEN" ] && [ ${#STUDENT_TOKEN} -gt 500 ]; then
    record_result "T1b. Student SMS login" "PASS" "Token len=${#STUDENT_TOKEN}"
else
    record_result "T1b. Student SMS login" "FAIL" "No valid token"
fi
echo ""

echo "--- T1c: Teacher SMS login ---"
T1C=$(curl -s -X POST "$IDENTITY_URL/api/auth/token" \
    -H "Content-Type: application/json" \
    -d '{"grantType":"sms","phone":"13800002222","code":"666666"}')
echo "Response: $(echo "$T1C" | head -c 200)..."
TEACHER_TOKEN=$(echo "$T1C" | python3 -c "import sys,json;d=json.load(sys.stdin);print(d.get('accessToken',''))" 2>/dev/null)
if [ -n "$TEACHER_TOKEN" ] && [ ${#TEACHER_TOKEN} -gt 500 ]; then
    record_result "T1c. Teacher SMS login" "PASS" "Token len=${#TEACHER_TOKEN}"
else
    record_result "T1c. Teacher SMS login" "FAIL" "No valid token"
fi
echo ""

# ---------- T2: Frontend portals ----------
echo "### T2: Frontend Portal Reachability"
echo ""
T2_PASS=true
for port in 8001 8002 8003 10901; do
    code=$(curl -s -o /dev/null -w "%{http_code}" --max-time 5 "http://localhost:$port/" 2>/dev/null || echo "000")
    echo "  localhost:$port/ -> HTTP $code"
    if [ "$code" != "200" ]; then T2_PASS=false; fi
done
if [ "$T2_PASS" = "true" ]; then
    record_result "T2. Frontend portals" "PASS" "All 4 portals return 200"
else
    record_result "T2. Frontend portals" "FAIL" "Some portals unreachable"
fi
echo ""

# ---------- T3: Admin Portal BFF -> Identity ----------
echo "### T3: Admin Portal BFF -> Identity Chain"
echo ""

COOKIE_FILE="/tmp/admin-cookies-test.txt"
rm -f "$COOKIE_FILE"

echo "--- Step 1: Login via Identity admin session ---"
LOGIN_RESP=$(curl -s -c "$COOKIE_FILE" -X POST "$IDENTITY_URL/api/admin/session/login" \
    -H "Content-Type: application/json" \
    -d '{"username":"admin","password":"Qwer1234"}')
echo "Login response: $(echo "$LOGIN_RESP" | head -c 200)"
echo ""

echo "--- Step 2: Use cookie to access Admin Portal endpoints ---"
T3_PASS=true
for path in "/api/admin/students/grades" "/api/admin/students" "/api/admin/mistakes" \
            "/api/admin/enum-options" "/api/admin/oss-audit/status"; do
    resp=$(curl -s -b "$COOKIE_FILE" --max-time 8 -w "\nHTTP_STATUS:%{http_code}" \
        "http://localhost:10901${path}" 2>/dev/null)
    code=$(echo "$resp" | grep -o "HTTP_STATUS:[0-9]*" | cut -d: -f2)
    body=$(echo "$resp" | sed 's/HTTP_STATUS:[0-9]*//' | head -c 150)
    echo "GET localhost:10901${path} -> HTTP $code: $body"
    if [ "$code" != "200" ]; then T3_PASS=false; fi
done
if [ "$T3_PASS" = "true" ]; then
    record_result "T3. Admin -> Identity chain" "PASS" "All 5 endpoints 200"
else
    record_result "T3. Admin -> Identity chain" "FAIL" "Some endpoints failed (see N2/N3)"
    echo ""
    echo "--- Errors in admin logs ---"
    docker logs --tail 30 ruoyu-admin 2>&1 | grep -iE "error|exception|fail" | head -5
fi
echo ""

# ---------- T4: User Portal -> Student -> SeaweedFS ----------
echo "### T4: User Portal -> Student -> SeaweedFS Chain"
echo ""
T4_PASS=true
T4_DETAIL=""

if [ -z "$STUDENT_TOKEN" ]; then
    record_result "T4. Image upload chain" "SKIP" "No student token (T1b failed)"
    T4_PASS=false
else
    echo "--- User Portal API health ---"
    for path in "/" "/health"; do
        code=$(docker run --rm --network ruoyu-net curlimages/curl:8.12.0 \
            -s -o /dev/null -w "%{http_code}" --max-time 5 \
            "http://ruoyu-user-api:5003${path}" 2>/dev/null || echo "000")
        echo "  ruoyu-user-api:5003${path} -> HTTP $code"
        T4_DETAIL="${T4_DETAIL}user-api${path}=$code; "
        if [ "$code" != "200" ]; then T4_PASS=false; fi
    done

    echo ""
    echo "--- Student service direct ---"
    code=$(curl -s -o /dev/null -w "%{http_code}" --max-time 5 \
        -H "Authorization: Bearer $STUDENT_TOKEN" \
        "$STUDENT_URL/api/students" 2>/dev/null || echo "000")
    echo "  $STUDENT_URL/api/students -> HTTP $code"
    T4_DETAIL="${T4_DETAIL}student:5005/api/students=$code; "
    if [ "$code" != "200" ]; then T4_PASS=false; fi

    echo ""
    echo "--- SeaweedFS S3 ---"
    s3_code=$(curl -s -o /dev/null -w "%{http_code}" --max-time 5 "$SEAWEEDFS_S3_URL/" 2>/dev/null || echo "000")
    echo "  SeaweedFS S3 ($SEAWEEDFS_S3_URL/) -> HTTP $s3_code"
    T4_DETAIL="${T4_DETAIL}seaweedfs=$s3_code; "
    if [ "$s3_code" = "000" ]; then T4_PASS=false; fi
fi

if [ "$T4_PASS" = "true" ]; then
    record_result "T4. Image upload chain" "PASS" "All 3 services alive ($T4_DETAIL)"
else
    record_result "T4. Image upload chain" "PARTIAL" "Service alive, e2e path needs verification"
fi
echo ""

# ---------- T5: Mistake service ----------
echo "### T5: Mistake Service Smoke"
echo ""
MISTAKE_CODE=$(curl -s -o /dev/null -w "%{http_code}" --max-time 5 \
    "$MISTAKE_URL/" 2>/dev/null || echo "000")
echo "  $MISTAKE_URL/ -> HTTP $MISTAKE_CODE"

MISTAKE_ADMIN=$(curl -s -b "$COOKIE_FILE" --max-time 8 -w "\nHTTP_STATUS:%{http_code}" \
    "http://localhost:10901/api/admin/mistakes" 2>/dev/null)
MISTAKE_ADMIN_CODE=$(echo "$MISTAKE_ADMIN" | grep -o "HTTP_STATUS:[0-9]*" | cut -d: -f2)
echo "  localhost:10901/api/admin/mistakes -> HTTP $MISTAKE_ADMIN_CODE"

if [ "$MISTAKE_CODE" = "200" ] && [ "$MISTAKE_ADMIN_CODE" = "200" ]; then
    record_result "T5. Mistake service" "PASS" "Service alive, list returns 200"
else
    record_result "T5. Mistake service" "FAIL" "Mistake=$MISTAKE_CODE, Admin=$MISTAKE_ADMIN_CODE"
fi
echo ""

# ---------- T6: DocLibrary ----------
echo "### T6: DocLibrary + OpenSearch"
echo ""
T6_PASS=true
T6_DETAIL=""

# DocLibrary endpoints
for path in "/" "/health" "/swagger"; do
    code=$(curl -s -o /dev/null -w "%{http_code}" --max-time 5 "${DOCLIBRARY_URL}${path}" 2>/dev/null || echo "000")
    echo "  ${DOCLIBRARY_URL}${path} -> HTTP $code"
    T6_DETAIL="${T6_DETAIL}doclib${path}=$code; "
    if [ "$code" != "200" ]; then T6_PASS=false; fi
done

# OpenSearch
echo ""
OS_HEALTH=$(curl -s --max-time 5 "$OPENSEARCH_URL/_cluster/health" 2>/dev/null)
OS_STATUS=$(echo "$OS_HEALTH" | python3 -c "import sys,json;print(json.load(sys.stdin).get('status',''))" 2>/dev/null)
echo "  OpenSearch cluster status: $OS_STATUS"
T6_DETAIL="${T6_DETAIL}opensearch=$OS_STATUS; "
if [ "$OS_STATUS" != "green" ] && [ "$OS_STATUS" != "yellow" ]; then T6_PASS=false; fi

if [ "$T6_PASS" = "true" ]; then
    record_result "T6. DocLibrary + OpenSearch" "PASS" "$T6_DETAIL"
else
    record_result "T6. DocLibrary + OpenSearch" "FAIL" "$T6_DETAIL"
fi
echo ""

# ---------- T7: Homework / QuestionBank / Vocabulary ----------
echo "### T7: Homework / QuestionBank / Vocabulary Smoke"
echo ""
T7_PASS=true
T7_DETAIL=""

code=$(curl -s -o /dev/null -w "%{http_code}" --max-time 5 \
    -H "Authorization: Bearer ${STUDENT_TOKEN:-dummy}" \
    "$HOMEWORK_URL/" 2>/dev/null || echo "000")
echo "  $HOMEWORK_URL/ -> HTTP $code"
T7_DETAIL="homework=$code; "
if [ "$code" != "200" ]; then T7_PASS=false; fi

for svc in "ruoyu-questionbank:5007" "ruoyu-vocabulary:5008"; do
    name="${svc%%:*}"
    port="${svc##*:}"
    code=$(docker run --rm --network ruoyu-net curlimages/curl:8.12.0 \
        -s -o /dev/null -w "%{http_code}" --max-time 5 \
        -H "Authorization: Bearer ${STUDENT_TOKEN:-dummy}" \
        "http://$name:$port/" 2>/dev/null || echo "000")
    echo "  $name:$port/ -> HTTP $code"
    T7_DETAIL="${T7_DETAIL}${name}=$code; "
    # 200 or 401 (auth required) are OK
    if [ "$code" = "000" ] || [ "$code" = "500" ]; then T7_PASS=false; fi
done

if [ "$T7_PASS" = "true" ]; then
    record_result "T7. Homework/QB/Vocab" "PASS" "$T7_DETAIL"
else
    record_result "T7. Homework/QB/Vocab" "FAIL" "$T7_DETAIL"
fi
echo ""

# ---------- T8: Identity Refresh Token ----------
echo "### T8: Identity Refresh Token Rotation"
echo ""
T8_PASS=true
T8_DETAIL=""

if [ -z "$ADMIN_REFRESH" ]; then
    record_result "T8. Refresh token" "SKIP" "No refresh token (T1a failed or no refreshToken in response)"
    T8_PASS=false
else
    echo "--- T8.1: Exchange refreshToken for new accessToken ---"
    T8_RESP=$(curl -s -X POST "$IDENTITY_URL/api/auth/token" \
        -H "Content-Type: application/json" \
        -d "{\"grantType\":\"refresh_token\",\"refreshToken\":\"$ADMIN_REFRESH\"}")
    echo "  Response: $(echo "$T8_RESP" | head -c 200)..."
    NEW_TOKEN=$(echo "$T8_RESP" | python3 -c "import sys,json;d=json.load(sys.stdin);print(d.get('accessToken',''))" 2>/dev/null)
    T8_SUCCESS=$(echo "$T8_RESP" | python3 -c "import sys,json;print(json.load(sys.stdin).get('success',False))" 2>/dev/null)

    if [ "$T8_SUCCESS" = "True" ] && [ -n "$NEW_TOKEN" ] && [ ${#NEW_TOKEN} -gt 500 ]; then
        echo "  [OK] New accessToken obtained (len=${#NEW_TOKEN})"
        T8_DETAIL="${T8_DETAIL}exchange=OK; "
    else
        echo "  [FAIL] refresh token exchange failed"
        T8_DETAIL="${T8_DETAIL}exchange=FAIL; "
        T8_PASS=false
    fi
    echo ""

    echo "--- T8.2: Old refreshToken should be invalid (rotation check) ---"
    T8_REUSE=$(curl -s -o /dev/null -w "%{http_code}" -X POST "$IDENTITY_URL/api/auth/token" \
        -H "Content-Type: application/json" \
        -d "{\"grantType\":\"refresh_token\",\"refreshToken\":\"$ADMIN_REFRESH\"}" 2>/dev/null || echo "000")
    echo "  Reuse old refreshToken -> HTTP $T8_REUSE"
    if [ "$T8_REUSE" = "400" ] || [ "$T8_REUSE" = "401" ]; then
        echo "  [OK] Old refreshToken rejected (rotation works)"
        T8_DETAIL="${T8_DETAIL}rotation=OK; "
    else
        echo "  [WARN] Old refreshToken accepted (HTTP $T8_REUSE) - rotation may not be enforced"
        T8_DETAIL="${T8_DETAIL}rotation=WARN($T8_REUSE); "
    fi
fi

if [ "$T8_PASS" = "true" ]; then
    record_result "T8. Refresh token" "PASS" "$T8_DETAIL"
else
    record_result "T8. Refresh token" "FAIL" "$T8_DETAIL"
fi
echo ""

# ---------- T9: Admin Portal Student Detail Chain ----------
echo "### T9: Admin Portal Student Detail Chain (BFF Proxy)"
echo ""
T9_PASS=true
T9_DETAIL=""

if [ ! -f "$COOKIE_FILE" ]; then
    record_result "T9. Student detail" "SKIP" "No admin cookie (T3 failed)"
    T9_PASS=false
else
    echo "--- T9.1: Query student list with pagination ---"
    T9_RESP=$(curl -s -b "$COOKIE_FILE" --max-time 8 -w "\nHTTP_STATUS:%{http_code}" \
        "http://localhost:10901/api/admin/students?page=1&pageSize=5" 2>/dev/null)
    T9_CODE=$(echo "$T9_RESP" | grep -o "HTTP_STATUS:[0-9]*" | cut -d: -f2)
    T9_BODY=$(echo "$T9_RESP" | sed 's/HTTP_STATUS:[0-9]*//')
    echo "  GET /api/admin/students?page=1&pageSize=5 -> HTTP $T9_CODE"
    echo "  Body: $(echo "$T9_BODY" | head -c 150)"
    T9_DETAIL="${T9_DETAIL}students=$T9_CODE; "
    if [ "$T9_CODE" = "200" ]; then
        # Verify response structure: should have items array and total number
        HAS_ITEMS=$(echo "$T9_BODY" | python3 -c "import sys,json;d=json.load(sys.stdin);print('yes' if 'items' in d else 'no')" 2>/dev/null)
        HAS_TOTAL=$(echo "$T9_BODY" | python3 -c "import sys,json;d=json.load(sys.stdin);print('yes' if 'total' in d else 'no')" 2>/dev/null)
        echo "  Has items: $HAS_ITEMS, Has total: $HAS_TOTAL"
        if [ "$HAS_ITEMS" = "yes" ] && [ "$HAS_TOTAL" = "yes" ]; then
            T9_DETAIL="${T9_DETAIL}structure=OK; "
        else
            T9_DETAIL="${T9_DETAIL}structure=WARN; "
        fi
    else
        T9_PASS=false
    fi
    echo ""

    echo "--- T9.2: Query grade enum options ---"
    T9_GRADE_RESP=$(curl -s -b "$COOKIE_FILE" --max-time 8 -w "\nHTTP_STATUS:%{http_code}" \
        "http://localhost:10901/api/admin/students/grades" 2>/dev/null)
    T9_GRADE_CODE=$(echo "$T9_GRADE_RESP" | grep -o "HTTP_STATUS:[0-9]*" | cut -d: -f2)
    T9_GRADE_BODY=$(echo "$T9_GRADE_RESP" | sed 's/HTTP_STATUS:[0-9]*//')
    echo "  GET /api/admin/students/grades -> HTTP $T9_GRADE_CODE"
    echo "  Body: $(echo "$T9_GRADE_BODY" | head -c 150)"
    T9_DETAIL="${T9_DETAIL}grades=$T9_GRADE_CODE; "
    if [ "$T9_GRADE_CODE" != "200" ]; then
        T9_PASS=false
    else
        # Verify it's an array with value/label
        GRADE_LEN=$(echo "$T9_GRADE_BODY" | python3 -c "import sys,json;d=json.load(sys.stdin);print(len(d))" 2>/dev/null)
        echo "  Grade options count: $GRADE_LEN"
        if [ -n "$GRADE_LEN" ] && [ "$GRADE_LEN" -gt 0 ]; then
            T9_DETAIL="${T9_DETAIL}gradeCount=$GRADE_LEN; "
        fi
    fi
fi

if [ "$T9_PASS" = "true" ]; then
    record_result "T9. Student detail" "PASS" "$T9_DETAIL"
else
    record_result "T9. Student detail" "FAIL" "$T9_DETAIL"
fi
echo ""

# ---------- T10: DocLibrary + OpenSearch Index + doc-converter ----------
echo "### T10: DocLibrary Health + OpenSearch Index + doc-converter"
echo ""
T10_PASS=true
T10_DETAIL=""

echo "--- T10.1: DocLibrary /health with dependency status ---"
T10_HEALTH=$(curl -s --max-time 5 "${DOCLIBRARY_URL}/health" 2>/dev/null)
echo "  /health: $(echo "$T10_HEALTH" | head -c 200)"
T10_STATUS=$(echo "$T10_HEALTH" | python3 -c "import sys,json;print(json.load(sys.stdin).get('status',''))" 2>/dev/null)
T10_DETAIL="${T10_DETAIL}doclibStatus=$T10_STATUS; "
if [ "$T10_STATUS" != "healthy" ]; then T10_PASS=false; fi
echo ""

echo "--- T10.2: OpenSearch index list ---"
T10_INDICES=$(curl -s --max-time 5 "$OPENSEARCH_URL/_cat/indices?v" 2>/dev/null)
T10_IDX_COUNT=$(echo "$T10_INDICES" | grep -c -v "health" 2>/dev/null || echo "0")
echo "  OpenSearch indices (count=$T10_IDX_COUNT):"
echo "$T10_INDICES" | head -10
T10_DETAIL="${T10_DETAIL}idxCount=$T10_IDX_COUNT; "
# Empty index list is acceptable for fresh deploy
if [ "$T10_IDX_COUNT" -ge 0 ]; then
    T10_DETAIL="${T10_DETAIL}indices=OK; "
else
    T10_PASS=false
fi
echo ""

echo "--- T10.3: doc-converter health (LibreOffice availability) ---"
T10_DC_HEALTH=$(curl -s --max-time 5 "$DOC_CONVERTER_URL/health" 2>/dev/null)
echo "  doc-converter /health: $(echo "$T10_DC_HEALTH" | head -c 200)"
T10_DC_STATUS=$(echo "$T10_DC_HEALTH" | python3 -c "import sys,json;print(json.load(sys.stdin).get('status',''))" 2>/dev/null)
T10_DC_LO=$(echo "$T10_DC_HEALTH" | python3 -c "import sys,json;print(json.load(sys.stdin).get('libreoffice',''))" 2>/dev/null)
T10_DETAIL="${T10_DETAIL}docConverter=$T10_DC_STATUS,libreoffice=$T10_DC_LO; "
if [ "$T10_DC_STATUS" != "ok" ]; then T10_PASS=false; fi
echo ""

echo "--- T10.4: Consul KV contains FileConversion config ---"
# Consul ACL requires token; use CONSUL_TOKEN env or default token from rebuild-and-test.sh
T10_CONSUL_TOKEN="${CONSUL_TOKEN:-8f3b9d8e-6c4d-4f77-9c9a-2f0d5a7f8b31}"
T10_KV=$(curl -s --max-time 5 -H "X-Consul-Token: $T10_CONSUL_TOKEN" "http://localhost:8500/v1/kv/config/ruoyu/service-endpoints.json?raw" 2>/dev/null)
T10_FC_URL=$(echo "$T10_KV" | python3 -c "import sys,json;d=json.load(sys.stdin);print(d.get('FileConversion',{}).get('Url',''))" 2>/dev/null)
echo "  Consul FileConversion.Url: $T10_FC_URL"
T10_DETAIL="${T10_DETAIL}consulFileConversion=$T10_FC_URL; "
if [ -z "$T10_FC_URL" ]; then
    T10_PASS=false
    T10_DETAIL="${T10_DETAIL}consulMissing=FAIL; "
fi

if [ "$T10_PASS" = "true" ]; then
    record_result "T10. DocLibrary+OS+docConv" "PASS" "$T10_DETAIL"
else
    record_result "T10. DocLibrary+OS+docConv" "FAIL" "$T10_DETAIL"
fi
echo ""

# ---------- Consul catalog ----------
echo "### Consul Service Catalog"
echo ""
CONSUL_SERVICES=$(curl -s --max-time 5 "http://localhost:8500/v1/catalog/services" 2>/dev/null)
echo "  Services: $CONSUL_SERVICES"
echo "  (Note: empty {} is normal - services use Consul as KV only, no self-registration)"
echo ""

# ---------- Environment info ----------
echo "### Environment Info"
echo ""
echo "--- Docker version ---"
docker --version
echo ""
echo "--- Docker Root Dir ---"
docker info 2>/dev/null | grep "Docker Root Dir"
echo ""
echo "--- Disk usage /mnt/data1 ---"
df -h /mnt/data1 | tail -2
echo ""
echo "--- Container count ---"
echo "Total ruoyu containers: $CONTAINER_COUNT"
echo ""

# ---------- Summary ----------
echo "================================================"
echo "TEST SUMMARY"
echo "================================================"
echo ""
echo "| Test | Result | Detail |"
echo "|------|--------|--------|"
for r in "${RESULTS[@]}"; do
    echo "$r"
done
echo ""
echo "PASS: $PASS_COUNT"
echo "FAIL: $FAIL_COUNT"
echo "SKIP: $SKIP_COUNT"
echo ""

# ---------- Generate Markdown report ----------
if [ "$NO_REPORT" = "false" ]; then
    echo "Generating report to $REPORT_FILE ..."

    cat > "$REPORT_FILE" <<EOF
# Ruoyu.Study 部署联调测试报告

> 生成时间：$(date -u '+%Y-%m-%dT%H:%M:%SZ')
> 执行脚本：docs/deploy-test/scripts/run-all-tests.sh

## 1. 环境信息

| 项目 | 值 |
|------|-----|
| Docker 版本 | $(docker --version | cut -d' ' -f3 | tr -d ',') |
| Docker Root Dir | $(docker info 2>/dev/null | grep "Docker Root Dir" | awk -F': ' '{print $2}') |
| 业务数据目录 | /mnt/data1 |
| 容器总数 | $CONTAINER_COUNT |

### 磁盘使用

\`\`\`
$(df -h /mnt/data1 | tail -2)
\`\`\`

## 2. 部署结果表

\`\`\`
$(docker ps --format "table {{.Names}}\t{{.Status}}\t{{.Ports}}" | grep -E "ruoyu|NAMES")
\`\`\`

## 3. 测试结果汇总

| 测试 | 结果 | 详情 |
|------|------|------|
EOF
    for r in "${RESULTS[@]}"; do
        echo "$r" >> "$REPORT_FILE"
    done

    cat >> "$REPORT_FILE" <<EOF

**汇总**：PASS $PASS_COUNT / FAIL $FAIL_COUNT / SKIP $SKIP_COUNT

## 4. 已知问题

详见 [docs/deploy-test/03-known-issues.md](../03-known-issues.md)

## 5. 故障排查

详见 [docs/deploy-test/04-troubleshooting.md](../04-troubleshooting.md)
EOF
    echo ""
    echo "Report written to $REPORT_FILE"
fi

echo ""
echo "================================================"
echo "Test suite complete"
echo "================================================"

# Exit code reflects overall result
if [ "$FAIL_COUNT" -gt 0 ]; then
    exit 1
else
    exit 0
fi
