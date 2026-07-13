#!/bin/bash
set -e

# Jenkins LTS standalone server.
#
# IMPORTANT: Do NOT run this script directly from the repository checkout.
# The data volume is mounted at $SCRIPT_DIR/data, and Jenkins' JENKINS_HOME
# (workspaces, builds, plugins, secrets) can grow to many GB and must NOT
# live inside the git tree. Copy this entire directory to a deployment
# location outside the repo (e.g. /mnt/data1/env/07-jenkins/) and run it there:
#
#   cp -r script/env-script/07-jenkins /mnt/data1/env/
#   cd /mnt/data1/env/07-jenkins && bash start.sh
#
# First-time setup: after container starts, read the initial admin password
#   docker exec ruoyu-jenkins cat /var/jenkins_home/secrets/initialAdminPassword
# then open http://<host>:8080/ and complete the setup wizard.

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE_NAME="jenkins/jenkins:2.568.1-lts"
CONTAINER_NAME="ruoyu-jenkins"
VOLUME_PATH="$SCRIPT_DIR/data"
NETWORK_NAME="ruoyu-net"
JENKINS_WEB_PORT="8080"
JENKINS_AGENT_PORT="50000"

docker network inspect "$NETWORK_NAME" >/dev/null 2>&1 || docker network create "$NETWORK_NAME"

if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Container is already running, stopping it..."; docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Removing old container..."; docker rm "$CONTAINER_NAME"
fi

mkdir -p "${VOLUME_PATH}"

# Jenkins container runs as uid/gid 1000. Ensure the host data dir is writable
# by that user so JENKINS_HOME initialization does not fail with permission errors.
chown -R 1000:1000 "${VOLUME_PATH}" 2>/dev/null || \
    echo "[WARN] Cannot chown ${VOLUME_PATH} to 1000:1000 (need root). Jenkins may fail to start."

docker run -d \
  --name "$CONTAINER_NAME" \
  --restart unless-stopped \
  --network "$NETWORK_NAME" \
  -p "${JENKINS_WEB_PORT}:8080" \
  -p "${JENKINS_AGENT_PORT}:50000" \
  -e TZ=Asia/Shanghai \
  -e JAVA_OPTS="-Duser.timezone=Asia/Shanghai" \
  -v "${VOLUME_PATH}":/var/jenkins_home \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> Network: ${NETWORK_NAME}"
echo "-> Web UI: http://localhost:${JENKINS_WEB_PORT}/"
echo "-> JNLP agents: localhost:${JENKINS_AGENT_PORT}"
echo "-> Image: ${IMAGE_NAME}"
echo "-> Data: ${VOLUME_PATH}"
echo ""
echo "=== First-time setup ==="
echo "Initial admin password:"
echo "  docker exec ${CONTAINER_NAME} cat /var/jenkins_home/secrets/initialAdminPassword"
echo ""
echo "=== Real-time Logs ==="; docker logs -f -t "$CONTAINER_NAME"
