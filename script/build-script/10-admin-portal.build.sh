#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"
PORTAL_DIR="$REPO_ROOT/src/admin_portal"
IMAGE_TAG="20260502"
IMAGE_NAME="ruoyu.admin:${IMAGE_TAG}"
CONTAINER_NAME="ruoyu-admin"

if [ ! -f "$PORTAL_DIR/backend/Admin.WebApi/Admin.WebApi.csproj" ]; then
    echo "Error: Admin.WebApi.csproj not found under build context: $PORTAL_DIR/backend/Admin.WebApi"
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
echo "Using Admin.WebApi project"
echo "Build context: $REPO_ROOT"
echo "=========================================="

docker build -f "$PORTAL_DIR/backend/Admin.WebApi/Dockerfile" -t "$IMAGE_NAME" "$REPO_ROOT"

echo "Unified image built: $IMAGE_NAME"

# ==================== Web Container Build ====================

WEB_IMAGE_TAG="20260502"
WEB_IMAGE_NAME="ruoyu.admin.web:${WEB_IMAGE_TAG}"
WEB_CONTAINER_NAME="ruoyu-admin-web"

if [ ! -f "$PORTAL_DIR/frontend/package.json" ]; then
    echo "Error: frontend/package.json not found: $PORTAL_DIR"
    exit 1
fi

if [ -n "$(docker ps -q --filter "name=^/${WEB_CONTAINER_NAME}$")" ]; then
    echo "Web container is already running, stopping it..."
    docker stop "$WEB_CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${WEB_CONTAINER_NAME}$")" ]; then
    echo "Removing old web container..."
    docker rm "$WEB_CONTAINER_NAME"
fi

WEB_IMAGE_EXISTS=$(docker images -q "$WEB_IMAGE_NAME" 2>/dev/null)

if [ -n "$WEB_IMAGE_EXISTS" ]; then
    echo "Web image $WEB_IMAGE_NAME already exists, attempting to remove..."
    if ! docker rmi "$WEB_IMAGE_NAME"; then
        echo "Error: Failed to remove existing web image $WEB_IMAGE_NAME. It may be in use by a container."
        exit 1
    fi
    echo "Existing web image removed."
fi

echo "=========================================="
echo "Building Web Image: $WEB_IMAGE_NAME"
echo "Build context: $REPO_ROOT"
echo "=========================================="

docker build -f "$PORTAL_DIR/frontend/Dockerfile" -t "$WEB_IMAGE_NAME" "$REPO_ROOT"

echo "Web image built: $WEB_IMAGE_NAME"

echo "Cleaning build cache..."
docker builder prune -af --force

echo "Done."
