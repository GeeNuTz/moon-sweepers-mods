# Modding Moon Sweepers — collected reference

Everything known about building plugins for **Moon Sweepers 1.0.6** (build 2026-11-15), gathered from
the shipped mods' own documentation and from reading the game's assemblies. Verified claims are
marked; each section names its source.

## 1. The stack

| Piece | Version | Source |
|---|---|---|
| Game | 1.0.6 (917740c2, 2026-11-15) | `LogOutput.log`, Unity banner |
| Loader | BepInEx **6.0.0-be.791**, Unity.IL2CPP, win-x64 | [builds.bepinex.dev](https://builds.bepinex.dev) |
| Patcher | **MoonSweepers.ModEngine 1.0.2** — stock BepInEx cannot read metadata v108 without it | Nexus mod #9 |
| Framework (optional) | **MoonFramework 0.7.8** — buildings, cargo, machines, models, saves, co-op | Nexus mod #41 |
| Hot reload (optional) | **LunarLink 1.4.0** — reload/disable plugins in place, HTTP API, MCP | Nexus mod #158 |

Install order matters: BepInEx → ModEngine patcher → run the game once → everything else into
`BepInEx/plugins/<Name>/`. `Moon Framework` must stay in `plugins/`; LunarLink refuses it in `hot/`.

## 2. Three ways to extend the game

### 2.1 A normal BepInEx plugin
- Derive from `BasePlugin` (IL2CPP BepInEx), **not** `BaseUnityPlugin`.
- `BasePlugin` has no `Update`; per-frame work needs a MonoBehaviour:
  `ClassInjector.RegisterTypeInIl2Cpp<T>()` once, then `AddComponent<T>()` on the plugin.
- Patch with HarmonyX; `Harmony.PatchAll()` or explicit `AccessTools.Method` patches.
- Build against the game's interop DLLs (`BepInEx/interop`, `BepInEx/core`) and `net6.0`.

### 2.2 Moon Framework content (buildings, cargo, models)
Public API (`MoonFramework.xml`, 147 documented members):
`Moon.RegisterBuilding(BuildingSpec)`, `Moon.RegisterCargo(CargoSpec)`,
`BuildingSpec { Id, Name, Description, Category, Price, Body, SaveAs, Tint, Picture, Model,
Footprint, Height, Ports, Machine, OnView, Router, Panel, ListAfter }`,
`PortSpec.In/Out(name, position, direction)`, `Machine`, `MachinePanel`, `PowerGrid`, `Crew`.

`ModelSpec` takes an **OBJ** (`File`, `CollisionFile`, `Parts`, `Glow`) with its `.mtl` beside it,
Blender axes (X right, Y forward, Z up), metres, materials named after the game's own materials.
`Moon.AttachModel(parent, obj, parts)` builds the same kind of model **for things that are not
buildings: vehicles, props, effects** — the only documented vehicle path in the framework.

### 2.3 LunarLink hot plugins
A DLL in `BepInEx/hot/` with a public class (parameterless ctor) exposing, by name:

| Member | Role |
|---|---|
| `void Start(string state)` | runs after load; `state` is what the previous copy's `Stop()` returned |
| `string Stop()` | undo everything, return state for the next copy |
| `void Update()`, `LateUpdate()` | every frame |
| `string HandleHttp(method, path, query, body)` | answer paths you own, `null` otherwise |
| `string[] HttpHelp()` | one line per endpoint for `/help` and F9 |
| `static void Boot()` | once at game start: the only place to register Framework buildings/cargo |
| `static bool StartEarly` | `Start` before any world (for patching world loading) |
| `void WorldLoaded()` / `WorldUnloaded()` | world lifecycle, also called right after `Start` if a world exists |
| `string UpdateFeed()` | `github:you/repo` or an HTTPS `update.json` for in-game updates |

Rules that bite: one Harmony id and `UnpatchSelf()` in `Stop()`; destroy GameObjects you made;
`ClassInjector.IsTypeRegisteredInIl2Cpp<T>()` before registering your own types; buildings and
cargo only in `Boot()`; never ship the DLL in both `plugins/` and `hot/`.

The HTTP gateway is `127.0.0.1:8765` while a world is loaded: `GET /vehicles`, `GET /player`,
`GET /structures?x=&y=&z=&r=`, `POST /player/modify`, … (74 endpoints). Writes need a
`BepInEx/plugins/LunarLink/allow-writes` file. `GET /help` lists every path.

## 3. Game internals we rely on (read from `Assembly-CSharp.dll`, metadata v4.0.30319)

Catalogue — `MoonCleaners.MoonPrototypeCatalog`:
- `Item` (nested): `name, hint, work, width, depth, reach, speed, turn, capacity` (all settable).
- `Item V(string, Work, float width, float depth, int capacity, float price)` — factory.
- `Il2CppReferenceArray<Item> Vehicles { get; set; }` — **a fixed array with a setter**, so adding a
  vehicle means publishing a grown copy, not `Add`.
- Per-kind tables indexed by the same id: `AuthoredPrefab(int)`, `StorageKg(int)`, `Heft(int)`.
  A new id runs off the end of them unless they are answered for that id.

Model — `MoonCleaners.MoonPrototypeModels`:
- `GameObject Vehicle(int index, Transform parent)` builds every vanilla vehicle procedurally.
  Its result is a plain model at the world origin; the game positions it later, so anything that
  needs world coordinates must be measured at runtime, not inside this call.
- Materials are static fields: `shell`, `dark`, `orange`, `metal`, `cyan`, `glass`.
  URP shaders are stripped in this build — a replaced material without the game's own shader
  renders magenta or flat white.

Vehicle behaviour — `MoonCleaners.MoonPrototypeVehicle`:
- `IsDriven`, `Speed`, `ForwardSpeed`, `MaximumSpeed`, `CruiseSpeed`, `SpeedFactor { get; set; }`.
- Cleaning is a **property, not a component**: `Cleaning { get; set; }`, `CleaningEnabled`,
  `ToggleCleaning()`. Sweeping for components named Sweep/Brush/Clean finds nothing.
- Observed values in game: for 49 catalogue units, `MaximumSpeed 72.69`, `CruiseSpeed 53.85`,
  i.e. about **1.48 km/h per catalogue unit**, cruise ≈ 0.74 × max.

Garage — `MoonCleaners.MoonWorld` / `MoonGarageMenu`:
- `MoonWorld.GarageOffer { int vehicle; decimal price; string summary; }`,
  `GarageOffers` (array + setter), `GarageOfferFor(int)`, `GarageVehicleMask` (int bitmask).
- `MoonGarageMenu`: `Build()`, `Row(RectTransform, List<GarageOffer>, float, float, float)`,
  `static Sprite Render(int vehicle)`, `Click(Card)`, `Refresh()`.
  In this build the page does **not** call the `MoonWorld` getters; it builds its own
  `List<GarageOffer>` and renders it through `Row`, which is the working injection point.
  `Render` needs a sprite per vehicle; a new id has none until one is supplied.

Reference implementation for adding vehicles with custom models, portraits, upgrades and save
support: **Moon Sweepers Expansion** (`MSE.Vehicles.dll`) —
`Vehicles.VehicleDef { Index, Id, Name, Summary, Work, Speed, Turn, Cargo, StorageKg, Price,
UpgradePriceScale, VoiceOf, VoicePitch, Heft, Mass, CentreOfMassHeight, FastSteer, DeliverOutside,
CameraDistance, LaunchPoint, SeatDef[] Passengers, BuildTemplate, Portrait, Sweeper }`,
plus `GarageScroll`, `FleetGaragePagePatch`, `PriceScalePatch`. Its models are `.glb` under
`assets/models/vehicles/`, its portraits are `vehicles/vehicle_*.png` **rendered in game** from
those models.

## 4. Pitfalls, each one learned the hard way

1. **Config defaults never apply to an existing `.cfg`.** Changing `Config.Bind`'s default in code
   does nothing for a player who already has the file; write the value or migrate it.
2. **A field accessor cannot be patched.** `Harmony.Patch(typeof(MoonWorld).GetMethod("get_X"))
   throws `IL Compile Error` for auto-property getters on IL2CPP, and that exception aborts every
   patch registered after it — register the risky ones last or skip them.
3. **Harmony prefix parameters bind by name first.** A prefix argument named `index` will not bind
   to a target parameter called `vehicle`; use `__0`, `__1` positional names.
4. **Generic IL2CPP APIs are missing.** `AddComponent<T>`, `GetComponent<T>`, `FindObjectsOfType<T>`,
   `FindObjectOfType<T>` do not exist (stripped): use `Il2CppType.Of<T>()` overloads and
   `TryCast<T>()`.
5. **Lists and arrays differ.** `Il2CppReferenceArray<T>` is fixed (`Length`, indexer, `get_Item`);
   `Il2CppSystem.Collections.Generic.List<T>` needs `get_Item(i)`, not `[i]`.
6. **The input system is the new one only.** `UnityEngine.Input` throws; read
   `Keyboard.current.<key>Key.wasPressedThisFrame` or `InputSystem.actions.FindAction("Player/Move")`.
   Scroll arrives as a small accumulated delta (≈1 per notch), not 120.
7. **Saves are the risk.** A vehicle or building the plain game does not know makes a save that
   cannot be loaded without the mod; MSE's own history includes a save-loss bug. Keep backups.
8. **Vehicle ids clash.** MSE documents that Moon Skimmer occupies the same vehicle slot as its
   heavy hauler; a mod that adds a vehicle should claim an id beyond the vanilla 0–21 and check for
   other mods doing the same.

## 5. Building against the game

```xml
<Reference Include="Assembly-CSharp"      HintPath="$(GameDir)/BepInEx/interop/Assembly-CSharp.dll" Private="false" />
<Reference Include="Il2CppInterop.Runtime" HintPath="$(GameDir)/BepInEx/core/Il2CppInterop.Runtime.dll" Private="false" />
<!-- UnityEngine.* and Il2Cppmscorlib come from BepInEx/interop as well -->
```
`TargetFramework` `net6.0`, `GameDir` passed as a property (`-p:GameDir=...`), output copied to
`BepInEx/plugins/<Name>/` (or `BepInEx/hot/<Name>/` for hot builds).

For metadata exploration without a decompiler, any `System.Reflection.MetadataLoadContext` reader
works: this repo carries one at `tools/peek` (`peek <dll> types <regex>` / `members <Type>`), which
needs `PEEK_EXTRA=<game>/BepInEx/core:<game>/BepInEx/interop` to resolve interop references.


## 6. What exists online (checked 2026-11-26)

### Nexus Mods — the `moonsweepers` game section
| Mod | Page | Role |
|---|---|---|
| MoonSweepers BepInEx Patcher (ModEngine) 1.0.2 | [mods/9](https://www.nexusmods.com/moonsweepers/mods/9) | makes BepInEx 6 able to load this game at all — install first |
| Moon Framework 0.7.8 | [mods/41](https://www.nexusmods.com/moonsweepers/mods/41) | buildings, cargo, machines, models, saves, co-op library |
| Mod Manager 1.1.0 | [mods/42](https://www.nexusmods.com/moonsweepers/mods/42) | MODS button on the main menu; toggle/settings, applied next start |
| LunarLink 1.4.0 | [mods/158](https://www.nexusmods.com/moonsweepers/mods/158) | hot reload, HTTP API, MCP, in-game updates |
| Moon Sweepers Expansion 0.5.3 | [mods/170](https://www.nexusmods.com/moonsweepers/mods/170) | 11 feature modules, 3 custom vehicles, `.glb` models, compat layer |
| Moon Skimmer — Flying Vacuum Craft | [mods/114](https://www.nexusmods.com/moonsweepers/mods/114) | a flying vehicle mod (clashes with MSE's heavy hauler vehicle slot) |
| Lunar Roadster | [mods/64](https://www.nexusmods.com/moonsweepers/mods/64) | another vehicle mod, useful as a reference for garage art |

Also on the same section: Landmark Radar, Team Upgrades, Team Vehicles, Sleep, Logistics Fix,
Full Refunds, More Money save editor. The scene is small (single digits of files per week).

### The one public source tree worth reading: LunarLink
[github.com/swheettaos/lunarlink](https://github.com/swheettaos/lunarlink) — **GPL-3.0**, ~1.8 MB:
`src/LunarLink{,.Api,.Framework,.Perf,.Update,.Window,.Wrap}`, `samples/HelloHot`, `samples/WorldHot`,
`wiki/`, `docs/`, `tools/`, plus `Directory.Build.props` that lists every assembly a plugin needs.
Docs: [home](https://swheettaos.github.io/lunarlink/),
[hot-plugin contract](https://swheettaos.github.io/lunarlink/HOT_PLUGINS.html),
[API reference](https://swheettaos.github.io/lunarlink/api.html),
[wiki](https://github.com/swheettaos/lunarlink/wiki).
A shallow clone of it is kept locally at `ref/lunarlink-src` (not committed).

The hot-plugin sample, in full, is the best template for a new plugin: `Main.Start/Stop/Update`,
`HandleHttp`/`HttpHelp`, `UpdateFeed`, and a `HotHost : BasePlugin` that runs the same DLL as a
normal plugin. Its `Directory.Build.props` is the exact reference list to copy — BepInEx core,
Il2CppInterop, `Il2Cppmscorlib`, `Assembly-CSharp`, `Unity.TextMeshPro`, `UnityEngine.UI`,
`Unity.InputSystem`, and the physics/audio modules.

There is also a **non-BepInEx route**: the Moon Sweepers **Mod Loader**, a one-click installer that
loads every DLL from the game's `Mods` folder. Several mods (Team Upgrades, Team Vehicles, Sleep,
Logistics Fix, Full Refunds) target it instead of BepInEx. It does not help with Harmony-style
plugins, and Steam updates silently switch it off.

### Third-party guides (fan sites, use for orientation only)
- [togame.io — Moon Sweepers mods](https://togame.io/b/moon-sweepers-mods/): explains why stock
  BepInEx fails (Unity 6000.6 / **IL2CPP metadata 108** vs Cpp2IL's 106) and the two modding routes.
- [beatcopgame — best mods](https://beatcopgame.com/best-moon-sweepers-mods/),
  [rosenberryrooms — best mods](https://www.rosenberryrooms.com/best-moon-sweepers-mods/):
  curated lists, no technical detail.
- [xmodhub (Chinese)](https://www.xmodhub.cn/game-mods/moon-sweepers-mods/moonsweepers-bepinex-patcher/):
  patcher walkthrough.
- [Discord](https://discord.do/moon-sweepers/) for the game's community.

Looking for other source trees: a GitHub search for `moon-sweepers` returns ~570 repositories,
almost all **SEO fan pages** (JavaScript/HTML guide sites), not code — verified by language and
file layout on `moon-sweepers-co-op`, `moon-sweepers-enhancement-suite` and
`moon-sweepers-conveyor-capsule-troubleshooting`. Treat those as untrusted text, not as examples.

## 7. Sources

- Moon Sweepers Expansion 0.5.3 manual (`MoonSweepersExpansion-README.txt`) and `assets/CREDITS.md`.
- Moon Framework 0.7.8 `MoonFramework.xml` (147 members) and `INSTALL.txt`.
- LunarLink 1.4.0 pages: [home](https://swheettaos.github.io/lunarlink/),
  [writing a hot plugin](https://swheettaos.github.io/lunarlink/HOT_PLUGINS.html),
  [API reference](https://swheettaos.github.io/lunarlink/api.html),
  [wiki](https://github.com/swheettaos/lunarlink/wiki).
- Fan/guide sites above, read for orientation only.
- `Assembly-CSharp.dll` metadata (SHA-256 `2f499511f2a206ba842ab897bb4fc18ff2882e15a1a870977e9da9248cc67604`).
