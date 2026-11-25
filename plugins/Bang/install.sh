#!/usr/bin/env bash
# Installs the Bang plugin into Moon Sweepers' BepInEx plugin folder.
# Reversible: uninstall = `rm -rf "<game>/BepInEx/plugins/Bang"`.
set -euo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
GAME="${GAME_DIR:-$HOME/.local/share/Steam/steamapps/common/Moon Sweepers}"
DLL="$HERE/bin/Release/Bang.dll"

[ -d "$GAME/BepInEx" ] || { echo "no BepInEx in: $GAME"; exit 1; }
[ -f "$DLL" ] || { echo "not built: $DLL"; echo "run: ../sdk/dotnet build -c Release"; exit 1; }

DEST="$GAME/BepInEx/plugins/Bang"
mkdir -p "$DEST"
rm -f "$DEST"/Bang.dll "$DEST"/Bang.pdb
cp "$DLL" "$DEST/Bang.dll"

echo "installed: $DEST/Bang.dll"
echo "log:       $GAME/BepInEx/LogOutput.log"
echo "remove:    rm -rf '$DEST'"
