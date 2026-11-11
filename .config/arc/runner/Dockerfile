# Runner image for the ARC scale set `rise-build`.
# Official actions-runner image (Ubuntu 24.04, user `runner` UID 1001, git, curl, jq,
# Docker CLI + buildx) plus what the Rise pipelines need: the .NET 10 SDK and python3
# (used by .github/workflows/notify.yaml).
#
# Built and pushed by .github/workflows/runner-image.yaml. Bump RUNNER_VERSION when a
# new actions/runner release comes out (GitHub stops accepting very old runners), then
# update the image tag in .config/arc/values-rise-build.yaml.
ARG RUNNER_VERSION=2.338.2
FROM ghcr.io/actions/actions-runner:${RUNNER_VERSION}

USER root

RUN apt-get update \
    && apt-get install -y --no-install-recommends python3 \
    && rm -rf /var/lib/apt/lists/*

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
