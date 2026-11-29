# Moon Sweepers — mods

Two BepInEx 6 plugins for **Moon Sweepers** (Steam app 5335510, Unity 6000.6 / IL2CPP).
Built against the Interop assemblies the ModEngine patcher generates at runtime.

| plugin | what it does | status |
|---|---|---|
| **Shipwright** | Adds a hovercraft as its own catalogue vehicle: garage card with its own portrait and price, buy / callback / storage through the game's own systems, 100 km/h, no cleaning, flight on the vehicle's physics. | in game, **work in progress**: the body loads as a mesh but its scale and orientation are wrong (renders as a sliver), so it is not shipped as install-ready |
| **Bang** | Fires a hitscan ray from the camera; on a co-op player it shoves the remote body and logs exactly what the avatar carries. | loads; shipped as install-ready ($Drive: Mods/Moon Sweepers/Bang); co-op effect not yet verified by a second player |

## How Shipwright works (and why this way)

In Moon Sweepers a vehicle is **not a spawned object**. It is a catalogue entry (`MoonPrototypeCatalog.Vehicles`),
sold by a garage, which creates a `MoonOwnedVehicle` — that object owns the enter prompt, the seats, the save
record and the co-op replication.

The model for every vehicle comes from a single method:

```csharp
MoonPrototypeModels.Vehicle(int kind, Transform parent)   // builds the vanilla vehicle from primitives
```

Shipwright Harmony-prefixes that method for one catalogue kind and returns its own model instead. Everything
else — physics, seats, saving, networking — remains the game's. The model is built with the game's own
`Part` / `Box` / `Cylinder` / `Rod` helpers and `Mat(name, Color)` materials, so it shades like the rest of
the game rather than rendering magenta (URP shaders are stripped from the build).

This replaced an earlier attempt that spawned its own Rigidbody platform. That approach cannot work: the
character controller does not know the object exists, model materials are missing, and the player's transform
is written back by the controller every frame. `docs/NOTES-vehicles.md` records the details.

## Install

1. BepInEx 6 (IL2CPP) plus the ModEngine patcher must already run this game — Shipwright is a normal plugin.
2. Build (see below) and copy `Shipwright.dll` to `BepInEx/plugins/Shipwright/`.
3. Launch, then read `BepInEx/LogOutput.log`: the plugin prints the whole vehicle catalogue and which kind it
   targeted.

## Configure

`BepInEx/config/geenutz.moonsweepers.shipwright.cfg`

| key | default | meaning |
|---|---|---|
| `Model.Mode` | `hoverboard` | `hoverboard`, `bike` or `off` |
| `Model.MatchName` | `ride` | case-insensitive substring of the catalogue name to replace |

## Build

The game's interop assemblies are required and are not shipped here:

```sh
# once per machine: .NET 8 SDK
cd plugins/Shipwright
dotnet build -c Release          # uses $(GameDir), override with -p:GameDir=/path/to/Moon Sweepers
```

## Layout

```
plugins/Shipwright/   model replacement (Harmony)
plugins/Bang/         hitscan ray + remote-avatar probe
docs/NOTES-vehicles.md  reverse-engineered map of the vehicle system
```

## Compatibility

- Requires the ModEngine patcher: stock BepInEx cannot read this game's metadata (v108).
- Shipwright changes a *model*, not stats. Vehicle upgrades, prices and handling are untouched.
- Do not run two mods that replace the same vehicle kind's model at once.

## Credits & thanks

Runtime dependencies, none of them redistributed here:

- [BepInEx 6 (IL2CPP)](https://github.com/BepInEx/BepInEx) — plugin loader (LGPL-2.1)
- [HarmonyX](https://github.com/BepInEx/HarmonyX) — method patching (MIT)
- [Il2CppInterop](https://github.com/BepInEx/Il2CppInterop) — managed bindings for IL2CPP (LGPL-2.1)
- **MoonSweepers ModEngine** ([Nexus mod 9](https://www.nexusmods.com/moonsweepers/mods/9)) — generates
  the interop assemblies at runtime; without it stock BepInEx cannot read this game's metadata

References and thanks:

- **Moon Sweepers** by DragDropGames — the game and its API.
- **Moon Sweepers Expansion** (Nexus mod 170) — read as a reference for how vehicles, garage offers
  and model hooks are wired, and for its public notes to mod authors. No code from it is copied.
- Thanks to the BepInEx team for keeping IL2CPP modding alive, to the ModEngine author for solving
  the metadata-version problem this game has, and to the Moon Sweepers modding community for the
  notes that made the vehicle system legible.

## License

MIT — see [LICENSE](LICENSE). Third-party components and references: [CREDITS.md](CREDITS.md).
