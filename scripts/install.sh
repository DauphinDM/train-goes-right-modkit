#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")/.."

GAME_DIR="${GAME_DIR:-$HOME/.local/share/Steam/steamapps/common/Train Goes Right Demo}"
RUNTIME="bin/Release/net6.0/TrainGoesRight.ModKit.dll"
BOOTSTRAP="src/Bootstrap/bin/Release/net6.0/TrainGoesRight.ModKit.Bootstrap.dll"

if [[ ! -d "$GAME_DIR" ]]; then
  echo "Game directory not found: $GAME_DIR" >&2
  echo "Set GAME_DIR to the Train Goes Right install directory." >&2
  exit 1
fi

if [[ ! -d "$GAME_DIR/MelonLoader" ]]; then
  echo "MelonLoader is not installed in $GAME_DIR" >&2
  echo "Run scripts/install-melonloader.sh first." >&2
  exit 1
fi

if [[ ! -f "$RUNTIME" || ! -f "$BOOTSTRAP" ]]; then
  echo "Build output missing. Run scripts/build.sh first." >&2
  exit 1
fi

mkdir -p "$GAME_DIR/Mods/ModKit" "$GAME_DIR/UserLibs"
cp "$RUNTIME" "$GAME_DIR/Mods/ModKit/TrainGoesRight.ModKit.dll"
cp "$RUNTIME" "$GAME_DIR/UserLibs/TrainGoesRight.ModKit.dll"
cp "$BOOTSTRAP" "$GAME_DIR/Mods/TrainGoesRight.ModKit.Bootstrap.dll"

echo "Installed ModKit to $GAME_DIR/Mods"
