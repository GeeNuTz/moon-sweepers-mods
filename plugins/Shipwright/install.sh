#!/usr/bin/env bash
# Installs Shipwright into BepInEx/plugins (settings show up in ModManager / LunarLink).
set -euo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
GAME="${GAME_DIR:-$HOME/.local/share/Steam/steamapps/common/Moon Sweepers}"
DLL="$HERE/bin/Release/Shipwright.dll"
[ -d "$GAME/BepInEx" ] || { echo "no BepInEx in: $GAME"; exit 1; }
[ -f "$DLL" ] || { echo "not built: $DLL"; exit 1; }

DEST="$GAME/BepInEx/plugins/Shipwright"
rm -rf "$GAME/BepInEx/hot/Shipwright"
mkdir -p "$DEST"
cp "$DLL" "$DEST/Shipwright.dll"
for a in "$HERE"/assets/hovercraft.obj "$HERE"/assets/hovercraft.mtl "$HERE"/assets/vehicles_hovercraft.png; do [ -f "$a" ] && cp "$a" "$DEST/"; done
echo "installed: $DEST"
