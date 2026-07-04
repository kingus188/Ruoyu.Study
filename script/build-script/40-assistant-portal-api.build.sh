#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"
PORTAL_DIR="$REPO_ROOT/src/assistant_portal"
COMMON_DIR="$REPO_ROOT/src/services/ruoyu.common/src/Ruoyu.Study.Common"
IMAGE_TAG="20260704"
IMAGE_NAME="ruoyu.assistant.api:${IMAGE_TAG}"
CONTAINER_NAME="ruoyu-assistant-api"

if [ ! -f "$PORTAL_DIR/backend/AssistantWebApi/AssistantWebApi.csproj" ]; then
    echo "Error: AssistantWebApi.csproj not found under build context: $PORTAL_DIR/backend/AssistantWebApi"
    exit 1
fi

if [ ! -f "$COMMON_DIR/Ruoyu.Study.Common.csproj" ]; then
    echo "Error: Common project not found: $COMMON_DIR"
    exit 1
fi

if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Container is already running, stopping it..."
    docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Removing old container..."
    docker rm "$CONTAINER_NAME"
fi

IMAGE_EXISTS=$(docker images -q "$IMAGE_NAME" 2>/dev/null)

if [ -n "$IMAGE_EXISTS" ]; then
    echo "Image $IMAGE_NAME already exists, attempting to remove..."
    if ! docker rmi "$IMAGE_NAME"; then
        echo "Error: Failed to remove existing image $IMAGE_NAME. It may be in use by a container."
        exit 1
    fi
    echo "Existing image removed."
fi

echo "=========================================="
echo "Building API Image: $IMAGE_NAME"
echo "Build context: $REPO_ROOT"
echo "=========================================="

docker build -f "$PORTAL_DIR/backend/AssistantWebApi/Dockerfile" -t "$IMAGE_NAME" "$REPO_ROOT"

echo "API image built: $IMAGE_NAME"

echo "Cleaning build cache..."
docker builder prune -af --force

echo "Done."
