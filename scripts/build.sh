#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")/.."

GAME_DIR="${GAME_DIR:-$HOME/.local/share/Steam/steamapps/common/Train Goes Right Demo}"

dotnet build TrainGoesRight.ModKit.csproj -c Release -p:GameDir="$GAME_DIR"
dotnet build src/Bootstrap/TrainGoesRight.ModKit.Bootstrap.csproj -c Release -p:GameDir="$GAME_DIR"

echo "Built:"
echo "  bin/Release/net6.0/TrainGoesRight.ModKit.dll"
echo "  src/Bootstrap/bin/Release/net6.0/TrainGoesRight.ModKit.Bootstrap.dll"
