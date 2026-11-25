# Moon Sweepers — mods

Two BepInEx 6 plugins for **Moon Sweepers** (Steam app 5335510, Unity 6000.6 / IL2CPP).
Built against the Interop assemblies the ModEngine patcher generates at runtime.

| plugin | what it does | status |
|---|---|---|
| **Shipwright** | Replaces one vanilla vehicle's model with a hoverboard (or a bike). The vehicle stays a real vehicle: garage purchase, enter key, seats, save entry, co-op replication. | compiles; model swap not yet seen in-game |
| **Bang** | Fires a hitscan ray from the camera; on a co-op player it shoves the remote body and logs exactly what the avatar carries. | loads; effect unverified |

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

## License

MIT — see [LICENSE](LICENSE). Third-party components and references: [CREDITS.md](CREDITS.md).
