#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
REPO_ROOT="$( cd "$SCRIPT_DIR/../.." && pwd )"

echo "=== Running Integration Tests ==="

# 1. 启动环境
echo "[1/3] Starting integration test environment..."
"$SCRIPT_DIR/start-integration-env.sh"

# 2. 运行 E2E 测试
echo "[2/3] Running E2E tests..."
cd "$REPO_ROOT/tests/integration/e2e"
RESULTS=()
PASS=0
FAIL=0

for test_file in *.py; do
    if [ "$test_file" = "__init__.py" ] || [ "$test_file" = "setup-test-data.py" ]; then
        continue
    fi

    echo "  Running $test_file..."
    if python3 "$test_file"; then
        RESULTS+=("PASS: $test_file")
        PASS=$((PASS + 1))
    else
        RESULTS+=("FAIL: $test_file")
        FAIL=$((FAIL + 1))
    fi
done

# 3. 收集结果
echo ""
echo "=== Test Results ==="
for result in "${RESULTS[@]}"; do
    echo "  $result"
done
echo ""
echo "Passed: $PASS, Failed: $FAIL"

# 4. 清理
echo "[3/3] Cleaning up..."
"$SCRIPT_DIR/stop-integration-env.sh"

if [ $FAIL -gt 0 ]; then
    exit 1
fi
