#!/bin/bash
set -euo pipefail

# =============================================================================
# start-all.sh — 启动 E2E 测试所需的全部服务（Mock + 真实服务）
#
# 用法:
#   ./tests/integration/scripts/start-all.sh           # 启动全部 7 个服务
#   ./tests/integration/scripts/start-all.sh --no-build # 跳过构建，直接启动
#
# 服务列表:
#   1. MockS3Server    :8333   S3 对象存储模拟
#   2. MockIdentity    :5020   JWT 签发 + JWKS 端点
#   3. Student         :5005   学生服务 (gRPC)
#   4. Mistake         :5006/:5007  错题服务 (gRPC + HTTP)
#   5. UserPortal      :5003   用户门户
#   6. TeacherPortal   :5004   教师门户
#   7. AssistantPortal :5022   助教门户
#   8. AdminPortal     :5021   管理门户
#
# 数据库: 所有服务使用 SQLite（通过 ASPNETCORE_ENVIRONMENT=Testing 激活
#         appsettings.Testing.json），不依赖 PostgreSQL，业务数据零风险。
# =============================================================================

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
REPO_ROOT="$( cd "$SCRIPT_DIR/../../.." && pwd )"
TEST_DIR="$SCRIPT_DIR/.."
LOG_DIR="$TEST_DIR/logs"
PID_DIR="$TEST_DIR"

NO_BUILD=false
if [[ "${1:-}" == "--no-build" ]]; then
    NO_BUILD=true
fi

mkdir -p "$LOG_DIR"

# --- 辅助函数 ----------------------------------------------------------------

log() { echo "[$(date +%H:%M:%S)] $*"; }

wait_for_health() {
    local url="$1"
    local name="$2"
    local max_attempts="${3:-60}"
    local attempt=1
    while [[ $attempt -le $max_attempts ]]; do
        if curl -s -o /dev/null -w '%{http_code}' "$url" 2>/dev/null | grep -qv '^000$'; then
            log "  ✅ $name 已就绪 (attempt $attempt)"
            return 0
        fi
        sleep 1
        attempt=$((attempt + 1))
    done
    log "  ❌ $name 启动超时 (${max_attempts}s) — 查看日志: $LOG_DIR/${name,,}.log"
    return 1
}

start_service() {
    local name="$1"
    local pid_file="$2"
    local log_file="$3"
    local work_dir="$4"
    local urls="$5"
    shift 5
    local extra_args="$*"

    log "启动 $name ..."
    (
        cd "$work_dir"
        # 导出调用者设置的环境变量（如 AdminApi__Port=5021）
        dotnet run --urls "$urls" $extra_args > "$log_file" 2>&1 &
        echo $! > "$pid_file"
    )
    local pid=$(cat "$pid_file")
    log "  $name PID: $pid"
}

# --- 前置检查 ----------------------------------------------------------------

log "=== 启动 E2E 测试环境 ==="

if [[ "$NO_BUILD" == false ]]; then
    log "构建解决方案..."
    dotnet build "$TEST_DIR/Ruoyu.Study.IntegrationTests.sln" --configuration Release 2>&1 | tail -3
fi

# 检查端口是否被占用（跨平台：Mac/Linux 用 lsof，Windows/Git Bash 用 netstat）
PORTS=(8333 5020 5005 5006 5007 5003 5004 5021 5022)
check_port() {
    local port="$1"
    if command -v lsof >/dev/null 2>&1; then
        lsof -i ":$port" -sTCP:LISTEN >/dev/null 2>&1
    elif command -v netstat >/dev/null 2>&1; then
        # Windows/Git Bash: netstat 返回 LISTENING 状态
        netstat -an 2>/dev/null | grep -E "[:.]$port\b" | grep -i "LISTEN" >/dev/null 2>&1
    else
        # Fallback: try to connect via Python
        python3 -c "import socket; s=socket.socket(); s.settimeout(0.5); sys.exit(0 if s.connect_ex(('127.0.0.1', $port))==0 else 1)" 2>/dev/null
    fi
}
for port in "${PORTS[@]}"; do
    if check_port "$port"; then
        log "❌ 端口 $port 已被占用，请先运行 stop-all.sh 或手动释放端口"
        exit 1
    fi
done

# --- 清理旧 SQLite 文件（确保干净状态）----------------------------------------
# 服务以 ASPNETCORE_ENVIRONMENT=Testing 启动，使用 appsettings.Testing.json
# 中的 SQLite 连接字符串（相对路径 data/xxx.db）。启动前创建目录并删除旧 .db 文件，
# 让 EnsureCreated 重建空库。
log "清理旧 SQLite 测试数据库..."
SQLITE_DIRS=(
    "$REPO_ROOT/src/services/ruoyu.student/src/Host/data"
    "$REPO_ROOT/src/services/ruoyu.mistake/src/Host/data"
    "$REPO_ROOT/src/admin_portal/backend/Admin.WebApi/data"
    "$REPO_ROOT/src/teacher_portal/backend/TeacherWebApi/data/sqlite"
    "$REPO_ROOT/src/assistant_portal/backend/AssistantWebApi/data"
)
SQLITE_PATHS=(
    "$REPO_ROOT/src/services/ruoyu.student/src/Host/data/student.db"
    "$REPO_ROOT/src/services/ruoyu.mistake/src/Host/data/mistake.db"
    "$REPO_ROOT/src/admin_portal/backend/Admin.WebApi/data/admin.db"
    "$REPO_ROOT/src/teacher_portal/backend/TeacherWebApi/data/sqlite/ruoyu_teacher.db"
    "$REPO_ROOT/src/assistant_portal/backend/AssistantWebApi/data/assistant.db"
)
for dir_path in "${SQLITE_DIRS[@]}"; do
    mkdir -p "$dir_path"
done
for db_path in "${SQLITE_PATHS[@]}"; do
    if [[ -f "$db_path" ]]; then
        rm -f "$db_path"
        log "  已删除: $db_path"
    fi
done

# --- 启动服务 ----------------------------------------------------------------

# 1. MockS3Server
start_service "MockS3" "$PID_DIR/pid_mock_s3" "$LOG_DIR/mock_s3.log" \
    "$TEST_DIR/src/Ruoyu.Study.MockS3Server" "http://localhost:8333"
wait_for_health "http://localhost:8333/health" "MockS3" 30 || exit 1

# 2. MockIdentity
start_service "MockIdentity" "$PID_DIR/pid_mock_identity" "$LOG_DIR/mock_identity.log" \
    "$TEST_DIR/src/Ruoyu.Study.MockIdentity" "http://localhost:5020"
wait_for_health "http://localhost:5020/.well-known/jwks.json" "MockIdentity" 30 || exit 1

# 3. Student (gRPC :5005) — 使用 Testing 环境走 SQLite
# --no-launch-profile 避免 launchSettings.json 中 ASPNETCORE_ENVIRONMENT=Development 覆盖
log "启动 Student ..."
(
    cd "$REPO_ROOT/src/services/ruoyu.student/src/Host"
    ASPNETCORE_ENVIRONMENT=Testing dotnet run --urls "http://localhost:5005" --no-launch-profile > "$LOG_DIR/student.log" 2>&1 &
    echo $! > "$PID_DIR/pid_student"
)
log "  Student PID: $(cat "$PID_DIR/pid_student")"
wait_for_health "http://localhost:5005" "Student" 60 || exit 1

# 4. Mistake (gRPC :5006 + HTTP :5007) — 使用 Testing 环境走 SQLite
log "启动 Mistake ..."
(
    cd "$REPO_ROOT/src/services/ruoyu.mistake/src/Host"
    ASPNETCORE_ENVIRONMENT=Testing dotnet run --urls "http://localhost:5006;http://localhost:5007" --no-launch-profile > "$LOG_DIR/mistake.log" 2>&1 &
    echo $! > "$PID_DIR/pid_mistake"
)
log "  Mistake PID: $(cat "$PID_DIR/pid_mistake")"
wait_for_health "http://localhost:5007" "Mistake" 60 || exit 1

# 5. UserPortal
# 设置 IdentityService__Authority 指向 MockIdentity，JwtBearer 从 MockIdentity 获取 JWKS
log "启动 UserPortal ..."
(
    cd "$REPO_ROOT/src/user_portal/backend/WebApi"
    IdentityService__Authority="http://localhost:5020" dotnet run --urls "http://localhost:5003" > "$LOG_DIR/user_portal.log" 2>&1 &
    echo $! > "$PID_DIR/pid_user_portal"
)
log "  UserPortal PID: $(cat "$PID_DIR/pid_user_portal")"
wait_for_health "http://localhost:5003" "UserPortal" 60 || exit 1

# 6. TeacherPortal
# 设置 IdentityService__Authority 指向 MockIdentity，JwtBearer 从 MockIdentity 获取 JWKS
log "启动 TeacherPortal ..."
(
    cd "$REPO_ROOT/src/teacher_portal/backend/TeacherWebApi"
    IdentityService__Authority="http://localhost:5020" dotnet run --urls "http://localhost:5004" > "$LOG_DIR/teacher_portal.log" 2>&1 &
    echo $! > "$PID_DIR/pid_teacher_portal"
)
log "  TeacherPortal PID: $(cat "$PID_DIR/pid_teacher_portal")"
wait_for_health "http://localhost:5004" "TeacherPortal" 60 || exit 1

# 7. AssistantPortal — 使用 Testing 环境走 SQLite，端口 5022 避免与 AdminPortal 5021 冲突
# 设置 IdentityService__Authority 指向 MockIdentity
log "启动 AssistantPortal ..."
(
    cd "$REPO_ROOT/src/assistant_portal/backend/AssistantWebApi"
    ASPNETCORE_ENVIRONMENT=Testing IdentityService__Authority="http://localhost:5020" dotnet run --urls "http://localhost:5022" --no-launch-profile > "$LOG_DIR/assistant_portal.log" 2>&1 &
    echo $! > "$PID_DIR/pid_assistant_portal"
)
log "  AssistantPortal PID: $(cat "$PID_DIR/pid_assistant_portal")"
wait_for_health "http://localhost:5022/health" "AssistantPortal" 60 || exit 1

# 8. AdminPortal — 使用 Testing 环境走 SQLite
# AdminPortal 用 ConfigureKestrel 硬绑定端口（从 AdminApi:Port 配置读取，默认 5020），
# --urls 参数无效，需用环境变量 AdminApi__Port 覆盖为 5021 避免与 MockIdentity(5020) 冲突
# --no-launch-profile 避免 launchSettings.json 中 ASPNETCORE_ENVIRONMENT=Development 覆盖
log "启动 AdminPortal ..."
(
    cd "$REPO_ROOT/src/admin_portal/backend/Admin.WebApi"
    ASPNETCORE_ENVIRONMENT=Testing AdminApi__Port=5021 dotnet run --urls "http://localhost:5021" --no-launch-profile > "$LOG_DIR/admin_portal.log" 2>&1 &
    echo $! > "$PID_DIR/pid_admin_portal"
)
log "  AdminPortal PID: $(cat "$PID_DIR/pid_admin_portal")"
wait_for_health "http://localhost:5021" "AdminPortal" 60 || exit 1

# --- 汇总 --------------------------------------------------------------------

log ""
log "=== 全部服务已就绪 ==="
log ""
log "服务地址:"
log "  MockS3:       http://localhost:8333"
log "  MockIdentity: http://localhost:5020"
log "  Student:      http://localhost:5005 (gRPC)"
log "  Mistake:      http://localhost:5006 (gRPC), http://localhost:5007 (HTTP)"
log "  UserPortal:   http://localhost:5003"
log "  TeacherPortal:http://localhost:5004"
log "  AssistantPortal:http://localhost:5022"
log "  AdminPortal:  http://localhost:5021"
log ""
log "日志目录: $LOG_DIR/"
log "停止服务: $SCRIPT_DIR/stop-all.sh"
