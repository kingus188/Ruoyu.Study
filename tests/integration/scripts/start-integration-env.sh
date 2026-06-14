#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
REPO_ROOT="$( cd "$SCRIPT_DIR/../.." && pwd )"

echo "=== Starting Integration Test Environment ==="

# 1. 启动 MockS3Server
echo "[1/4] Starting MockS3Server..."
cd "$REPO_ROOT/tests/integration/src/Ruoyu.Study.MockS3Server"
dotnet run --urls "http://0.0.0.0:8333" &
MOCK_S3_PID=$!
echo "MockS3Server PID: $MOCK_S3_PID"

# 2. 启动 MockIdentity
echo "[2/4] Starting MockIdentity..."
cd "$REPO_ROOT/tests/integration/src/Ruoyu.Study.MockIdentity"
dotnet run --urls "http://0.0.0.0:5020" &
MOCK_IDENTITY_PID=$!
echo "MockIdentity PID: $MOCK_IDENTITY_PID"

# 3. 等待 Mock 服务就绪
echo "[3/4] Waiting for mock services..."
for i in $(seq 1 30); do
    if curl -s http://localhost:8333 > /dev/null 2>&1 && curl -s http://localhost:5020 > /dev/null 2>&1; then
        echo "Mock services are ready."
        break
    fi
    echo "  Waiting... ($i/30)"
    sleep 1
done

# 4. 保存 PID 到文件
echo "$MOCK_S3_PID" > "$SCRIPT_DIR/.mock-s3.pid"
echo "$MOCK_IDENTITY_PID" > "$SCRIPT_DIR/.mock-identity.pid"

echo "[4/4] Environment ready."
echo "  MockS3Server:    http://localhost:8333"
echo "  MockIdentity:    http://localhost:5020"
echo ""
echo "To stop: $SCRIPT_DIR/stop-integration-env.sh"
