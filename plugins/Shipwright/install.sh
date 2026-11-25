#!/usr/bin/env bash
# Installs Shipwright. Prefers BepInEx/hot/ (LunarLink hot reload); falls back to plugins/.
set -euo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
GAME="${GAME_DIR:-$HOME/.local/share/Steam/steamapps/common/Moon Sweepers}"
DLL="$HERE/bin/Release/Shipwright.dll"
[ -d "$GAME/BepInEx" ] || { echo "no BepInEx in: $GAME"; exit 1; }
[ -f "$DLL" ] || { echo "not built: $DLL"; exit 1; }

if [ -d "$GAME/BepInEx/hot" ]; then
  DEST="$GAME/BepInEx/hot/Shipwright"
  rm -rf "$GAME/BepInEx/plugins/Shipwright"
else
  DEST="$GAME/BepInEx/plugins/Shipwright"
fi
mkdir -p "$DEST"
cp "$DLL" "$DEST/Shipwright.dll"
for a in "$HERE"/assets/hovercraft.obj "$HERE"/assets/hovercraft.mtl; do [ -f "$a" ] && cp "$a" "$DEST/"; done
echo "installed: $DEST"
