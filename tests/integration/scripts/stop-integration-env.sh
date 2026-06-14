#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"

echo "=== Stopping Integration Test Environment ==="

# 读取 PID 并停止
if [ -f "$SCRIPT_DIR/.mock-s3.pid" ]; then
    PID=$(cat "$SCRIPT_DIR/.mock-s3.pid")
    if kill -0 "$PID" 2>/dev/null; then
        echo "Stopping MockS3Server (PID: $PID)..."
        kill "$PID" 2>/dev/null || true
    fi
    rm "$SCRIPT_DIR/.mock-s3.pid"
fi

if [ -f "$SCRIPT_DIR/.mock-identity.pid" ]; then
    PID=$(cat "$SCRIPT_DIR/.mock-identity.pid")
    if kill -0 "$PID" 2>/dev/null; then
        echo "Stopping MockIdentity (PID: $PID)..."
        kill "$PID" 2>/dev/null || true
    fi
    rm "$SCRIPT_DIR/.mock-identity.pid"
fi

echo "Environment stopped."
