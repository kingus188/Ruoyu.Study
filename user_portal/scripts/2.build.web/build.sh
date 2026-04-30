#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
REPO_ROOT="$(cd "$SCRIPT_DIR/../../.." && pwd)"
PORTAL_DIR="$REPO_ROOT/user_portal"
DATE=$(date +%Y%m%d)
IMAGE_NAME="ruoyu.user.web:${DATE}"

if [ ! -f "$PORTAL_DIR/frontend/package.json" ]; then
    echo "Error: frontend/package.json not found: $PORTAL_DIR/frontend"
    exit 1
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
echo "Building Web Image: $IMAGE_NAME"
echo "Build context: $REPO_ROOT"
echo "=========================================="

docker build -f "$SCRIPT_DIR/Dockerfile" -t "$IMAGE_NAME" "$REPO_ROOT"

echo "Web image built: $IMAGE_NAME"

echo "Cleaning build cache..."
docker builder prune -af --force

echo "Done."
