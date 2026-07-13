#!/bin/bash
# restart-portals.sh
# Restart teacher-api, teacher-web, assistant-api, assistant-web with Identity App credentials

set -e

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

# Step 1: Restart Teacher Portal API
echo "--- Step 1: Restart ruoyu-teacher-api ---"
cd "$REPO/src/teacher_portal"
IDENTITY_APP_ID="$IDENTITY_APP_ID_TEACHER" \
IDENTITY_APP_SECRET="$IDENTITY_APP_SECRET_TEACHER" \
bash start-api.sh
echo "teacher-api started"
echo ""

# Step 2: Restart Assistant Portal API
echo "--- Step 2: Restart ruoyu-assistant-api ---"
cd "$REPO/src/assistant_portal"
IDENTITY_APP_ID="$IDENTITY_APP_ID_ASSISTANT" \
IDENTITY_APP_SECRET="$IDENTITY_APP_SECRET_ASSISTANT" \
bash start-api.sh
echo "assistant-api started"
echo ""

# Step 3: Restart Teacher Portal Web
echo "--- Step 3: Restart ruoyu-teacher-web ---"
cd "$REPO/src/teacher_portal"
bash start-web.sh
echo "teacher-web started"
echo ""

# Step 4: Restart Assistant Portal Web
echo "--- Step 4: Restart ruoyu-assistant-web ---"
cd "$REPO/src/assistant_portal"
bash start-web.sh
echo "assistant-web started"
echo ""

# Step 5: Wait for stabilization
echo "--- Step 5: Waiting 15s for containers to stabilize ---"
sleep 15

# Step 6: Check status
echo "--- Step 6: Container status ---"
docker ps --filter 'name=ruoyu-teacher-' --filter 'name=ruoyu-assistant-' --format 'table {{.Names}}\t{{.Status}}\t{{.Ports}}'

echo ""
echo "=== Restart complete ==="
echo "Next: run run-all-tests.sh"
