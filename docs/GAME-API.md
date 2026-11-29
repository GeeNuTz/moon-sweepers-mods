# GAME API — what the game itself gives the mod

Source: `BepInEx/interop/Assembly-CSharp.dll`, decompiled with `ilspycmd`. Bodies are native stubs,
so this is **identifiers and members**, not arithmetic. Full class: `docs/MoonWalker.cs`.

## MoonWalker — the player/camera anchor (4002 lines)

| member | why we need it |
|---|---|
| `mountedVehicle` | the craft you are on; the only reliable way to find it each frame |
| `viewCamera` | the camera actually used in game |
| `CameraAtEyes` | first-person vs external: Moon Skimmer gates its camera work on this |
| `previousVehicleRotation`, `heading` | what Moon Skimmer restores in its `MoonWalker.LateUpdate` patch so the camera does not swing when the craft leaves the vanilla path |
| `Overview`, `Survey`, `CloseUp`, `Travelling`, `Knocked` | camera modes that must suppress custom vehicle camera behaviour |
| `cameraView` | current view enum |

## Vehicle side

`MoonPrototypeVehicle`: `IsDriven`, `Enter()`, `Exit()`, `FitDriverControls(MoonWorld)`,
`DriverControls(ref float, ref bool)`, `ReleaseDriverControls()`, `WheelsOnGround`, `WheelCount`,
`wheel`, `wheels`, `steer`, `_Steering`, `arm`, `CleaningWidth`, `lastCleanPoint`, `lastCleanRight`.

## HUD classes that exist

`MoonPlayerHud`, `MoonSuitHud`, `MoonHudPanel`, `MoonHudNotice`, `MoonHudWallet`,
`MoonHudProgressRing`, `MoonHudFade`, `MoonCinematicHud`, `MoonSession`.

Rule: anything implemented from this page cites the class and member (LAW-21, LAW-24).
