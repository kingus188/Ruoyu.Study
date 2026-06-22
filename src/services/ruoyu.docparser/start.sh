#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE_TAG="20260622"
IMAGE_NAME="ruoyu.docparser:${IMAGE_TAG}"
CONTAINER_NAME="ruoyu-docparser"
NETWORK_NAME="ruoyu-net"

HTTP_PORT="5013"

S3_ENDPOINT="http://ruoyu-seaweedfs:8333"
S3_ACCESS_KEY="seaweedfs_admin"
S3_SECRET_KEY="seaweedfs_admin"
S3_BUCKET="ruoyu-study"

MINERU_DEVICE="cpu"

# LLM enhancement - leave LLM_API_KEY empty to disable
LLM_API_KEY=""
LLM_API_URL="https://api.siliconflow.cn/v1/chat/completions"
LLM_MODEL="Qwen/Qwen2.5-7B-Instruct"

docker network inspect "$NETWORK_NAME" >/dev/null 2>&1 || docker network create "$NETWORK_NAME"

if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Container is already running, stopping it..."
    docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Removing old container..."
    docker rm "$CONTAINER_NAME"
fi

docker run -d \
  --name "$CONTAINER_NAME" \
  --restart unless-stopped \
  --network "$NETWORK_NAME" \
  -p "${HTTP_PORT}:${HTTP_PORT}" \
  -e TZ=Asia/Shanghai \
  -e DOCPARSER_PORT="${HTTP_PORT}" \
  -e S3_ENDPOINT="${S3_ENDPOINT}" \
  -e S3_ACCESS_KEY="${S3_ACCESS_KEY}" \
  -e S3_SECRET_KEY="${S3_SECRET_KEY}" \
  -e S3_BUCKET="${S3_BUCKET}" \
  -e MINERU_DEVICE="${MINERU_DEVICE}" \
  -e LLM_API_KEY="${LLM_API_KEY}" \
  -e LLM_API_URL="${LLM_API_URL}" \
  -e LLM_MODEL="${LLM_MODEL}" \
  -e LOG_LEVEL=INFO \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
docker logs -f -t "$CONTAINER_NAME"
