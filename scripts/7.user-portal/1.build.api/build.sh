#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
REPO_ROOT="$(cd "$SCRIPT_DIR/../../.." && pwd)"
PORTAL_DIR="$REPO_ROOT/user_portal"
IDENTITY_CONTRACT_DIR="$REPO_ROOT/backend/QuantumZhou.Identity/backend/Contract"
STUDENT_CONTRACT_DIR="$REPO_ROOT/backend/ruoyu.student/src/Contract"
MISTAKE_CONTRACT_DIR="$REPO_ROOT/backend/ruoyu.mistake/src/Contract"
MISTAKE_COMPONENTS_DIR="$REPO_ROOT/backend/ruoyu.mistake/src/Components"
IMAGE_TAG="20260501"
IMAGE_NAME="ruoyu.user.api:${IMAGE_TAG}"
CONTAINER_NAME="ruoyu-user-api"

if [ ! -f "$PORTAL_DIR/UserPortal.sln" ]; then
    echo "Error: UserPortal.sln not found under build context: $PORTAL_DIR"
    echo "Expected repository layout: <repo-root>/user_portal plus backend contracts."
    exit 1
fi

if [ ! -f "$IDENTITY_CONTRACT_DIR/QuantumZhou.Identity.Contract.csproj" ]; then
    echo "Error: Identity contract project not found: $IDENTITY_CONTRACT_DIR"
    exit 1
fi

if [ ! -f "$STUDENT_CONTRACT_DIR/Ruoyu.Study.Student.Contract.csproj" ]; then
    echo "Error: Student contract project not found: $STUDENT_CONTRACT_DIR"
    exit 1
fi

if [ ! -f "$MISTAKE_CONTRACT_DIR/Ruoyu.Study.Mistake.Contract.csproj" ]; then
    echo "Error: Mistake contract project not found: $MISTAKE_CONTRACT_DIR"
    exit 1
fi

if [ ! -f "$MISTAKE_COMPONENTS_DIR/Ruoyu.Study.Mistake.Components.csproj" ]; then
    echo "Error: Mistake components project not found: $MISTAKE_COMPONENTS_DIR"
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

docker build -f "$SCRIPT_DIR/Dockerfile" -t "$IMAGE_NAME" "$REPO_ROOT"

echo "API image built: $IMAGE_NAME"

echo "Cleaning build cache..."
docker builder prune -af --force

echo "Done."
