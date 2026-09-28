#!/bin/bash
# Setup script for the Claude Code cloud environment: installs the .NET SDK and restores packages.
# Paste this into the environment's Setup script field (it does not need the repo on disk to install the SDK).
# dot.net/v1/dotnet-install.sh is blocked by the default network policy (builds.dotnet.microsoft.com answers 403),
# so the SDK comes from the Ubuntu archive; global.json (10.0.100, rollForward latestFeature) accepts its 10.0.x.
set -euo pipefail

export DEBIAN_FRONTEND=noninteractive
export DOTNET_CLI_TELEMETRY_OPTOUT=1

if ! command -v dotnet >/dev/null 2>&1; then
  apt-get update -qq || true   # third-party PPAs may be denied; the Ubuntu archive is what is needed
  apt-get install -y -qq dotnet-sdk-10.0
fi

if root=$(git rev-parse --show-toplevel 2>/dev/null) && [ -f "$root/Wandcrawl.slnx" ]; then
  (cd "$root" && dotnet restore)
fi
