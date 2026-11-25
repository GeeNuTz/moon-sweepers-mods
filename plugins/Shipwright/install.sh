#!/usr/bin/env bash
# Installs the Shipwright plugin into Moon Sweepers' BepInEx plugin folder.
# Reversible: uninstall = `rm -rf "<game>/BepInEx/plugins/Shipwright"`.
set -euo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
GAME="${GAME_DIR:-$HOME/.local/share/Steam/steamapps/common/Moon Sweepers}"
DLL="$HERE/bin/Release/Shipwright.dll"

[ -d "$GAME/BepInEx" ] || { echo "no BepInEx in: $GAME"; exit 1; }
[ -f "$DLL" ] || { echo "not built: $DLL"; echo "run: ../sdk/dotnet build -c Release"; exit 1; }

DEST="$GAME/BepInEx/plugins/Shipwright"
mkdir -p "$DEST"
rm -f "$DEST"/Shipwright.dll "$DEST"/Shipwright.pdb
cp "$DLL" "$DEST/Shipwright.dll"
for a in "$HERE"/assets/hovercraft.obj "$HERE"/assets/hovercraft.mtl; do [ -f "$a" ] && cp "$a" "$DEST/"; done

echo "installed: $DEST/Shipwright.dll"
echo "log:       $GAME/BepInEx/LogOutput.log"
echo "remove:    rm -rf '$DEST'"
