#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
PROJECT_DIR="$SCRIPT_DIR/../../../backend/QuantumZhou.Identity"
IMAGE_TAG="20260501"
IMAGE_NAME="quantumzhou.identity:${IMAGE_TAG}"
CONTAINER_NAME="quantumzhou-identity"

if [ ! -f "$PROJECT_DIR/QuantumZhou.Identity.sln" ]; then
    echo "Error: QuantumZhou.Identity.sln not found at $PROJECT_DIR"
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
echo "=========================================="

docker build -f "$SCRIPT_DIR/Dockerfile" -t "$IMAGE_NAME" "$PROJECT_DIR"

echo "Unified image built: $IMAGE_NAME"

echo "Cleaning build cache..."
docker builder prune -af --force

echo "Done."
