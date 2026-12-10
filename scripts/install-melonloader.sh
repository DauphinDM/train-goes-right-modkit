#!/usr/bin/env bash
set -euo pipefail

GAME_DIR="${GAME_DIR:-$HOME/.local/share/Steam/steamapps/common/Train Goes Right Demo}"
ML_VERSION="${ML_VERSION:-0.7.3}"
DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet6}"
TMP_DIR="$(mktemp -d)"
trap 'rm -rf "$TMP_DIR"' EXIT

if [[ ! -d "$GAME_DIR" ]]; then
  echo "Game directory not found: $GAME_DIR" >&2
  exit 1
fi

if pgrep -f "TrainGoesRight.x86_64" >/dev/null 2>&1; then
  echo "Close Train Goes Right before installing MelonLoader." >&2
  exit 1
fi

if [[ ! -d "$DOTNET_ROOT/shared/Microsoft.NETCore.App/6.0.36" ]]; then
  echo "Installing .NET 6.0.36 runtime to $DOTNET_ROOT"
  curl -fsSL https://dot.net/v1/dotnet-install.sh -o "$TMP_DIR/dotnet-install.sh"
  bash "$TMP_DIR/dotnet-install.sh" --runtime dotnet --version 6.0.36 --install-dir "$DOTNET_ROOT"
fi

if [[ ! -d "$GAME_DIR/MelonLoader" ]]; then
  echo "Downloading MelonLoader $ML_VERSION"
  curl -fsSL -o "$TMP_DIR/melonloader.zip" \
    "https://github.com/LavaGang/MelonLoader/releases/download/v${ML_VERSION}/MelonLoader.Linux.x64.zip"
  unzip -oq "$TMP_DIR/melonloader.zip" -d "$GAME_DIR"
  echo "MelonLoader installed in $GAME_DIR"
else
  echo "MelonLoader already present in $GAME_DIR"
fi
