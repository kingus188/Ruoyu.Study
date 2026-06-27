#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE_NAME="grafana/loki:3.5.5"
CONTAINER_NAME="ruoyu-loki"
VOLUME_PATH="$SCRIPT_DIR/data"

if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Container is already running, stopping it..."; docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Removing old container..."; docker rm "$CONTAINER_NAME"
fi

mkdir -p "${VOLUME_PATH}"

# Write minimal Loki config (single-node, filesystem storage)
cat > "${VOLUME_PATH}/loki-config.yaml" <<'LOKI_CONFIG_EOF'
auth_enabled: false

server:
  http_listen_port: 3100
  grpc_listen_port: 9096

common:
  instance_addr: 127.0.0.1
  path_prefix: /loki
  storage:
    filesystem:
      chunks_directory: /loki/chunks
      rules_directory: /loki/rules
  ring:
    kvstore:
      store: inmemory

schema_config:
  configs:
    - from: 2020-10-24
      store: tsdb
      object_store: filesystem
      schema: v13
      index:
        prefix: index_
        period: 24h

storage_config:
  filesystem:
    directory: /loki/storage
  tsdb_shipper:
    active_index_directory: /loki/tsdb-index
    cache_location: /loki/tsdb-cache

limits_config:
  reject_old_samples: true
  reject_old_samples_max_age: 168h

analytics:
  reporting_enabled: false
LOKI_CONFIG_EOF

docker run -d \
  --name "$CONTAINER_NAME" \
  --restart unless-stopped \
  -p 3100:3100 \
  -e TZ=Asia/Shanghai \
  -v "${VOLUME_PATH}/loki-config.yaml":/etc/loki/local-config.yaml \
  -v "${VOLUME_PATH}":/loki \
  "$IMAGE_NAME" -config.file=/etc/loki/local-config.yaml

echo "${CONTAINER_NAME} started"
echo "-> Image: ${IMAGE_NAME}"
echo "-> HTTP: port 3100 (internal network only — ensure firewall blocks external 3100)"
echo "-> Data: ${VOLUME_PATH}"
echo "=== Real-time Logs ==="; docker logs -f -t "$CONTAINER_NAME"
