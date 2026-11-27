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
# 注：N6 已通过代码修复解决
#   - N6：DatabaseInitializer.cs 已按 FK 依赖关系拓扑排序建表
# 不再需要 init-db-tables.sh 兜底脚本。
#
# 详见 docs/deploy-test/01-runbook.md

set -euo pipefail

if [[ "$#" -eq 1 && "$1" == "--help" ]]; then
    echo "Usage: bash docs/deploy-test/scripts/rebuild-and-test.sh --environment test"
    echo "Test-only full rebuild: stops the business stack; does not run E2E."
    exit 0
fi
if [[ "$#" -ne 2 || "$1" != "--environment" || "$2" != "test" ]]; then
    echo "FAIL: test-only full rebuild; require exactly --environment test. Production is unsupported." >&2
    exit 2
fi

# 项目根目录（脚本从 docs/deploy-test/scripts/ 调用）
REPO_ROOT="$( cd "$( dirname "${BASH_SOURCE[0]}" )/../../.." && pwd )"
SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
SIGNACORE_IMAGE="${SIGNACORE_IMAGE:-signacore:latest}"
SIGNACORE_CONTAINER_NAME="${SIGNACORE_CONTAINER_NAME:-signacore}"
SIGNACORE_PORT="${SIGNACORE_PORT:-5002}"
SIGNACORE_READY_ATTEMPTS="${SIGNACORE_READY_ATTEMPTS:-60}"

# Lexarbor（IKKT4R）：原 Vocabulary 已迁出为外部仓库通用开源产品，测试环境将其作为
# 外部依赖重新部署（与 StructaDoc 同一模式：拉 GHCR 官方镜像，不构建）。
# Pin LEXARBOR_IMAGE to an API-key-capable build when switching Student to API keys.
LEXARBOR_IMAGE="${LEXARBOR_IMAGE:-ghcr.io/philfanzhou/lexarbor:latest}"
LEXARBOR_CONTAINER_NAME="${LEXARBOR_CONTAINER_NAME:-lexarbor}"
LEXARBOR_PORT="${LEXARBOR_PORT:-5008}"
LEXARBOR_PUBLIC_API_PERMIT_LIMIT="${LEXARBOR_PUBLIC_API_PERMIT_LIMIT:-3000}"

# Emenda（ADR-0031）是外部产品，由 Emenda 仓库的 start.sh 部署、升级和备份
# （https://github.com/philfanzhou/Emenda/blob/main/docs/development/Deployment.md）。
# 本脚本不启动、不停止、不升级它：只把 Portal 的调用方 key 交给两个 Portal，并检查它是否就绪。
# MISTAKE_API_KEY 必须来自部署 secret，等于 Emenda 为 Portal 配置的调用方 key（Emenda 侧的
# EMENDA_API_KEY）；旧环境里只设了 EMENDA_API_KEY 的也照样可用。
MISTAKE_API_KEY="${MISTAKE_API_KEY:-${EMENDA_API_KEY:-}}"
EMENDA_READY_URL="${EMENDA_READY_URL:-http://localhost:5007/health/ready}"

# 本脚本启动的容器都轮转日志（json-file），默认每个容器最多 3 个 20MB 文件。
CONTAINER_LOG_MAX_SIZE="${CONTAINER_LOG_MAX_SIZE:-20m}"
CONTAINER_LOG_MAX_FILE="${CONTAINER_LOG_MAX_FILE:-3}"
export CONTAINER_LOG_MAX_SIZE CONTAINER_LOG_MAX_FILE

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
# Validate the optional Student credential file before stopping any containers.
if [ -n "${STUDENT_LEXARBOR_ENV_FILE:-}" ] &&
   { [[ "$STUDENT_LEXARBOR_ENV_FILE" != /* ]] ||
     [ ! -f "$STUDENT_LEXARBOR_ENV_FILE" ] ||
     [ ! -r "$STUDENT_LEXARBOR_ENV_FILE" ] ||
     [ "$(stat -c '%a' "$STUDENT_LEXARBOR_ENV_FILE")" != 600 ]; }; then
    echo "FAIL: STUDENT_LEXARBOR_ENV_FILE must be an absolute path to a readable mode-0600 file." >&2
    exit 1
fi
echo ""

# Require an explicit deployment secret before stopping any containers. Lexarbor
# validates the PostgreSQL connection string; this script never rewrites old data.
LEXARBOR_DATABASE_CONNECTION_STRING="${LEXARBOR_DATABASE_CONNECTION_STRING:-}"
if [[ -z "${LEXARBOR_DATABASE_CONNECTION_STRING//[[:space:]]/}" ]]; then
    echo "FAIL: LEXARBOR_DATABASE_CONNECTION_STRING must contain the PostgreSQL connection string from deployment secrets." >&2
    exit 1
fi

# 0.5 确认业务数据库存在
# DocLibrary 已随 ADR-0012 迁出为外部仓库 Doctheca（数据库更名 doctheca），本脚本
# 不再供给其库或部署其容器；待 Doctheca 自身 CI 发布镜像后按外部服务方式部署。
echo "  确认业务数据库..."
# Emenda 的数据库归 Emenda 自己管理，不在这里创建。
for db in ruoyu_identity ruoyu_study_student ruoyu_study_homework \
          ruoyu_teacher; do
    exists=$(docker exec ruoyu-postgres psql -U postgres -tAc "SELECT 1 FROM pg_database WHERE datname='$db'" 2>/dev/null || echo "")
    if [ "$exists" = "1" ]; then
        echo "  [OK] $db"
    else
        echo "  [CREATE] $db"
        docker exec -i ruoyu-postgres psql -U postgres -c "CREATE DATABASE $db" > /dev/null 2>&1 || true
    fi
done
echo ""

# 0.6 确认 Emenda 调用凭据（Emenda 本身由其仓库的 start.sh 部署）
if [ -z "$MISTAKE_API_KEY" ]; then
    echo "  [FAIL] MISTAKE_API_KEY is required: the caller key Emenda has configured for the Portals (deployment secret)." >&2
    exit 1
fi
export MISTAKE_API_KEY
echo "  [OK] Emenda caller key provided"
echo ""

# ---------- Phase 1: 停止并清理所有业务容器 ----------
echo "### Phase 1: 停止并清理业务容器（保留基础设施）"
echo ""
BUSINESS_CONTAINERS=(
    ruoyu-user-web ruoyu-teacher-web
    ruoyu-user-api ruoyu-teacher-api
    ruoyu-homework ruoyu-student "$SIGNACORE_CONTAINER_NAME"
    structadoc "$LEXARBOR_CONTAINER_NAME"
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
  --log-opt max-size="${CONTAINER_LOG_MAX_SIZE:-20m}" --log-opt max-file="${CONTAINER_LOG_MAX_FILE:-3}" \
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
    bash "$REPO_ROOT/docs/deploy-test/scripts/register-apps.sh" --environment test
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
      --log-opt max-size="${CONTAINER_LOG_MAX_SIZE:-20m}" --log-opt max-file="${CONTAINER_LOG_MAX_FILE:-3}" \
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

# 3.2b Lexarbor（外部依赖服务，原 Vocabulary；GHCR 官方镜像，IKKT4R）
#     管理端经 SignaCore 托管登录，Confidential Code 客户端与 PerApplication
#     受众由 register-apps.sh 的 LEXARBOR 应用收敛，凭据在 3.1 已 source 进本脚本。
#     PostgreSQL owns business data; /app/data retains configuration and root keys.
echo "--- 3.2b 启动 Lexarbor（外部镜像）---"
if ! docker image inspect "$LEXARBOR_IMAGE" >/dev/null 2>&1; then
    echo "  解析 Lexarbor 镜像: $LEXARBOR_IMAGE"
    docker pull "$LEXARBOR_IMAGE" >/dev/null 2>&1 || true
fi
if docker image inspect "$LEXARBOR_IMAGE" >/dev/null 2>&1; then
    # 绑定挂载保持宿主属主：容器须以运行本脚本的用户运行，且数据目录必须 owner-only
    # （Lexarbor Data Protection 根密钥源拒绝任何 group/other 位，见其 Deployment.md
    # "Data Protection key storage"；镜像自有 0700，这里对已有目录做一次性收敛）。
    mkdir -p "$REPO_ROOT/data/lexarbor"
    chmod 700 "$REPO_ROOT/data/lexarbor"
    # Authority 供容器内 OIDC 发现（须从容器可达）；Issuer 必须与发现文档 issuer 精确
    # 一致（Authority 为 http 且非 loopback 时需 LEXARBOR_REQUIRE_HTTPS_METADATA=false，
    # 见 Lexarbor Deployment.md "Administrator sign-in"）。
    LEXARBOR_IDENTITY_AUTHORITY="${LEXARBOR_IDENTITY_AUTHORITY:-${IDENTITY_AUTHORITY:-https://identity.test.ruoyu.study}}"
    LEXARBOR_IDENTITY_ISSUER="${LEXARBOR_IDENTITY_ISSUER:-$LEXARBOR_IDENTITY_AUTHORITY}"
    # 容器只接受单个 Redirect/PostLogout URI：默认取 register-apps.sh 已注册集合的
    # 第一个 URI（单一来源，避免两处不一致）；注册了多个 URI 时必须显式覆盖。
    LEXARBOR_REDIRECT_URI="${LEXARBOR_REDIRECT_URI:-${LEXARBOR_REDIRECT_URIS%% *}}"
    LEXARBOR_POST_LOGOUT_URIS="${LEXARBOR_POST_LOGOUT_URIS:-}"
    LEXARBOR_POST_LOGOUT_REDIRECT_URI="${LEXARBOR_POST_LOGOUT_REDIRECT_URI:-${LEXARBOR_POST_LOGOUT_URIS%% *}}"
    LEXARBOR_ENV=(
      -e "ConnectionStrings__Default=$LEXARBOR_DATABASE_CONNECTION_STRING"
      -e "IdentityService__Authority=$LEXARBOR_IDENTITY_AUTHORITY"
      -e "IdentityService__Issuer=$LEXARBOR_IDENTITY_ISSUER"
      -e "IdentityService__Audience=${IDENTITY_APP_ID_LEXARBOR}"
      -e "AdminAuthentication__OidcCode__ClientId=${IDENTITY_APP_ID_LEXARBOR}"
      -e "AdminAuthentication__OidcCode__ClientSecret=${IDENTITY_APP_SECRET_LEXARBOR}"
      -e "AdminAuthentication__OidcCode__RedirectUri=${LEXARBOR_REDIRECT_URI:?LEXARBOR_REDIRECT_URI is required (or set LEXARBOR_REDIRECT_URIS, as registered by register-apps.sh)}"
    )
    if [ -z "${STUDENT_LEXARBOR_ENV_FILE:-}" ]; then
        # Keep the existing rate limit for deployments still using pre-API-key Lexarbor.
        LEXARBOR_ENV+=(-e "RateLimits__PublicApi__PermitLimit=$LEXARBOR_PUBLIC_API_PERMIT_LIMIT")
    fi
    if [ -n "${LEXARBOR_POST_LOGOUT_REDIRECT_URI:-}" ]; then
        LEXARBOR_ENV+=(-e "AdminAuthentication__OidcCode__PostLogoutRedirectUri=$LEXARBOR_POST_LOGOUT_REDIRECT_URI")
    fi
    if [ -n "${LEXARBOR_REQUIRE_HTTPS_METADATA:-}" ]; then
        LEXARBOR_ENV+=(-e "IdentityService__RequireHttpsMetadata=$LEXARBOR_REQUIRE_HTTPS_METADATA")
    fi
    docker rm -f "$LEXARBOR_CONTAINER_NAME" 2>/dev/null || true
    docker run -d \
      --name "$LEXARBOR_CONTAINER_NAME" \
      --restart unless-stopped \
      --log-opt max-size="${CONTAINER_LOG_MAX_SIZE:-20m}" --log-opt max-file="${CONTAINER_LOG_MAX_FILE:-3}" \
      --user "$(id -u):$(id -g)" \
      -p "${LEXARBOR_PORT}:5008" \
      -v "$REPO_ROOT/data/lexarbor:/app/data" \
      -e TZ=Asia/Shanghai \
      "${LEXARBOR_ENV[@]}" \
      "$LEXARBOR_IMAGE" >/dev/null
    # PostgreSQL initialization/migrations may take time; readiness retries are bounded.
    # 失败只告警并打印日志尾部，不阻断其他服务（与 StructaDoc 一致）。
    LEXARBOR_READY=false
    for attempt in $(seq 1 30); do
        if curl -fsS --max-time 3 "http://localhost:${LEXARBOR_PORT}/health/ready" >/dev/null 2>&1; then
            LEXARBOR_READY=true
            break
        fi
        sleep 2
    done
    if [ "$LEXARBOR_READY" = true ]; then
        echo "  [OK] $LEXARBOR_CONTAINER_NAME ready on :${LEXARBOR_PORT}"
    else
        echo "  [WARN] Lexarbor 未在 :${LEXARBOR_PORT} 通过 /health/ready（可稍后复查；管理登录与词书导入将不可用）"
        docker logs --tail 20 "$LEXARBOR_CONTAINER_NAME" 2>&1
    fi
else
    echo "  [WARN] Lexarbor 镜像 $LEXARBOR_IMAGE 不可用，跳过部署。"
    echo "         镜像来自外部仓库 Lexarbor 的 GHCR 官方发布；检查网络与 GHCR 可达性，"
    echo "         或用 LEXARBOR_IMAGE 指定替代镜像。"
    echo "         影响：词库与出题服务不可用；不影响其他服务。"
fi
echo ""

# 3.2c Emenda（外部产品，ADR-0031）：由 Emenda 仓库的 start.sh 部署，这里只检查就绪；
#     不可用时只告警，Portal 照常启动（错题能力不可用）。
echo "--- 3.2c 检查 Emenda（外部部署）---"
if curl -fsS --max-time 5 "$EMENDA_READY_URL" >/dev/null 2>&1; then
    echo "  [OK] Emenda ready ($EMENDA_READY_URL)"
else
    echo "  [WARN] Emenda 未通过 $EMENDA_READY_URL：错题采集、审核和查询不可用；不影响其他服务。"
    echo "         Emenda 由其仓库的 start.sh 部署，见 https://github.com/philfanzhou/Emenda/blob/main/docs/development/Deployment.md"
fi
echo ""

# 3.3 Student/Homework
echo "--- 3.3 启动微服务 ---"
MICROSERVICES=(
    "src/services/ruoyu.student/start.sh"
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
)
for script in "${BFF_APIS[@]}"; do
    name=$(basename "$(dirname "$script")")
    echo "  Starting $name..."
    case "$name" in
        user_portal) portal_key="USER" ;;
        teacher_portal) portal_key="TEACHER" ;;
        *) echo "  [FAIL] Unknown portal: $name"; exit 1 ;;
    esac
    app_id_var="IDENTITY_APP_ID_${portal_key}"
    app_secret_var="IDENTITY_APP_SECRET_${portal_key}"
    # Portal administration consoles (ADR-0030): <PORTAL>_CONSOLE_* reach only that Portal's start
    # script. The first registered URI (any whitespace separates them) is the one the console
    # uses. Without a callback no console client is passed at all, so a half-configured console
    # can never stop the Portal API from starting.
    console_key="${portal_key}_CONSOLE"
    console_networks_var="${console_key}_ALLOWED_NETWORKS"
    console_redirect_var="${console_key}_REDIRECT_URI"
    console_redirects_var="${console_key}_REDIRECT_URIS"
    console_logout_var="${console_key}_POST_LOGOUT_URI"
    console_logouts_var="${console_key}_POST_LOGOUT_URIS"
    console_redirect="${!console_redirect_var:-}"
    console_post_logout="${!console_logout_var:-}"
    [ -n "$console_redirect" ] || read -r -d "" console_redirect _ <<<"${!console_redirects_var:-}" || true
    [ -n "$console_post_logout" ] || read -r -d "" console_post_logout _ <<<"${!console_logouts_var:-}" || true
    console_client=""
    console_secret=""
    if [ -n "$console_redirect" ]; then
        console_id_var="IDENTITY_APP_ID_${console_key}"
        console_secret_var="IDENTITY_APP_SECRET_${console_key}"
        console_client="${!console_id_var:-}"
        console_secret="${!console_secret_var:-}"
    fi
    IDENTITY_APP_ID="${!app_id_var}" \
    IDENTITY_APP_SECRET="${!app_secret_var}" \
    env "${console_key}_CLIENT_ID=$console_client" \
        "${console_key}_CLIENT_SECRET=$console_secret" \
        "${console_key}_REDIRECT_URI=$console_redirect" \
        "${console_key}_POST_LOGOUT_URI=$console_post_logout" \
        "${console_key}_ALLOWED_NETWORKS=${!console_networks_var:-}" \
        bash "$REPO_ROOT/$script" &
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
docker ps --format "table {{.Names}}\t{{.Status}}\t{{.Ports}}" | grep -E "ruoyu|structadoc|lexarbor|NAMES"
CONTAINER_COUNT=$(docker ps -q --filter 'name=ruoyu-' --filter 'name=structadoc' --filter 'name=lexarbor' | wc -l)
echo ""
echo "  Total containers (ruoyu + structadoc + lexarbor): $CONTAINER_COUNT"
if [ "$CONTAINER_COUNT" -lt 20 ]; then
    echo "  [WARN] Expected at least 20 containers (18 ruoyu + 1 structadoc + 1 lexarbor), got $CONTAINER_COUNT"
    echo "         检查未启动的容器日志：docker logs <name>"
fi
echo ""

echo ""
echo "================================================"
echo "Pipeline complete: DEPLOYMENT READY"
echo "Run production-like E2E separately: bash tests/e2e/run.sh"
echo "================================================"
exit 0
