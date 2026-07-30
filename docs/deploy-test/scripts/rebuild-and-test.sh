#!/bin/bash
# rebuild-and-test.sh
# 一键重建镜像 + 重启服务 + 联调测试
#
# 设计原则：
#   - 充分利用现有的 script/build-script/00-all.build.sh 和各 start.sh
#   - 不重新实现 build/start 逻辑，只做串联编排
#   - 每次执行都重建所有镜像（强制要求）
#
# 执行顺序：
#   1. 停止并清理所有业务容器（保留基础设施）
#   2. 调用 00-all.build.sh 重建所有镜像
#   3. 按依赖顺序调用各 start.sh 启动服务（服务自身负责建表/迁移）
#   4. 执行 run-all-tests.sh 跑 T1-T7
#
# 注：N3/N6 已通过代码修复解决
#   - N3：Admin Portal Program.cs 已补全 OssAuditRecords 建表 case
#   - N6：DatabaseInitializer.cs 已按 FK 依赖关系拓扑排序建表
# 不再需要 init-db-tables.sh 兜底脚本。
#
# 详见 docs/deploy-test/01-runbook.md

set -e

# 项目根目录（脚本从 docs/deploy-test/scripts/ 调用）
REPO_ROOT="$( cd "$( dirname "${BASH_SOURCE[0]}" )/../../.." && pwd )"
SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IDENTITY_REPO_DIR="${IDENTITY_REPO_DIR:-$(cd "$REPO_ROOT/.." && pwd)/QuantumZhou.Identity}"

cd "$REPO_ROOT"

echo "================================================"
echo "Ruoyu.Study Rebuild + Test Pipeline"
echo "Date: $(date -u '+%Y-%m-%dT%H:%M:%SZ')"
echo "Repo: $REPO_ROOT"
echo "================================================"
echo ""

# ---------- Phase 0: 环境前置检查 ----------
echo "### Phase 0: 环境前置检查"
echo ""

# 0.1 确认代码位置
if [ ! -f "$REPO_ROOT/PROJECT.md" ]; then
    echo "FAIL: PROJECT.md not found at $REPO_ROOT"
    echo "      请确认在 Ruoyu.Study 仓库根目录执行"
    exit 1
fi
echo "  [OK] 代码位置: $REPO_ROOT"

if [ ! -f "$IDENTITY_REPO_DIR/build.sh" ] || [ ! -f "$IDENTITY_REPO_DIR/start.sh" ]; then
    echo "FAIL: standalone QuantumZhou.Identity repository not found at $IDENTITY_REPO_DIR"
    echo "      Clone https://github.com/philfanzhou/QuantumZhou.Identity or set IDENTITY_REPO_DIR"
    exit 1
fi
echo "  [OK] Identity 独立仓库: $IDENTITY_REPO_DIR"

# 0.2 确认 Docker 可用
if ! docker info > /dev/null 2>&1; then
    echo "FAIL: Docker not available"
    exit 1
fi
echo "  [OK] Docker: $(docker --version | cut -d' ' -f3 | tr -d ',')"

# 0.3 确认基础设施（PostgreSQL/Consul/OpenSearch/SeaweedFS）
echo ""
echo "  检查基础设施容器..."
for c in ruoyu-postgres ruoyu-consul ruoyu-opensearch ruoyu-seaweedfs; do
    if docker ps --filter "name=^/${c}$" --filter "status=running" | grep -q "$c"; then
        echo "  [OK] $c running"
    else
        echo "  [FAIL] $c not running"
        echo "         请先启动基础设施："
        echo "         cd script/env-script && ./01-postgres/start.sh && ./02-seaweedfs/start.sh && ./03-opensearch/start.sh && ./06-consul/start.sh"
        exit 1
    fi
done

# 0.4 确认 Consul Token
if [ -z "$CONSUL_TOKEN" ]; then
    echo ""
    echo "  [WARN] CONSUL_TOKEN 未设置，部分服务可能读取 Consul 配置失败"
    echo "         默认 token: 8f3b9d8e-6c4d-4f77-9c9a-2f0d5a7f8b31"
    export CONSUL_TOKEN="8f3b9d8e-6c4d-4f77-9c9a-2f0d5a7f8b31"
    echo "         已使用默认 token 继续"
fi
echo ""

# 0.5 确认业务数据库存在
echo "  确认业务数据库..."
for db in ruoyu_identity ruoyu_study_student ruoyu_study_mistake ruoyu_study_homework \
          ruoyu_study_questionbank ruoyu_study_vocabulary ruoyu_study_doclibrary \
          ruoyu_teacher ruoyu_assistant ruoyu_admin; do
    exists=$(docker exec ruoyu-postgres psql -U postgres -tAc "SELECT 1 FROM pg_database WHERE datname='$db'" 2>/dev/null || echo "")
    if [ "$exists" = "1" ]; then
        echo "  [OK] $db"
    else
        echo "  [CREATE] $db"
        docker exec -i ruoyu-postgres psql -U postgres -c "CREATE DATABASE $db" > /dev/null 2>&1 || true
    fi
done
echo ""

# ---------- Phase 1: 停止并清理所有业务容器 ----------
echo "### Phase 1: 停止并清理业务容器（保留基础设施）"
echo ""
BUSINESS_CONTAINERS=(
    ruoyu-admin ruoyu-user-web ruoyu-teacher-web ruoyu-assistant-web
    ruoyu-user-api ruoyu-teacher-api ruoyu-assistant-api
    ruoyu-vocabulary ruoyu-doclibrary ruoyu-questionbank
    ruoyu-homework ruoyu-mistake ruoyu-student ruoyu-identity
    doc-converter
)
for c in "${BUSINESS_CONTAINERS[@]}"; do
    docker stop "$c" 2>/dev/null || true
    docker rm "$c" 2>/dev/null || true
done
echo "  [OK] 业务容器已清理"
echo ""

# ---------- Phase 2: 重建所有镜像 ----------
echo "### Phase 2: 重建所有 Docker 镜像（00-all.build.sh）"
echo ""
echo "  调用：bash script/build-script/00-all.build.sh"
echo "  （此步骤耗时较长，请耐心等待）"
echo ""
echo "  注：要求当前用户在 docker 用户组中（无需 sudo）"
echo ""

bash "$REPO_ROOT/script/build-script/00-all.build.sh"

echo ""
echo "  [OK] 所有镜像构建完成"
echo "  构建独立 Identity 镜像..."
bash "$IDENTITY_REPO_DIR/build.sh"
echo "  [OK] Identity 镜像构建完成"
echo ""

# ---------- Phase 3: 按依赖顺序启动服务 ----------
echo "### Phase 3: 按依赖顺序启动服务"
echo ""

# 3.1 Identity（其他服务依赖）
echo "--- 3.1 启动 Identity ---"
bash "$IDENTITY_REPO_DIR/start.sh" &
IDENTITY_PID=$!
# Identity 的 start.sh 末尾有 docker logs -f，等 15 秒让它起来
sleep 15
kill $IDENTITY_PID 2>/dev/null || true
if docker ps --filter "name=^/ruoyu-identity$" --filter "status=running" | grep -q ruoyu-identity; then
    echo "  [OK] ruoyu-identity running"
else
    echo "  [FAIL] ruoyu-identity not running"
    docker logs --tail 20 ruoyu-identity 2>&1
    exit 1
fi
echo ""

# 3.2 doc-converter（基础服务，DocLibrary 依赖它，必须在 DocLibrary 之前启动）
echo "--- 3.2 启动 doc-converter ---"
bash "$REPO_ROOT/src/foundation/doc-converter/start.sh" &
DOC_CONV_PID=$!
sleep 8
kill $DOC_CONV_PID 2>/dev/null || true  # 杀掉 docker logs -f
if docker ps --filter "name=^/doc-converter$" --filter "status=running" | grep -q doc-converter; then
    echo "  [OK] doc-converter running"
else
    echo "  [WARN] doc-converter not running (DocLibrary PDF conversion will fail)"
    docker logs --tail 20 doc-converter 2>&1
fi
echo ""

# 3.3 Student/Mistake/Homework/QuestionBank/Vocabulary/DocLibrary
echo "--- 3.3 启动微服务 ---"
MICROSERVICES=(
    "src/services/ruoyu.student/start.sh"
    "src/services/ruoyu.mistake/start.sh"
    "src/services/ruoyu.homework/start.sh"
    "src/services/ruoyu.questionBank/start.sh"
    "src/services/ruoyu.vocabulary/start.sh"
    "src/services/ruoyu.doclibrary/start.sh"
)
for script in "${MICROSERVICES[@]}"; do
    name=$(basename "$(dirname "$script")")
    echo "  Starting $name..."
    bash "$REPO_ROOT/$script" &
    SCRIPT_PID=$!
    sleep 10
    kill $SCRIPT_PID 2>/dev/null || true  # 杀掉 docker logs -f
done
echo ""

# 3.4 BFF 门户后端 API
echo "--- 3.4 启动 BFF 门户后端 API ---"

# Teacher/Assistant Portal API 需要 Identity App 凭证（IDENTITY_APP_ID/IDENTITY_APP_SECRET）
# 自动注册 Identity App 并获取凭证
echo "  Registering Identity Apps for Teacher/Assistant Portal..."
CREDS_FILE="/tmp/portal-creds.sh"
if [ -f "$REPO_ROOT/docs/deploy-test/scripts/register-apps.sh" ]; then
    bash "$REPO_ROOT/docs/deploy-test/scripts/register-apps.sh" 2>&1 | tail -5
else
    echo "  [WARN] register-apps.sh not found, Teacher/Assistant API may fail to start"
fi
if [ -f "$CREDS_FILE" ]; then
    source "$CREDS_FILE"
    echo "  [OK] Identity App credentials loaded"
else
    echo "  [WARN] No credentials file, Teacher/Assistant API will use empty credentials"
    export IDENTITY_APP_ID_TEACHER=""
    export IDENTITY_APP_SECRET_TEACHER=""
    export IDENTITY_APP_ID_ASSISTANT=""
    export IDENTITY_APP_SECRET_ASSISTANT=""
fi
echo ""

BFF_APIS=(
    "src/teacher_portal/start-api.sh"
    "src/user_portal/start-api.sh"
    "src/assistant_portal/start-api.sh"
    "src/admin_portal/start.sh"
)
for script in "${BFF_APIS[@]}"; do
    name=$(basename "$(dirname "$script")")
    echo "  Starting $name..."
    # Teacher/Assistant Portal API 需要注入 Identity App 凭证
    if [ "$name" = "teacher_portal" ]; then
        IDENTITY_APP_ID="$IDENTITY_APP_ID_TEACHER" \
        IDENTITY_APP_SECRET="$IDENTITY_APP_SECRET_TEACHER" \
        bash "$REPO_ROOT/$script" &
    elif [ "$name" = "assistant_portal" ]; then
        IDENTITY_APP_ID="$IDENTITY_APP_ID_ASSISTANT" \
        IDENTITY_APP_SECRET="$IDENTITY_APP_SECRET_ASSISTANT" \
        bash "$REPO_ROOT/$script" &
    else
        bash "$REPO_ROOT/$script" &
    fi
    SCRIPT_PID=$!
    sleep 8
    kill $SCRIPT_PID 2>/dev/null || true
done
echo ""

# 3.5 BFF 门户前端
echo "--- 3.5 启动 BFF 门户前端 ---"
BFF_WEBS=(
    "src/teacher_portal/start-web.sh"
    "src/user_portal/start-web.sh"
    "src/assistant_portal/start-web.sh"
)
for script in "${BFF_WEBS[@]}"; do
    name=$(basename "$(dirname "$script")")
    echo "  Starting $name..."
    bash "$REPO_ROOT/$script" &
    SCRIPT_PID=$!
    sleep 3
    kill $SCRIPT_PID 2>/dev/null || true
done
echo ""

# 3.6 等待服务就绪
echo "--- 3.6 等待服务就绪（15 秒）---"
sleep 15

# 3.7 容器状态总览
echo ""
echo "--- 3.7 容器状态总览 ---"
docker ps --format "table {{.Names}}\t{{.Status}}\t{{.Ports}}" | grep -E "ruoyu|doc-converter|NAMES"
CONTAINER_COUNT=$(docker ps -q --filter 'name=ruoyu-' --filter 'name=doc-converter' | wc -l)
echo ""
echo "  Total containers (ruoyu + doc-converter): $CONTAINER_COUNT"
if [ "$CONTAINER_COUNT" -lt 19 ]; then
    echo "  [WARN] Expected at least 19 containers (18 ruoyu + 1 doc-converter), got $CONTAINER_COUNT"
    echo "         检查未启动的容器日志：docker logs <name>"
fi
echo ""

# ---------- Phase 4: 联调测试 ----------
echo "### Phase 4: 联调测试（T1-T10）"
echo ""
echo "  调用：bash docs/deploy-test/scripts/run-all-tests.sh"
bash "$SCRIPT_DIR/run-all-tests.sh"
TEST_EXIT=$?

echo ""
echo "================================================"
if [ $TEST_EXIT -eq 0 ]; then
    echo "Pipeline complete: ALL TESTS PASSED"
else
    echo "Pipeline complete: SOME TESTS FAILED (see report above)"
fi
echo "Report: /mnt/data1/deployment-report.md"
echo "================================================"

exit $TEST_EXIT
