#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE_NAME="grafana/grafana:12.0.0"
CONTAINER_NAME="ruoyu-grafana"
MEMORY_LIMIT="512m"
VOLUME_PATH="$SCRIPT_DIR/data"
PROVISIONING_DIR="$SCRIPT_DIR/conf/provisioning"

if [ ! -d "$PROVISIONING_DIR" ]; then
    echo "Error: Grafana provisioning directory not found at $PROVISIONING_DIR"
    exit 1
fi

if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Container is already running, stopping it..."; docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Removing old container..."; docker rm "$CONTAINER_NAME"
fi

mkdir -p "${VOLUME_PATH}"
# Grafana 容器内以 UID 472 (grafana user) 运行，宿主机目录需授权
chown -R 472:472 "${VOLUME_PATH}" 2>/dev/null || echo "[WARN] chown 非致命失败(属主通常已正确)，继续"

docker run -d \
  --name "$CONTAINER_NAME" \
  --restart unless-stopped \
  --memory "${MEMORY_LIMIT}" \
  --log-opt max-size=50m \
  --log-opt max-file=3 \
  --add-host=host.docker.internal:host-gateway \
  -p 3000:3000 \
  -e TZ=Asia/Shanghai \
  -e GF_SECURITY_ADMIN_USER=admin \
  -e GF_SECURITY_ADMIN_PASSWORD=admin \
  -e GF_PATHS_PROVISIONING=/var/lib/grafana/provisioning \
  -v "${VOLUME_PATH}":/var/lib/grafana \
  -v "${PROVISIONING_DIR}":/var/lib/grafana/provisioning \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> Image: ${IMAGE_NAME}"
echo "-> HTTP: port 3000 (admin/admin)"
echo "-> Config: ${PROVISIONING_DIR}"
echo "-> Data: ${VOLUME_PATH}"
echo "-> Loki data source: see conf/provisioning/datasources/loki.yaml (edit url if Loki runs on another host)"
echo "=== Real-time Logs ==="; docker logs -f -t "$CONTAINER_NAME"
