#!/bin/bash
set -e

# Jenkins LTS standalone server with Docker CLI pre-installed.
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
# via two mechanisms:
#   1. The custom image (built from Dockerfile) extends jenkins/jenkins:lts
#      and installs docker-ce-cli from Docker's official apt repository.
#      The official image does NOT ship the docker CLI binary; installing it
#      inside the image avoids the fontconfig breakage caused by mounting
#      host shared-lib directories over the container's.
#   2. /var/run/docker.sock is bind-mounted so `docker` commands inside the
#      container talk to the host daemon (DinD-free, no privileged mode).
#      The host docker group GID is injected via --group-add so the in-container
#      jenkins user (uid 1000) can access the socket without being root.
#
# The repo checkout is mounted read-only at /srv/repo so Jenkins Pipelines can
# read Jenkinsfile / build scripts / source without cloning the repo inside.

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
BASE_IMAGE="jenkins/jenkins:2.568.1-lts"
IMAGE_NAME="ruoyu-jenkins:custom"
CONTAINER_NAME="ruoyu-jenkins"
VOLUME_PATH="$SCRIPT_DIR/data"
NETWORK_NAME="ruoyu-net"
JENKINS_WEB_PORT="8080"
JENKINS_AGENT_PORT="50000"

# Host paths the container needs to see. The repo is mounted READ-ONLY so
# Jenkins Pipelines can read Jenkinsfile / build scripts / source from the
# checked-out code without having to clone the repo inside the container.
# Override REPO_PATH if your checkout lives elsewhere (see docs/development/jenkins-setup.md §8).
REPO_PATH="${REPO_PATH:-/mnt/data1/Ruoyu.Study}"
DOCKER_SOCK="${DOCKER_SOCK:-/var/run/docker.sock}"

# JCasC configuration file (lives next to this script). Mounted into the
# container at /var/jenkins_home/casc_configs/jenkins.yaml so the
# configuration-as-code plugin auto-creates the 4 pipeline jobs on startup.
JCASC_CONFIG="${SCRIPT_DIR}/jenkins.yaml"

# Discover the host docker group GID so we can add the jenkins user to it.
# Default to 990 (the GID observed on the Debian test VM) if discovery fails.
HOST_DOCKER_GID="${HOST_DOCKER_GID:-$(getent group docker 2>/dev/null | cut -d: -f3 || echo 990)}"
echo "Host docker group GID: ${HOST_DOCKER_GID}"

# Build the custom Jenkins image (with docker CLI) if it does not exist yet.
# The Dockerfile lives next to this script. Re-run with FORCE_REBUILD=1 to
# rebuild after editing the Dockerfile.
if ! docker image inspect "$IMAGE_NAME" >/dev/null 2>&1 || [ "${FORCE_REBUILD:-0}" = "1" ]; then
    echo "Building custom Jenkins image ${IMAGE_NAME} from ${BASE_IMAGE} ..."
    docker build -t "$IMAGE_NAME" "$SCRIPT_DIR"
    echo "Image ${IMAGE_NAME} built."
fi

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
[ -f "${JCASC_CONFIG}" ] || echo "[WARN] JCasC config not found at ${JCASC_CONFIG}; pipeline jobs will NOT be auto-created."

docker run -d \
  --name "$CONTAINER_NAME" \
  --restart unless-stopped \
  --network "$NETWORK_NAME" \
  -p "${JENKINS_WEB_PORT}:8080" \
  -p "${JENKINS_AGENT_PORT}:50000" \
  --group-add "${HOST_DOCKER_GID}" \
  -e TZ=Asia/Shanghai \
  -e JAVA_OPTS="-Duser.timezone=Asia/Shanghai" \
  -e CASC_JENKINS_CONFIG=/var/jenkins_home/casc_configs \
  -v "${VOLUME_PATH}":/var/jenkins_home \
  -v "${DOCKER_SOCK}":/var/run/docker.sock \
  -v "${REPO_PATH}":/srv/repo:ro \
  -v "${JCASC_CONFIG}":/var/jenkins_home/casc_configs/jenkins.yaml:ro \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> Network: ${NETWORK_NAME}"
echo "-> Web UI: http://localhost:${JENKINS_WEB_PORT}/"
echo "-> JNLP agents: localhost:${JENKINS_AGENT_PORT}"
echo "-> Image: ${IMAGE_NAME} (based on ${BASE_IMAGE})"
echo "-> Data: ${VOLUME_PATH}"
echo "-> Repo (read-only): ${REPO_PATH} -> /srv/repo"
echo "-> Docker socket: ${DOCKER_SOCK} (via --group-add ${HOST_DOCKER_GID})"
echo "-> Docker CLI: pre-installed in image (docker-ce-cli)"
echo "-> .NET SDK: pre-installed in image (see Dockerfile)"
echo "-> JCasC: ${JCASC_CONFIG} -> /var/jenkins_home/casc_configs/jenkins.yaml"
echo ""
echo "=== First-time setup ==="
echo "Initial admin password:"
echo "  docker exec ${CONTAINER_NAME} cat /var/jenkins_home/secrets/initialAdminPassword"
echo ""
echo "=== Real-time Logs ==="; docker logs -f -t "$CONTAINER_NAME"
