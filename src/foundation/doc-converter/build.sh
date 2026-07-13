#!/usr/bin/env bash
#==========
# doc-converter build script
#
# Independent of Ruoyu.Study build pipeline (script/build-script/).
# This script only builds the Docker image, does NOT start a container.
# To start the container, use start.sh in the same directory.
#==========

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SCRIPT_DIR"

IMAGE_NAME="doc-converter"
IMAGE_TAG="${IMAGE_TAG:-latest}"

echo "=========================================="
echo " Building $IMAGE_NAME:$IMAGE_TAG"
echo "=========================================="

docker build -t "$IMAGE_NAME:$IMAGE_TAG" .

echo ""
echo "Build completed: $IMAGE_NAME:$IMAGE_TAG"
echo "To start the container, run: ./start.sh"
