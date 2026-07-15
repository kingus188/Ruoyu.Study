#!/bin/bash
# 01b-doc-converter.build.sh
# Build the doc-converter foundation service image (FastAPI + LibreOffice).
# Must run BEFORE 02-doclibrary.build.sh because doclibrary depends on doc-converter at runtime.
#
# This script delegates to the doc-converter's own build.sh (src/foundation/doc-converter/build.sh)
# to avoid duplicating the build logic. The image tag is "latest" (matching start.sh default).

set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"
DOC_CONVERTER_DIR="$REPO_ROOT/src/foundation/doc-converter"

if [ ! -f "$DOC_CONVERTER_DIR/build.sh" ]; then
    echo "Error: doc-converter build.sh not found at $DOC_CONVERTER_DIR/build.sh"
    exit 1
fi

CONTAINER_NAME="doc-converter"
IMAGE_NAME="doc-converter:20260713"

# Stop and remove existing container if present (image rebuild requires it)
if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Container is already running, stopping it..."
    docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Removing old container..."
    docker rm "$CONTAINER_NAME"
fi

# Remove existing image if present
IMAGE_EXISTS=$(docker images -q "$IMAGE_NAME" 2>/dev/null)
if [ -n "$IMAGE_EXISTS" ]; then
    echo "Image $IMAGE_NAME already exists, removing..."
    docker rmi "$IMAGE_NAME" || {
        echo "Error: Failed to remove existing image $IMAGE_NAME. It may be in use by a container."
        exit 1
    }
fi

echo "=========================================="
echo "Building: $IMAGE_NAME"
echo "Build context: $DOC_CONVERTER_DIR"
echo "=========================================="

# Delegate to doc-converter's own build.sh
cd "$DOC_CONVERTER_DIR"
bash build.sh

echo "Image built: $IMAGE_NAME"
echo "Done."
