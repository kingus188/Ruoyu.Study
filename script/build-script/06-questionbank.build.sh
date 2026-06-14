#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"
PROJECT_DIR="$REPO_ROOT/src/services/ruoyu.questionBank"
IMAGE_TAG="20260501"
IMAGE_NAME="ruoyu.study.questionbank:${IMAGE_TAG}"
CONTAINER_NAME="ruoyu-questionbank"

if [ ! -f "$PROJECT_DIR/src/Host/Ruoyu.Study.QuestionBank.Host.csproj" ]; then
    echo "Error: Ruoyu.Study.QuestionBank.Host.csproj not found at $PROJECT_DIR/src/Host"
    exit 1
fi

echo "Using Ruoyu.Study.QuestionBank.Host project"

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

echo "Building image: $IMAGE_NAME"
docker build -f "$SCRIPT_DIR/.06-questionbank.Dockerfile" -t "$IMAGE_NAME" "$REPO_ROOT"

echo "Image built: $IMAGE_NAME"

echo "Cleaning build cache..."
docker builder prune -af --force

echo "Done."
