FROM mcr.microsoft.com/dotnet/sdk:10.0
USER root
RUN apt-get update && apt-get install -y --no-install-recommends bash ca-certificates curl git sudo python3 python3-pip build-essential \
    && rm -rf /var/lib/apt/lists/* \
    && useradd --create-home --shell /bin/bash developer \
    && echo 'developer ALL=(ALL) NOPASSWD:ALL' > /etc/sudoers.d/developer \
    && chmod 0440 /etc/sudoers.d/developer \
    && dotnet workload install maui-android android \
    && apt-get update && apt-get install -y --no-install-recommends openjdk-17-jdk unzip \
    && curl -fsSL -o /tmp/android-tools.zip https://dl.google.com/android/repository/commandlinetools-linux-15859902_latest.zip \
    && mkdir -p /opt/android-sdk/cmdline-tools \
    && unzip -q /tmp/android-tools.zip -d /opt/android-sdk/cmdline-tools \
    && mv /opt/android-sdk/cmdline-tools/cmdline-tools /opt/android-sdk/cmdline-tools/latest \
    && yes | /opt/android-sdk/cmdline-tools/latest/bin/sdkmanager --licenses >/dev/null \
    && /opt/android-sdk/cmdline-tools/latest/bin/sdkmanager "platform-tools" "platforms;android-35" "platforms;android-36" "build-tools;35.0.0" "build-tools;36.0.0" \
    && rm -f /tmp/android-tools.zip \
    && su - developer -c "curl -fsSL https://chatgpt.com/codex/install.sh | bash" \
    && curl -fsSL https://deb.nodesource.com/setup_22.x | bash - \
    && apt-get update && apt-get install -y --no-install-recommends nodejs \
    && npm install -g @github/copilot \
    && printf '%s\n' '#!/bin/sh' 'if [ "$1" = "--yolo" ]; then shift; exec /home/developer/.local/bin/codex --dangerously-bypass-approvals-and-sandbox "$@"; fi' 'exec /home/developer/.local/bin/codex "$@"' > /usr/local/bin/codex \
    && chmod 0755 /usr/local/bin/codex \
    && mkdir -p /home/developer/.nuget/packages /home/developer/.dotnet /home/developer/.cache /home/developer/.local \
    && chown -R developer:developer /home/developer \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /workspace/project
USER developer
ENV ANDROID_HOME=/opt/android-sdk ANDROID_SDK_ROOT=/opt/android-sdk
ENV PATH=/usr/local/bin:/home/developer/.local/bin:$PATH DOTNET_CLI_TELEMETRY_OPTOUT=1
CMD ["bash"]

















