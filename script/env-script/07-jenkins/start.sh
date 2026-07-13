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
#
# This container can drive host Docker (to build images and run containers)
# via three bind-mounts on top of the base Jenkins image:
#   1. /var/run/docker.sock  — the Docker daemon socket, so `docker` commands
#      inside the container talk to the host daemon (DinD-free, no privileged mode).
#   2. /usr/bin/docker + the two shared-lib dirs it links against — the official
#      jenkins/jenkins:lts image does NOT ship the docker CLI binary, so we mount
#      the host binary and its native deps read-only to make `docker` executable
#      inside the container.
#   3. the repo checkout (read-only) at /srv/repo — so Jenkins Pipelines can read
#      Jenkinsfile / build scripts / source without cloning the repo inside.
#
# The host docker group GID is injected via --group-add so the in-container
# jenkins user (uid 1000) can access the socket without being root.

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE_NAME="jenkins/jenkins:2.568.1-lts"
CONTAINER_NAME="ruoyu-jenkins"
VOLUME_PATH="$SCRIPT_DIR/data"
NETWORK_NAME="ruoyu-net"
JENKINS_WEB_PORT="8080"
JENKINS_AGENT_PORT="50000"

# Host paths the container needs to see. The repo is mounted READ-ONLY so
# Jenkins Pipelines can read Jenkinsfile / build scripts / source from the
# checked-out code without having to clone the repo inside the container.
# Override via env vars if your layout differs.
REPO_PATH="${REPO_PATH:-/mnt/data1/Ruoyu.Study}"
DOCKER_SOCK="${DOCKER_SOCK:-/var/run/docker.sock}"

# The official jenkins/jenkins:lts image does NOT include the docker CLI.
# We bind-mount the host docker binary + its native shared libraries read-only
# so `docker` is callable inside the container. These paths are Debian/Ubuntu
# defaults; override via env vars on other distros if `which docker` differs.
DOCKER_BIN="${DOCKER_BIN:-/usr/bin/docker}"
DOCKER_LIB_DIR="${DOCKER_LIB_DIR:-/usr/lib/x86_64-linux-gnu}"
DOCKER_LIB_DIR2="${DOCKER_LIB_DIR2:-/lib/x86_64-linux-gnu}"

# Discover the host docker group GID so we can add the jenkins user to it.
# Default to 990 (the GID observed on the Debian test VM) if discovery fails.
HOST_DOCKER_GID="${HOST_DOCKER_GID:-$(getent group docker 2>/dev/null | cut -d: -f3 || echo 990)}"
echo "Host docker group GID: ${HOST_DOCKER_GID}"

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

# Sanity checks for the bind-mount sources.
[ -e "${DOCKER_SOCK}" ] || echo "[WARN] Docker socket not found at ${DOCKER_SOCK}; docker commands from inside Jenkins will fail."
[ -d "${REPO_PATH}" ] || echo "[WARN] Repo path not found at ${REPO_PATH}; Jenkins will not be able to read Jenkinsfile/scripts."
[ -x "${DOCKER_BIN}" ] || echo "[WARN] Host docker binary not found at ${DOCKER_BIN}; docker commands from inside Jenkins will fail."
[ -d "${DOCKER_LIB_DIR}" ] || echo "[WARN] Host lib dir not found at ${DOCKER_LIB_DIR}; docker CLI may fail to start."
[ -d "${DOCKER_LIB_DIR2}" ] || echo "[WARN] Host lib dir not found at ${DOCKER_LIB_DIR2}; docker CLI may fail to start."

docker run -d \
  --name "$CONTAINER_NAME" \
  --restart unless-stopped \
  --network "$NETWORK_NAME" \
  -p "${JENKINS_WEB_PORT}:8080" \
  -p "${JENKINS_AGENT_PORT}:50000" \
  --group-add "${HOST_DOCKER_GID}" \
  -e TZ=Asia/Shanghai \
  -e JAVA_OPTS="-Duser.timezone=Asia/Shanghai" \
  -v "${VOLUME_PATH}":/var/jenkins_home \
  -v "${DOCKER_SOCK}":/var/run/docker.sock \
  -v "${REPO_PATH}":/srv/repo:ro \
  -v "${DOCKER_BIN}":/usr/bin/docker:ro \
  -v "${DOCKER_LIB_DIR}":/usr/lib/x86_64-linux-gnu:ro \
  -v "${DOCKER_LIB_DIR2}":/lib/x86_64-linux-gnu:ro \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> Network: ${NETWORK_NAME}"
echo "-> Web UI: http://localhost:${JENKINS_WEB_PORT}/"
echo "-> JNLP agents: localhost:${JENKINS_AGENT_PORT}"
echo "-> Image: ${IMAGE_NAME}"
echo "-> Data: ${VOLUME_PATH}"
echo "-> Repo (read-only): ${REPO_PATH} -> /srv/repo"
echo "-> Docker socket: ${DOCKER_SOCK} (via --group-add ${HOST_DOCKER_GID})"
echo "-> Docker CLI: ${DOCKER_BIN} + libs (read-only)"
echo ""
echo "=== First-time setup ==="
echo "Initial admin password:"
echo "  docker exec ${CONTAINER_NAME} cat /var/jenkins_home/secrets/initialAdminPassword"
echo ""
echo "=== Real-time Logs ==="; docker logs -f -t "$CONTAINER_NAME"
