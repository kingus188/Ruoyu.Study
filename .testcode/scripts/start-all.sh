#!/bin/bash

echo "=== 启动所有服务 ==="

REPO_ROOT=$(cd $(dirname $0)/../.. && pwd)
TEST_DIR="$REPO_ROOT/.testcode"

# 创建日志目录
mkdir -p "$TEST_DIR/logs"

# 确保在后台启动各个服务

echo "1. 启动 MockS3Server..."
cd "$TEST_DIR/src/Ruoyu.Study.MockS3Server"
dotnet run --urls "http://localhost:8333" > "$TEST_DIR/logs/mock_s3.log" 2>&1 &
MOCK_S3_PID=$!
echo "MockS3Server 已启动 (PID: $MOCK_S3_PID)"
sleep 2

echo "1.5. 启动 MockDbServer..."
cd "$TEST_DIR/src/Ruoyu.Study.MockDbServer"
dotnet run --urls "http://localhost:5544" > "$TEST_DIR/logs/mockdb.log" 2>&1 &
MOCK_DB_PID=$!
echo "MockDbServer 已启动 (PID: $MOCK_DB_PID)"
sleep 2

echo "2. 启动 Identity 服务..."
cd "$REPO_ROOT/backend/QuantumZhou.Identity/backend/Host"
dotnet run --urls "http://localhost:5001;http://localhost:5002" > "$TEST_DIR/logs/identity.log" 2>&1 &
IDENTITY_PID=$!
echo "Identity 服务已启动 (PID: $IDENTITY_PID)"
sleep 3

echo "3. 启动 Student 服务..."
cd "$REPO_ROOT/backend/ruoyu.student/src/Host"
dotnet run --urls "http://localhost:5005" > "$TEST_DIR/logs/student.log" 2>&1 &
STUDENT_PID=$!
echo "Student 服务已启动 (PID: $STUDENT_PID)"
sleep 3

echo "4. 启动 Mistake 服务..."
cd "$REPO_ROOT/backend/ruoyu.mistake/src/Host"
dotnet run --urls "http://localhost:5006;http://localhost:5007" --no-launch-profile > "$TEST_DIR/logs/mistake.log" 2>&1 &
MISTAKE_PID=$!
echo "Mistake 服务已启动 (PID: $MISTAKE_PID)"
sleep 3

echo "5. 启动 UserPortal 服务..."
cd "$REPO_ROOT/user_portal/backend"
dotnet run --urls "http://localhost:5003" > "$TEST_DIR/logs/user_portal.log" 2>&1 &
USER_PORTAL_PID=$!
echo "UserPortal 服务已启动 (PID: $USER_PORTAL_PID)"
sleep 3

echo "6. 启动 TeacherPortal 服务..."
cd "$REPO_ROOT/teacher_portal/backend"
dotnet run --urls "http://localhost:5004" > "$TEST_DIR/logs/teacher_portal.log" 2>&1 &
TEACHER_PORTAL_PID=$!
echo "TeacherPortal 服务已启动 (PID: $TEACHER_PORTAL_PID)"
sleep 3

echo "7. 启动 AdminPortal 服务..."
cd "$REPO_ROOT/admin_portal/backend"
dotnet run --urls "http://localhost:5020" > "$TEST_DIR/logs/admin_portal.log" 2>&1 &
ADMIN_PORTAL_PID=$!
echo "AdminPortal 服务已启动 (PID: $ADMIN_PORTAL_PID)"
sleep 3

# 保存 PID 到文件
echo "$MOCK_S3_PID" > "$TEST_DIR/pid_mock_s3"
echo "$MOCK_DB_PID" > "$TEST_DIR/pid_mock_db"
echo "$IDENTITY_PID" > "$TEST_DIR/pid_identity"
echo "$STUDENT_PID" > "$TEST_DIR/pid_student"
echo "$MISTAKE_PID" > "$TEST_DIR/pid_mistake"
echo "$USER_PORTAL_PID" > "$TEST_DIR/pid_user_portal"
echo "$TEACHER_PORTAL_PID" > "$TEST_DIR/pid_teacher_portal"
echo "$ADMIN_PORTAL_PID" > "$TEST_DIR/pid_admin_portal"

echo ""
echo "=== 所有服务已启动！"
echo ""
echo "日志目录: $TEST_DIR/logs"
echo ""
echo "服务状态："
echo "MockS3: http://localhost:8333"
echo "Identity: http://localhost:5001, http://localhost:5002"
echo "Student: http://localhost:5005"
echo "Mistake: http://localhost:5006, http://localhost:5007"
echo "UserPortal: http://localhost:5003"
echo "TeacherPortal: http://localhost:5004"
echo "AdminPortal: http://localhost:5020"
echo ""
echo "要停止服务，请运行："
echo "  cd $TEST_DIR && kill \$(cat pid_*) 2>/dev/null || true"
