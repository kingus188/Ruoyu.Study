#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"
DOCPARSER_DIR="$REPO_ROOT/src/services/ruoyu.docparser"
IMAGE_TAG="20260622"
IMAGE_NAME="ruoyu.docparser:${IMAGE_TAG}"
CONTAINER_NAME="ruoyu-docparser"

if [ ! -f "$DOCPARSER_DIR/src/Dockerfile" ]; then
    echo "Error: Dockerfile not found: $DOCPARSER_DIR/src/Dockerfile"
    exit 1
fi

if [ ! -f "$DOCPARSER_DIR/src/pyproject.toml" ]; then
    echo "Error: pyproject.toml not found: $DOCPARSER_DIR/src/pyproject.toml"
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
echo "Building Image: $IMAGE_NAME"
echo "Dockerfile: $DOCPARSER_DIR/src/Dockerfile"
echo "Build context: $REPO_ROOT"
echo "=========================================="

docker build -f "$DOCPARSER_DIR/src/Dockerfile" -t "$IMAGE_NAME" "$REPO_ROOT"

echo "Image built: $IMAGE_NAME"

echo "Cleaning build cache..."
docker builder prune -af --force

echo "Done."
