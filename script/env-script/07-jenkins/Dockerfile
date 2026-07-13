# Custom Jenkins image with Docker CLI and Pipeline plugins pre-installed.
#
# The official jenkins/jenkins:lts image does NOT include:
#   - the docker CLI binary  (needed to build/run containers on the host daemon)
#   - the Workflow (Pipeline) plugin suite  (needed for flow-definition jobs)
#
# This Dockerfile installs both:
#   1. docker-ce-cli from Aliyun's Docker CE apt mirror
#   2. Pipeline plugins (workflow-aggregator + git + JCasC) via jenkins-plugin-cli
#
# The host lib bind-mount approach was rejected because mounting
# /usr/lib/x86_64-linux-gnu overwrites the Jenkins image's fontconfig,
# causing "Fontconfig head is null" at startup.
#
# Chinese mirrors (Aliyun) are used for Debian apt and Docker CE apt
# repositories to accelerate downloads inside China.
#
# Build:  docker build -t ruoyu-jenkins:custom script/env-script/07-jenkins/
# (start.sh builds this automatically when the image is missing.)

FROM jenkins/jenkins:2.568.1-lts

USER root

# Switch Debian apt sources to Aliyun mirror for faster downloads in China.
# The Jenkins image is based on Debian trixie; sed replaces the host in the
# existing sources.list rather than overwriting the whole file.
RUN sed -i 's|deb.debian.org|mirrors.aliyun.com|g' /etc/apt/sources.list.d/*.sources 2>/dev/null \
    || sed -i 's|deb.debian.org|mirrors.aliyun.com|g' /etc/apt/sources.list 2>/dev/null \
    || true

# Install Docker CLI from Aliyun's Docker CE mirror.
# Only the CLI is needed; the daemon runs on the host and is reached
# via the bind-mounted /var/run/docker.sock.
RUN apt-get update \
    && apt-get install -y --no-install-recommends \
        ca-certificates \
        curl \
        gnupg \
    && install -m 0755 -d /etc/apt/keyrings \
    && curl -fsSL https://mirrors.aliyun.com/docker-ce/linux/debian/gpg \
        -o /etc/apt/keyrings/docker.asc \
    && chmod a+r /etc/apt/keyrings/docker.asc \
    && echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.asc] https://mirrors.aliyun.com/docker-ce/linux/debian $(. /etc/os-release && echo "$VERSION_CODENAME") stable" \
        > /etc/apt/sources.list.d/docker.list \
    && apt-get update \
    && apt-get install -y --no-install-recommends \
        docker-ce-cli \
    && rm -rf /var/lib/apt/lists/*

# Pre-install Pipeline plugins via jenkins-plugin-cli.
# The base jenkins/jenkins:lts image does NOT include the Workflow (Pipeline)
# suite, so flow-definition jobs fail with CannotResolveClassException.
# The plugins.txt file lists the plugins (one "name:version" per line).
COPY plugins.txt /usr/share/jenkins/ref/plugins.txt
RUN jenkins-plugin-cli --plugin-file /usr/share/jenkins/ref/plugins.txt

USER jenkins
