# Moon Sweepers — how vehicles actually work (reverse-engineered 2026-11-25)

Sources: `Assembly-CSharp.dll` (interop, game 1.0.6) + `MSE.Vehicles.dll` 0.5.3 (Moon Sweepers
Expansion). Read with a metadata inspector, not guessed.

## The model

A vehicle is **not a spawnable object**. It is a record in the game's tables plus a
`MoonOwnedVehicle` created by a garage purchase:

```
game tables (vehicle definitions)  →  garage offer  →  MoonGarageMenu.cards
        → purchase (team dollars)  →  MoonOwnedVehicle { vehicle, garage, upgrades, owner }
        → saved with the shift, recallable at any garage, upgrades bought there
```

Consequences:
- Entering a vehicle, seats, save persistence and co-op replication all hang off
  `MoonOwnedVehicle`. A hand-made Rigidbody can never be entered, and its position gets
  fought by the character controller (measured: the prop drifted 194 m away in 10 s).
- "Give Vehicle" mods don't spawn anything either — they run the garage purchase with the
  price lifted for one sale.

## Game API surface (verified member refs)

| member | signature |
|---|---|
| `MoonWorld.GarageOffers` | `get` → list of offers |
| `MoonGarageMenu.cards` | `get` → garage card list |
| `MoonOwnedVehicle` | `vehicle` (int kind), `garage`, `upgrades`, `owner`, `Storage` |
| `MoonVehicleUpgrades` | `Applies(???, int) -> bool`, `Price(???, int, int) -> money` |
| `MoonWorld` | `WalletDollars(string)`, `SetTeamDollars(money)`, `SaveProgress(bool)`, `OwnedChanged()` |
| `MoonWorld.VehicleUpgradesVersion` | int, backing field `_VehicleUpgradesVersion` |
| `MoonPrototypeVehicle` | `IsDriven`, `CruiseOn`, `Owner`, `DriftTurn/DriftGrip/driftRelease`, `airControl`, `tipped`, `groundNormal`, `wheelDust`, `lights`, `_SpeedFactor`, `_TurnRate`, `appliedUpgrades` |
| `MoonWalker` | `TestControlsActive`, `UIBlocked`, `Building` — the local player/controller facade |

## What MSE does (MSE.Vehicles.dll, 170 types)

- `VehiclesPlugin : BasePlugin` → `Boot : MonoBehaviour` → `Feature` → `Fleet*`
- `Content.RegisterAll()` — static: builds the vehicle **definitions** as objects
  (`newobj` ctor, then 20+ field writes) — id `22`, `23`, `24`, then name/description strings,
  price (8000 / 24000 / 4500), speed (4.6 / 4 / 15), plus a per-vehicle **model delegate**
  (`ldftn` → `Func`, kept in a static) and floats for handling.
- `GameTables.Pin(int)` / `Pin<T>(T)` / `String(string)` / `Set(table, index, value)` —
  writes a value into a table at a stride (`sizeof` 24/32 bytes per row). This is how a
  definition is planted into the game's own table.
- Patches: `ModelPatch.Prefix(int kind, ..., ref model)` — **swaps the model per vehicle
  kind**; `FleetEnterPatch`; `GarageScrollOpenPatch`; `StoragePatch`; `PriceScalePatch`;
  `FleetUpgradeLevelPatch`; `AppliesPatch`.
- `Fleet` (68 methods): fleet state, `Unit`, `Phase`, `Mark`; `FleetJob` runs jobs;
  `FleetMap`/`FleetUi`/`FleetRemote` are the UI and networked side; `FleetBackup` snapshots.

### IL2CPP rules from MSE's own mod-author doc

1. Walk game lists with `_items` / `_size`, **not** `foreach`.
2. Structs the interop wraps as classes (`PanelSpec`) must be read from the node's memory,
   not through the wrapper — reading the wrapper gives stale/zero values.
3. Cross-mod APIs are facades found by reflection, never a hard DLL reference.

## What this means for a hoverboard

1. Define the board as a **vehicle kind** and pin it into the tables (`GameTables.Pin`).
2. Give it a model via the model hook (`ModelPatch` on the game side) — a deck mesh with a
   real material, wheels optional.
3. Let the **garage** hand it out (`MoonOwnedVehicle`), then the game gives enter prompt,
   seats, save and co-op replication for free.
4. Handling belongs to `MoonPrototypeVehicle` (drift/turn/air-control fields exist), not to a
   custom spring.

Building a custom `MoonPrototypeVehicle` from scratch is not required — the kind selects the
handling and the model hook supplies the look.

## Dead end, recorded so it is not repeated

Custom rigidbody + raycast spring + pinning `player.position`:
- self-hit raycast → violent bounce; probe below the deck → ray starts underground → no lift;
- generic IL2CPP methods (`AddComponent<T>`, `FindObjectOfType<T>`, `ReadValue<T>`) throw
  `TypeInitializationException` on `MethodInfoStoreGeneric_*` — use the `Il2CppType` overloads;
- URP shaders are stripped → default material renders magenta;
- writing the player transform is reverted by the character controller every step.

All of that disappears once the object is a real vehicle.
