#!/usr/bin/env bash
#==========
# doc-converter start script
#
# Independent of Ruoyu.Study start scripts.
# Starts the doc-converter container on ruoyu-net network.
# Expects the image to be built already (run build.sh first).
#==========

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SCRIPT_DIR"

IMAGE_NAME="doc-converter"
IMAGE_TAG="${IMAGE_TAG:-latest}"
CONTAINER_NAME="doc-converter"
HOST_PORT="${PORT:-5050}"
CONTAINER_PORT=5050

# Configurable via environment variables
MAX_CONCURRENCY="${MAX_CONCURRENCY:-3}"
CONVERSION_TIMEOUT="${CONVERSION_TIMEOUT:-60}"

echo "=========================================="
echo " Starting $CONTAINER_NAME"
echo "   Image:    $IMAGE_NAME:$IMAGE_TAG"
echo "   Port:     $HOST_PORT -> $CONTAINER_PORT"
echo "   Concurrency: $MAX_CONCURRENCY"
echo "   Timeout:  ${CONVERSION_TIMEOUT}s"
echo "=========================================="

# Stop and remove existing container if present
if docker ps -a --format '{{.Names}}' | grep -q "^${CONTAINER_NAME}$"; then
    echo "Stopping existing container..."
    docker rm -f "$CONTAINER_NAME" >/dev/null
fi

# Ensure ruoyu-net network exists (create if missing, ignore error if already exists)
docker network create ruoyu-net 2>/dev/null || true

# Run container
docker run -d \
    --name "$CONTAINER_NAME" \
    --network ruoyu-net \
    -p "${HOST_PORT}:${CONTAINER_PORT}" \
    -e PORT="$CONTAINER_PORT" \
    -e MAX_CONCURRENCY="$MAX_CONCURRENCY" \
    -e CONVERSION_TIMEOUT="$CONVERSION_TIMEOUT" \
    --restart unless-stopped \
    "$IMAGE_NAME:$IMAGE_TAG"

echo ""
echo "Container started: $CONTAINER_NAME"
echo "Health check: curl http://localhost:${HOST_PORT}/health"
echo ""
echo "Following logs (Ctrl+C to exit, container keeps running):"
docker logs -f "$CONTAINER_NAME"
