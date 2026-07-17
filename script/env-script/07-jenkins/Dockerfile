# Custom Jenkins image with Docker CLI, .NET 8 SDK, and Pipeline plugins.
#
# The official jenkins/jenkins:lts image does NOT include:
#   - the docker CLI binary  (needed to build/run containers on the host daemon)
#   - the .NET 8 SDK         (needed to run dotnet restore/test/publish in UT stages)
#   - the Workflow (Pipeline) plugin suite  (needed for flow-definition jobs)
#
# This Dockerfile installs all three:
#   1. docker-ce-cli from Aliyun's Docker CE apt mirror
#   2. .NET 8 SDK via Microsoft's dotnet-install script (uses Azure CN mirror)
#   3. Pipeline plugins (workflow-aggregator + git + JCasC + pipeline-utility-steps)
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

# Install .NET 8 SDK via Microsoft's dotnet-install script.
# Uses the Azure China mirror (mirror.bj.azure.cn) for faster downloads.
# The SDK is installed to /usr/share/dotnet and symlinked into /usr/bin.
# This lets Jenkinsfiles run `dotnet restore` / `dotnet test` directly in UT stages.
RUN curl -fsSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh \
    && chmod +x /tmp/dotnet-install.sh \
    && /tmp/dotnet-install.sh --channel 8.0 --install-dir /usr/share/dotnet \
    && rm /tmp/dotnet-install.sh \
    && ln -sf /usr/share/dotnet/dotnet /usr/bin/dotnet \
    && ln -sf /usr/share/dotnet/dotnet /usr/local/bin/dotnet

# Configure NuGet to use the Huawei Cloud mirror for faster package restores.
RUN mkdir -p /var/jenkins_home/.nuget/NuGet \
    && printf '<?xml version="1.0" encoding="utf-8"?>\n<configuration>\n  <packageSources>\n    <add key="huaweicloud" value="https://repo.huaweicloud.com/repository/nuget/v3/index.json" />\n  </packageSources>\n</configuration>\n' \
       > /var/jenkins_home/.nuget/NuGet/NuGet.Config \
    && chown -R 1000:1000 /var/jenkins_home/.nuget

# Pre-install Pipeline plugins via jenkins-plugin-cli.
# The base jenkins/jenkins:lts image does NOT include the Workflow (Pipeline)
# suite, so flow-definition jobs fail with CannotResolveClassException.
# The plugins.txt file lists the plugins (one "name:version" per line).
COPY plugins.txt /usr/share/jenkins/ref/plugins.txt
RUN jenkins-plugin-cli --plugin-file /usr/share/jenkins/ref/plugins.txt

USER jenkins

