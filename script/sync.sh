#!/bin/bash
set -e

DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMG="alpine/git:latest"

# Get real user info to handle sudo cases properly
if [ -n "$SUDO_USER" ]; then
    RUN_UID=$(id -u "$SUDO_USER")
    RUN_GID=$(id -g "$SUDO_USER")
else
    RUN_UID=$(id -u)
    RUN_GID=$(id -g)
fi

DOCKER_CMD="docker run --rm -it --user $RUN_UID:$RUN_GID -e HOME=/app -w /app -v \"$DIR\":/app --entrypoint /bin/sh $IMG -c"

if [ -d "$DIR/.git" ]; then
    echo "   [Info] Resetting local changes and pulling latest..."
    eval "$DOCKER_CMD \"git config --local credential.helper store && git config --local --add safe.directory /app && git reset --hard HEAD && git clean -fd -e .git-credentials && git pull --rebase\""
    chmod +x "$DIR/.script/sync.sh"
    echo "   [Info] Setting execute permissions on scripts..."
    find "$DIR/.script/build-script" -name "*.sh" -exec chmod +x {} \;
    find "$DIR/.script/env-script" -name "*.sh" -exec chmod +x {} \;
else
    echo "   [Error] Not a git repository. Please clone first."
    exit 1
fi
