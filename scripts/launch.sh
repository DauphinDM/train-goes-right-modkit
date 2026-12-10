#!/usr/bin/env bash
set -euo pipefail

GAME_DIR="${GAME_DIR:-$HOME/.local/share/Steam/steamapps/common/Train Goes Right Demo}"
DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet6}"

if [[ ! -x "$GAME_DIR/TrainGoesRight.x86_64" ]]; then
  echo "Game binary not found in $GAME_DIR" >&2
  exit 1
fi

if [[ ! -d "$DOTNET_ROOT/shared/Microsoft.NETCore.App/6.0.36" ]]; then
  echo "Warning: expected .NET 6.0.36 under $DOTNET_ROOT" >&2
fi

cd "$GAME_DIR"
export DOTNET_ROOT
export SteamAppId=4178440
export SteamGameId=4178440
export LD_LIBRARY_PATH="$PWD:${LD_LIBRARY_PATH:-}"
export LD_PRELOAD="MelonLoader.Bootstrap.so:${LD_PRELOAD:-}"

exec ./TrainGoesRight.x86_64 "$@"
