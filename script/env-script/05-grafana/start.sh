#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE_NAME="grafana/grafana:12.0.0"
CONTAINER_NAME="ruoyu-grafana"
VOLUME_PATH="$SCRIPT_DIR/data"

# Loki data source URL (override if Loki runs on another host)
LOKI_URL="${LOKI_URL:-http://localhost:3100}"

if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Container is already running, stopping it..."; docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Removing old container..."; docker rm "$CONTAINER_NAME"
fi

mkdir -p "${VOLUME_PATH}"

# Provision Loki as a data source on first startup
mkdir -p "${VOLUME_PATH}/provisioning/datasources"
cat > "${VOLUME_PATH}/provisioning/datasources/loki.yaml" <<EOF
apiVersion: 1
datasources:
  - name: Loki
    type: loki
    access: proxy
    url: ${LOKI_URL}
    isDefault: true
    editable: true
EOF

docker run -d \
  --name "$CONTAINER_NAME" \
  --restart unless-stopped \
  -p 3000:3000 \
  -e TZ=Asia/Shanghai \
  -e GF_SECURITY_ADMIN_USER=admin \
  -e GF_SECURITY_ADMIN_PASSWORD=admin \
  -e GF_PATHS_PROVISIONING=/var/lib/grafana/provisioning \
  -v "${VOLUME_PATH}":/var/lib/grafana \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> Image: ${IMAGE_NAME}"
echo "-> HTTP: port 3000 (admin/admin)"
echo "-> Data: ${VOLUME_PATH}"
echo "-> Loki data source: ${LOKI_URL} (override with LOKI_URL env var)"
echo "=== Real-time Logs ==="; docker logs -f -t "$CONTAINER_NAME"
