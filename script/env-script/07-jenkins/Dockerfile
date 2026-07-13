# Custom Jenkins image with Docker CLI pre-installed.
#
# The official jenkins/jenkins:lts image does NOT include the docker CLI.
# Jenkins Pipelines need to call `docker` to build images and run containers
# against the host Docker daemon (via bind-mounted /var/run/docker.sock).
#
# We install only docker-ce-cli (not the full docker engine) from Docker's
# official apt repository. The host lib bind-mount approach was rejected
# because mounting /usr/lib/x86_64-linux-gnu overwrites the Jenkins image's
# fontconfig, causing "Fontconfig head is null" at startup.
#
# Build:  docker build -t ruoyu-jenkins:custom script/env-script/07-jenkins/
# (start.sh builds this automatically when the image is missing.)

FROM jenkins/jenkins:2.568.1-lts

USER root

# Install Docker CLI from Docker's official apt repository.
# Only the CLI is needed; the daemon runs on the host and is reached
# via the bind-mounted /var/run/docker.sock.
RUN apt-get update \
    && apt-get install -y --no-install-recommends \
        ca-certificates \
        curl \
        gnupg \
    && install -m 0755 -d /etc/apt/keyrings \
    && curl -fsSL https://download.docker.com/linux/debian/gpg \
        -o /etc/apt/keyrings/docker.asc \
    && chmod a+r /etc/apt/keyrings/docker.asc \
    && echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.asc] https://download.docker.com/linux/debian $(. /etc/os-release && echo "$VERSION_CODENAME") stable" \
        > /etc/apt/sources.list.d/docker.list \
    && apt-get update \
    && apt-get install -y --no-install-recommends \
        docker-ce-cli \
    && rm -rf /var/lib/apt/lists/*

USER jenkins
