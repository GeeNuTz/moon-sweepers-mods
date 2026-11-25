# Credits

## Runtime dependencies (not redistributed)

| project | licence | use |
|---|---|---|
| [BepInEx 6 (IL2CPP)](https://github.com/BepInEx/BepInEx) | LGPL-2.1 | plugin loader |
| [HarmonyX](https://github.com/BepInEx/HarmonyX) | MIT | method patching |
| [Il2CppInterop](https://github.com/BepInEx/Il2CppInterop) | LGPL-2.1 | managed bindings for IL2CPP |
| [MoonSweepers ModEngine](https://www.nexusmods.com/moonsweepers/mods/9) | — (third party) | generates interop assemblies at runtime |

## Reference

- **Moon Sweepers** by DragDropGames — game and API.
- **Moon Sweepers Expansion** (Nexus mod 170) — read as a reference for how vehicles, garage offers and model
  hooks are wired, and for its public notes to mod authors. No code from it is copied or shipped here; the
  vehicle-system map in `docs/NOTES-vehicles.md` is an independent reading of the game assembly's metadata.

## Assets

Shipwright builds its models procedurally at runtime. No third-party meshes, textures or audio are included.
