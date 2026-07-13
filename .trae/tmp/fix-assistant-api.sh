#!/bin/bash
# fix-assistant-api.sh
# Minimal script to restart ONLY assistant-api with credentials

source /tmp/portal-creds.sh

echo "AppId=$IDENTITY_APP_ID_ASSISTANT"
echo "Secret=${IDENTITY_APP_SECRET_ASSISTANT:0:10}..."

# Stop and remove old container
docker stop ruoyu-assistant-api 2>/dev/null || true
docker rm ruoyu-assistant-api 2>/dev/null || true

# Run start-api.sh in background (it blocks on docker logs -f)
cd /mnt/data1/Ruoyu.Study/src/assistant_portal
IDENTITY_APP_ID="$IDENTITY_APP_ID_ASSISTANT" \
IDENTITY_APP_SECRET="$IDENTITY_APP_SECRET_ASSISTANT" \
bash start-api.sh > /tmp/assistant-api-start.log 2>&1 &
START_PID=$!

# Wait for container to be running (up to 40s)
for i in $(seq 1 40); do
    STATUS=$(docker inspect --format='{{.State.Status}}' ruoyu-assistant-api 2>/dev/null || echo "missing")
    if [ "$STATUS" = "running" ]; then
        echo "SUCCESS: running after ${i}s"
        break
    fi
    [ $i -eq 40 ] && echo "TIMEOUT: status=$STATUS"
    sleep 1
done

# Kill the background start-api.sh (stuck on docker logs -f)
kill -9 $START_PID 2>/dev/null || true
pkill -9 -f 'docker logs.*ruoyu-assistant-api' 2>/dev/null || true

# Verify env vars
echo ""
echo "=== Env vars in new container ==="
docker inspect ruoyu-assistant-api --format '{{range .Config.Env}}{{println .}}{{end}}' 2>/dev/null | grep -i identity

echo ""
echo "=== Final status ==="
docker ps --filter 'name=ruoyu-assistant-api' --format '{{.Names}}: {{.Status}}'
