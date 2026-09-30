#!/bin/bash
# rebuild-and-test.sh
# 一键重建镜像 + 重启服务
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
#   4. 部署完成；生产同构 E2E 另行运行 tests/e2e/run.sh
#
# 注：N3/N6 已通过代码修复解决
#   - N3：Admin Portal Program.cs 已补全 OssAuditRecords 建表 case
#     （Admin Portal 已于 ADR-0010 迁出为外部仓库 Ruoyu.Admin，该修复现位于该仓库）
#   - N6：DatabaseInitializer.cs 已按 FK 依赖关系拓扑排序建表
# 不再需要 init-db-tables.sh 兜底脚本。
#
# 详见 docs/deploy-test/01-runbook.md

set -euo pipefail

# 项目根目录（脚本从 docs/deploy-test/scripts/ 调用）
REPO_ROOT="$( cd "$( dirname "${BASH_SOURCE[0]}" )/../../.." && pwd )"
SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
SIGNACORE_IMAGE="${SIGNACORE_IMAGE:-signacore:latest}"
SIGNACORE_CONTAINER_NAME="${SIGNACORE_CONTAINER_NAME:-signacore}"
SIGNACORE_PORT="${SIGNACORE_PORT:-5002}"
SIGNACORE_READY_ATTEMPTS="${SIGNACORE_READY_ATTEMPTS:-60}"

# Admin Portal 已迁出为外部仓库 Ruoyu.Admin（ADR-0010）。本仓库不再构建其镜像，
# 直接拉取其 CI 发布到 GHCR 的官方镜像（与 StructaDoc 同一模式）；
# RUOYU_ADMIN_IMAGE 可固定具体版本或指向任意等价可拉取镜像。
RUOYU_ADMIN_IMAGE="${RUOYU_ADMIN_IMAGE:-ghcr.io/philfanzhou/ruoyu.admin:latest}"
RUOYU_ADMIN_CONTAINER_NAME="${RUOYU_ADMIN_CONTAINER_NAME:-ruoyu-admin}"
RUOYU_ADMIN_PORT="${RUOYU_ADMIN_PORT:-5020}"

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
: "${CONSUL_TOKEN:?CONSUL_TOKEN must come from deployment secrets}"
echo ""

# 0.5 确认业务数据库存在
# ruoyu_admin 的数据主责随 ADR-0010 转移到外部仓库 Ruoyu.Admin，但测试环境的
# PostgreSQL 由本脚本统一供给，建库仍在此处；表结构由 Admin 自身启动时创建。
# DocLibrary 已随 ADR-0012 迁出为外部仓库 Doctheca（数据库更名 doctheca），本脚本
# 不再供给其库或部署其容器；待 Doctheca 自身 CI 发布镜像后按外部服务方式部署。
echo "  确认业务数据库..."
for db in ruoyu_identity ruoyu_study_student ruoyu_study_mistake ruoyu_study_homework \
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
    ruoyu-homework ruoyu-mistake ruoyu-student "$SIGNACORE_CONTAINER_NAME"
    structadoc
)
for c in "${BUSINESS_CONTAINERS[@]}"; do
    docker stop "$c" 2>/dev/null || true
    docker rm "$c" 2>/dev/null || true
done
# 旧 Identity 只停止、不删除，保留到迁移观察期结束以便回滚。
docker stop ruoyu-identity 2>/dev/null || true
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
echo "  解析 SignaCore 镜像: $SIGNACORE_IMAGE"
if ! docker image inspect "$SIGNACORE_IMAGE" >/dev/null 2>&1; then
    docker pull "$SIGNACORE_IMAGE"
fi
SIGNACORE_IMAGE_ID=$(docker image inspect "$SIGNACORE_IMAGE" --format '{{.Id}}')
echo "  [OK] SignaCore image resolved: ${SIGNACORE_IMAGE_ID:0:19}..."
echo ""

# ---------- Phase 3: 按依赖顺序启动服务 ----------
echo "### Phase 3: 按依赖顺序启动服务"
echo ""

# 3.1 SignaCore（其他服务依赖）
echo "--- 3.1 启动 SignaCore ---"
: "${SIGNACORE_CONFIG_DIR:?SIGNACORE_CONFIG_DIR must point to the persistent writable SignaCore config directory}"
: "${SIGNACORE_DATA_DIR:?SIGNACORE_DATA_DIR must point to the persistent SignaCore data directory}"
mkdir -p "$SIGNACORE_CONFIG_DIR" "$SIGNACORE_DATA_DIR"
SIGNACORE_CONTAINER_UID="${SIGNACORE_CONTAINER_UID:-$(docker run --rm --entrypoint id "$SIGNACORE_IMAGE_ID" -u)}"
SIGNACORE_CONTAINER_GID="${SIGNACORE_CONTAINER_GID:-$(docker run --rm --entrypoint id "$SIGNACORE_IMAGE_ID" -g)}"
chown -R "$SIGNACORE_CONTAINER_UID:$SIGNACORE_CONTAINER_GID" \
    "$SIGNACORE_CONFIG_DIR" "$SIGNACORE_DATA_DIR" 2>/dev/null || true
chmod 700 "$SIGNACORE_CONFIG_DIR" 2>/dev/null || true
chmod 600 "$SIGNACORE_CONFIG_DIR"/* 2>/dev/null || true

if ! docker run --rm --entrypoint sh \
    -v "$SIGNACORE_CONFIG_DIR:/app/config" \
    "$SIGNACORE_IMAGE_ID" -c 'test -w /app/config'; then
    echo "FAIL: SignaCore runtime identity cannot write $SIGNACORE_CONFIG_DIR" >&2
    echo "      Set ownership to ${SIGNACORE_CONTAINER_UID}:${SIGNACORE_CONTAINER_GID} and mode 0700." >&2
    exit 1
fi

docker run -d \
  --name "$SIGNACORE_CONTAINER_NAME" \
  --restart unless-stopped \
  -p "${SIGNACORE_PORT}:5002" \
  -e ASPNETCORE_ENVIRONMENT=Production \
  -e "TZ=${TZ:-Asia/Shanghai}" \
  -e "APP_TITLE=${SIGNACORE_APP_TITLE:-$SIGNACORE_CONTAINER_NAME}" \
  -v "$SIGNACORE_CONFIG_DIR:/app/config" \
  -v "$SIGNACORE_DATA_DIR:/app/data" \
  "$SIGNACORE_IMAGE_ID"

IDENTITY_LIVE_URL="${IDENTITY_LIVE_URL:-http://127.0.0.1:${SIGNACORE_PORT}/health/live}"
IDENTITY_READY_URL="${IDENTITY_READY_URL:-http://127.0.0.1:${SIGNACORE_PORT}/health/ready}"
for attempt in $(seq 1 60); do
    if curl -fsS --max-time 3 "$IDENTITY_LIVE_URL" >/dev/null 2>&1; then
        echo "  [OK] $SIGNACORE_CONTAINER_NAME live"
        break
    fi
    if [ "$attempt" -eq 60 ]; then
        echo "  [FAIL] SignaCore did not become live"
        docker logs --tail 100 "$SIGNACORE_CONTAINER_NAME" 2>&1
        exit 1
    fi
    sleep 2
done

for attempt in $(seq 1 "$SIGNACORE_READY_ATTEMPTS"); do
    if curl -fsS --max-time 3 "$IDENTITY_READY_URL" >/dev/null 2>&1; then
        echo "  [OK] $SIGNACORE_CONTAINER_NAME ready"
        break
    fi
    if [ "$attempt" -eq "$SIGNACORE_READY_ATTEMPTS" ]; then
        echo "  [WAIT] SignaCore is live but not ready; the container has been retained."
        echo "         Open http://<host>:${SIGNACORE_PORT}/ and complete bootstrap/application setup."
        echo "         The one-time code is available once in: docker logs $SIGNACORE_CONTAINER_NAME"
        echo "         Re-run this pipeline only after $IDENTITY_READY_URL returns 200."
        exit 2
    fi
    sleep 2
done
echo ""

# Identity-calling applications need their own SignaCore credentials. Verify and load them before
# starting any portal backend.
echo "  Verifying SignaCore Apps for Ruoyu consumers..."
if [ "${ALLOW_APP_CREATION:-false}" = "true" ]; then
    : "${PORTAL_CREDS_FILE:?PORTAL_CREDS_FILE must be a protected handoff path when rotating credentials}"
fi
CREDS_FILE="${PORTAL_CREDS_FILE:-/tmp/portal-creds.sh}"
if [ -z "${PORTAL_CREDS_FILE:-}" ]; then
    trap 'rm -f "$CREDS_FILE"' EXIT
fi
if [ -f "$REPO_ROOT/docs/deploy-test/scripts/register-apps.sh" ]; then
    IDENTITY_AUTHORITY="${IDENTITY_AUTHORITY:-https://identity.test.ruoyu.study}" \
    PORTAL_CREDS_FILE="$CREDS_FILE" \
    bash "$REPO_ROOT/docs/deploy-test/scripts/register-apps.sh"
else
    echo "  [FAIL] register-apps.sh not found"
    exit 1
fi
if [ -f "$CREDS_FILE" ]; then
    source "$CREDS_FILE"
    echo "  [OK] Identity App credentials loaded"
else
    echo "  [FAIL] No credentials file was produced"
    exit 1
fi
echo ""

# 3.2 StructaDoc（外部依赖服务；其消费方 DocLibrary 已随 ADR-0012 迁出为外部仓库 Doctheca。
#     StructaDoc 仍保留部署，供同环境的 Doctheca 使用；本仓库自身服务不再消费它）
echo "--- 3.2 启动 StructaDoc ---"
if ! docker ps --filter "name=^/structadoc$" --filter "status=running" | grep -q structadoc; then
    docker rm -f structadoc 2>/dev/null || true
    mkdir -p "$REPO_ROOT/data/structadoc"
    docker run -d --name structadoc \
      --restart unless-stopped \
      -p 8080:8080 \
      -v "$REPO_ROOT/data/structadoc:/data" \
      ghcr.io/philfanzhou/structadoc:latest >/dev/null
    sleep 10
fi
if curl -sf --max-time 5 http://localhost:8080/health/ready >/dev/null 2>&1; then
    echo "  [OK] structadoc ready"
else
    echo "  [WARN] structadoc not ready (外部 Doctheca 的解析将失败；首次部署需访问 /setup 建管理员，并在 /admin 配置 MinerU Provider 与 Doctheca API key)"
    docker logs --tail 20 structadoc 2>&1
fi
echo ""

# 3.3 Student/Mistake/Homework
echo "--- 3.3 启动微服务 ---"
MICROSERVICES=(
    "src/services/ruoyu.student/start.sh"
    "src/services/ruoyu.mistake/start.sh"
    "src/services/ruoyu.homework/start.sh"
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

BFF_APIS=(
    "src/teacher_portal/start-api.sh"
    "src/user_portal/start-api.sh"
    "src/assistant_portal/start-api.sh"
)
for script in "${BFF_APIS[@]}"; do
    name=$(basename "$(dirname "$script")")
    echo "  Starting $name..."
    case "$name" in
        user_portal) portal_key="USER" ;;
        teacher_portal) portal_key="TEACHER" ;;
        assistant_portal) portal_key="ASSISTANT" ;;
        *) echo "  [FAIL] Unknown portal: $name"; exit 1 ;;
    esac
    app_id_var="IDENTITY_APP_ID_${portal_key}"
    app_secret_var="IDENTITY_APP_SECRET_${portal_key}"
    # Teacher/Assistant APIs take the ADMIN AppId as the compatibility-window management
    # audience (IdentityService__AdminAudience, IKJ8MO/IKJCMI); an empty value keeps the
    # portal fail-closed. IDENTITY_ADMIN_API_STRICT (IKJE0J) optionally maps to
    # IdentityService__AdminApiStrictAudience to tighten the window to the Admin AppId
    # audience only; empty keeps the dual-audience window. Both variables are inert for
    # the User Portal start script.
    IDENTITY_APP_ID="${!app_id_var}" \
    IDENTITY_APP_SECRET="${!app_secret_var}" \
    IDENTITY_ADMIN_APP_ID="${IDENTITY_APP_ID_ADMIN:-}" \
    IDENTITY_ADMIN_API_STRICT="${IDENTITY_ADMIN_API_STRICT:-}" \
    bash "$REPO_ROOT/$script" &
    SCRIPT_PID=$!
    sleep 8
    kill $SCRIPT_PID 2>/dev/null || true
done
echo ""

# 3.4b Admin Portal（外部仓库 Ruoyu.Admin，ADR-0010）
# 与 StructaDoc 同为外部依赖：本仓库不构建、不拥有其代码，只解析镜像并启动。
echo "--- 3.4b 启动 Admin Portal（外部镜像）---"
if ! docker image inspect "$RUOYU_ADMIN_IMAGE" >/dev/null 2>&1; then
    echo "  解析 Admin 镜像: $RUOYU_ADMIN_IMAGE"
    docker pull "$RUOYU_ADMIN_IMAGE" >/dev/null 2>&1 || true
fi
if docker image inspect "$RUOYU_ADMIN_IMAGE" >/dev/null 2>&1; then
    docker rm -f "$RUOYU_ADMIN_CONTAINER_NAME" 2>/dev/null || true
    docker run -d \
      --name "$RUOYU_ADMIN_CONTAINER_NAME" \
      --restart unless-stopped \
      -p "${RUOYU_ADMIN_PORT}:5020" \
      -e TZ=Asia/Shanghai \
      -e CONSUL_HTTP_ADDR="${CONSUL_HTTP_ADDR:-192.168.100.10:8500}" \
      -e CONSUL_TOKEN="${CONSUL_TOKEN}" \
      -e Database__Name=ruoyu_admin \
      -e APP_TITLE="$RUOYU_ADMIN_CONTAINER_NAME" \
      -e IdentityService__AppId="${IDENTITY_APP_ID_ADMIN}" \
      -e IdentityService__AppSecret="${IDENTITY_APP_SECRET_ADMIN}" \
      "$RUOYU_ADMIN_IMAGE" >/dev/null
    sleep 8
    if curl -sf --max-time 5 "http://localhost:${RUOYU_ADMIN_PORT}/" >/dev/null 2>&1; then
        echo "  [OK] Admin Portal ready on :${RUOYU_ADMIN_PORT}"
    else
        echo "  [WARN] Admin Portal 未在 :${RUOYU_ADMIN_PORT} 响应"
        docker logs --tail 20 "$RUOYU_ADMIN_CONTAINER_NAME" 2>&1
    fi
else
    echo "  [WARN] Admin 镜像 $RUOYU_ADMIN_IMAGE 不可用，跳过部署。"
    echo "         镜像来自外部仓库 Ruoyu.Admin 的 GHCR 官方发布；检查网络与 GHCR 可达性，"
    echo "         或用 RUOYU_ADMIN_IMAGE 指定替代镜像。"
    echo "         影响：E2E 整套用例都会失败——所有 case 都以 Admin API 为准备与断言通道。"
fi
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
docker ps --format "table {{.Names}}\t{{.Status}}\t{{.Ports}}" | grep -E "ruoyu|structadoc|NAMES"
CONTAINER_COUNT=$(docker ps -q --filter 'name=ruoyu-' --filter 'name=structadoc' | wc -l)
echo ""
echo "  Total containers (ruoyu + structadoc): $CONTAINER_COUNT"
if [ "$CONTAINER_COUNT" -lt 19 ]; then
    echo "  [WARN] Expected at least 19 containers (18 ruoyu + 1 structadoc), got $CONTAINER_COUNT"
    echo "         检查未启动的容器日志：docker logs <name>"
fi
echo ""

echo ""
echo "================================================"
echo "Pipeline complete: DEPLOYMENT READY"
echo "Run production-like E2E separately: bash tests/e2e/run.sh"
echo "================================================"
exit 0
