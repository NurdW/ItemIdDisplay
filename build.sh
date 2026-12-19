#!/usr/bin/env bash
# Build ItemIdDisplay and copy the DLL into the SPT BepInEx plugins folder.
set -euo pipefail

export PATH="$HOME/.dotnet:$PATH"

GAME_DIR="/mnt/storage/non-steam-games/SPT/game"
PLUGIN_DIR="$GAME_DIR/BepInEx/plugins/ItemIdDisplay"
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

echo "Building..."
dotnet build "$HERE/ItemIdDisplay.csproj" -c Release

mkdir -p "$PLUGIN_DIR"
cp "$HERE/bin/Release/netstandard2.1/ItemIdDisplay.dll" "$PLUGIN_DIR/ItemIdDisplay.dll"

echo "Installed to: $PLUGIN_DIR/ItemIdDisplay.dll"
echo "To uninstall: delete the folder $PLUGIN_DIR"
