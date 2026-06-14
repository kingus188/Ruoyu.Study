#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"
DOCRETRIEVAL_DIR="$REPO_ROOT/src/services/ruoyu.docretrieval"
IMAGE_TAG="20260613"
IMAGE_NAME="ruoyu.docretrieval:${IMAGE_TAG}"
CONTAINER_NAME="ruoyu-docretrieval"

COMMON_DIR="$REPO_ROOT/src/services/ruoyu.common/src/Ruoyu.Study.Common"

HOST_CSProj="$DOCRETRIEVAL_DIR/src/Host/Ruoyu.Study.DocRetrieval.Host.csproj"

if [ ! -f "$HOST_CSProj" ]; then
    echo "Error: Host project not found: $HOST_CSProj"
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
echo "Building Unified Image: $IMAGE_NAME"
echo "Using Ruoyu.Study.DocRetrieval.Host project"
echo "Build context: $REPO_ROOT"
echo "=========================================="

docker build -f "$SCRIPT_DIR/.02-docretrieval.Dockerfile" -t "$IMAGE_NAME" "$REPO_ROOT"

echo "Unified image built: $IMAGE_NAME"

echo "Cleaning build cache..."
docker builder prune -af --force

echo "Done."
