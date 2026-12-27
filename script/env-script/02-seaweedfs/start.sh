#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE_NAME="chrislusf/seaweedfs:4.21"
CONTAINER_NAME="ruoyu-seaweedfs"
MEMORY_MIB=512
MEMORY_LIMIT="${MEMORY_MIB}m"
VOLUME_PATH="$SCRIPT_DIR/data"
S3_HOST_PORT="${SEAWEEDFS_S3_PORT:-8333}"

# Validate before stopping the running server. Leave Go defaults alone unless
# the operator has measured an appropriate budget for this node.
runtime_args=()
if [[ -n ${SEAWEEDFS_GO_MEMORY_MIB:-} ]]; then
    if [[ ! $SEAWEEDFS_GO_MEMORY_MIB =~ ^[1-9][0-9]{0,2}$ ]] ||
        (( SEAWEEDFS_GO_MEMORY_MIB >= MEMORY_MIB )); then
        echo "SEAWEEDFS_GO_MEMORY_MIB must be a positive integer below $MEMORY_MIB" >&2
        exit 2
    fi
    runtime_args+=(-e "GOMEMLIMIT=${SEAWEEDFS_GO_MEMORY_MIB}MiB")
fi
if [[ -n ${SEAWEEDFS_GO_MAX_PROCS:-} ]]; then
    if [[ ! $SEAWEEDFS_GO_MAX_PROCS =~ ^[1-9][0-9]{0,3}$ ]]; then
        echo "SEAWEEDFS_GO_MAX_PROCS must be a positive integer up to 9999" >&2
        exit 2
    fi
    runtime_args+=(-e "GOMAXPROCS=${SEAWEEDFS_GO_MAX_PROCS}")
fi

mkdir -p "${VOLUME_PATH}"

if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
    docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    docker rm "$CONTAINER_NAME"
fi

docker run -d \
  --name "$CONTAINER_NAME" \
  --restart unless-stopped \
  --memory "${MEMORY_LIMIT}" \
  --log-opt max-size=50m \
  --log-opt max-file=3 \
  -p "${S3_HOST_PORT}:8333" \
  "${runtime_args[@]}" \
  -e TZ=Asia/Shanghai \
  -v "${VOLUME_PATH}":/data \
  -v "${SCRIPT_DIR}/s3.json":/etc/seaweedfs/s3.json:ro \
  "$IMAGE_NAME" server -s3 -s3.config=/etc/seaweedfs/s3.json -dir=/data

