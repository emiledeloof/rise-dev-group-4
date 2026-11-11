# Runner image for the ARC scale sets `rise-build` and `rise-deploy`.
# Official actions-runner image (Ubuntu 24.04, user `runner` UID 1001, git, curl, jq,
# Docker CLI + buildx) plus what the Rise pipelines need:
#   - .NET 10 SDK                 builds and tests
#   - python3                     .github/workflows/notify.yaml
#   - openssh-client              git over SSH with the release deploy key (update-manifest)
#   - kubectl                     the staging rollout (deploy-test-env)
#
# Built and pushed by .github/workflows/runner-image.yaml. Bump RUNNER_VERSION when a
# new actions/runner release comes out (GitHub stops accepting very old runners), then
# update the image tags in .config/arc/values-rise-*.yaml.
ARG RUNNER_VERSION=2.338.2
FROM ghcr.io/actions/actions-runner:${RUNNER_VERSION}

# kubectl must be within one minor version of the cluster (k3s 1.37). The newest patch
# release of this minor version is installed and checked against its published checksum.
ARG KUBECTL_MINOR=1.37

USER root

RUN apt-get update \
    && apt-get install -y --no-install-recommends python3 openssh-client \
    && rm -rf /var/lib/apt/lists/*

RUN set -eux; \
    KUBECTL_VERSION="$(curl -fsSL "https://dl.k8s.io/release/stable-${KUBECTL_MINOR}.txt")"; \
    curl -fsSLo /usr/local/bin/kubectl "https://dl.k8s.io/release/${KUBECTL_VERSION}/bin/linux/amd64/kubectl"; \
    echo "$(curl -fsSL "https://dl.k8s.io/release/${KUBECTL_VERSION}/bin/linux/amd64/kubectl.sha256")  /usr/local/bin/kubectl" | sha256sum -c -; \
    chmod 0755 /usr/local/bin/kubectl; \
    kubectl version --client

ENV DOTNET_ROOT=/usr/share/dotnet \
    DOTNET_NOLOGO=1 \
    DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
ENV PATH="${PATH}:${DOTNET_ROOT}"

RUN curl -fsSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh \
    && bash /tmp/dotnet-install.sh --channel 10.0 --install-dir "${DOTNET_ROOT}" \
    && rm /tmp/dotnet-install.sh \
    && dotnet --info

USER runner
