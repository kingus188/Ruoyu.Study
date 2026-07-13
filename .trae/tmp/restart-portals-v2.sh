#!/bin/bash
# restart-portals-v2.sh
# Restart teacher-api and assistant-api with Identity App credentials
# Handles start-api.sh's `docker logs -f` blocking by running it in background

CREDS_FILE="/tmp/portal-creds.sh"
REPO="/mnt/data1/Ruoyu.Study"

if [ ! -f "$CREDS_FILE" ]; then
    echo "FAIL: $CREDS_FILE not found. Run register-apps.sh first."
    exit 1
fi

# Source credentials
source "$CREDS_FILE"

echo "=== Credentials loaded ==="
echo "Teacher:   appId=$IDENTITY_APP_ID_TEACHER"
echo "Assistant: appId=$IDENTITY_APP_ID_ASSISTANT"
echo ""

# Step 0: Kill any stuck processes from previous attempts
echo "--- Step 0: Kill stuck restart-portals.sh and docker logs -f processes ---"
pkill -9 -f 'restart-portals' 2>/dev/null || true
pkill -9 -f 'docker logs -f' 2>/dev/null || true
pkill -9 -f 'start-api.sh' 2>/dev/null || true
sleep 2
echo "Cleaned up"
echo ""

# Step 1: Restart Teacher Portal API (run start-api.sh in background, it will block on docker logs -f)
echo "--- Step 1: Restart ruoyu-teacher-api ---"
cd "$REPO/src/teacher_portal"
IDENTITY_APP_ID="$IDENTITY_APP_ID_TEACHER" \
IDENTITY_APP_SECRET="$IDENTITY_APP_SECRET_TEACHER" \
nohup bash start-api.sh > /tmp/teacher-api-start.log 2>&1 &
TEACHER_PID=$!
echo "teacher-api start-api.sh launched (PID=$TEACHER_PID)"

# Wait for container to be running (not restarting)
echo "Waiting for ruoyu-teacher-api to stabilize..."
for i in $(seq 1 30); do
    STATUS=$(docker inspect --format='{{.State.Status}}' ruoyu-teacher-api 2>/dev/null || echo "missing")
    if [ "$STATUS" = "running" ]; then
        echo "  ruoyu-teacher-api is running (after ${i}s)"
        break
    fi
    sleep 1
done

# Kill the background start-api.sh (it's stuck on docker logs -f)
kill -9 $TEACHER_PID 2>/dev/null || true
pkill -9 -f 'docker logs -f.*ruoyu-teacher-api' 2>/dev/null || true
echo ""

# Step 2: Restart Assistant Portal API
echo "--- Step 2: Restart ruoyu-assistant-api ---"
cd "$REPO/src/assistant_portal"
IDENTITY_APP_ID="$IDENTITY_APP_ID_ASSISTANT" \
IDENTITY_APP_SECRET="$IDENTITY_APP_SECRET_ASSISTANT" \
nohup bash start-api.sh > /tmp/assistant-api-start.log 2>&1 &
ASSISTANT_PID=$!
echo "assistant-api start-api.sh launched (PID=$ASSISTANT_PID)"

# Wait for container to be running (not restarting)
echo "Waiting for ruoyu-assistant-api to stabilize..."
for i in $(seq 1 30); do
    STATUS=$(docker inspect --format='{{.State.Status}}' ruoyu-assistant-api 2>/dev/null || echo "missing")
    if [ "$STATUS" = "running" ]; then
        echo "  ruoyu-assistant-api is running (after ${i}s)"
        break
    fi
    sleep 1
done

# Kill the background start-api.sh (it's stuck on docker logs -f)
kill -9 $ASSISTANT_PID 2>/dev/null || true
pkill -9 -f 'docker logs -f.*ruoyu-assistant-api' 2>/dev/null || true
echo ""

# Step 3: Restart web containers (they may have been down due to API dependency)
echo "--- Step 3: Restart ruoyu-teacher-web ---"
cd "$REPO/src/teacher_portal"
# start-web.sh doesn't have docker logs -f, so it should return
nohup bash start-web.sh > /tmp/teacher-web-start.log 2>&1 &
sleep 3
echo "teacher-web started"

echo "--- Step 4: Restart ruoyu-assistant-web ---"
cd "$REPO/src/assistant_portal"
nohup bash start-web.sh > /tmp/assistant-web-start.log 2>&1 &
sleep 3
echo "assistant-web started"
echo ""

# Step 5: Final status check
echo "=== Final Container Status ==="
docker ps --filter 'name=ruoyu-teacher-' --filter 'name=ruoyu-assistant-' --format 'table {{.Names}}\t{{.Status}}\t{{.Ports}}'

echo ""
echo "=== Done ==="
