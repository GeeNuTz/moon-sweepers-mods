# IL2CPP reference (decompiled signatures)

Generated from the game's BepInEx interop assembly, not from shipped source:

```
BepInEx/interop/Assembly-CSharp.dll   →  ilspycmd -t MoonCleaners.<Type>
```

These files give **identifiers** — class names, fields, method signatures. The method
*bodies* are native stubs (that is what IL2CPP means), so the arithmetic has to be read
from `GameAssembly.dll` in Ghidra with Il2CppDumper's script, as the wiki-style guides say.

What matters for the vehicle work:

| member | why it matters |
|---|---|
| `MoonPrototypeVehicle.Enter()` / `Exit()` | the mount path; hiding the object that hosts the prompt breaks it |
| `FitDriverControls(MoonWorld)` / `DriverControls(ref float, ref bool)` / `ReleaseDriverControls()` | the game drives the vehicle through these, which is why a kinematic rigidbody ignores our velocity writes |
| `wheel` (int), `wheels`, `steer`, `_Steering` | wheel count and steering state, not the visual wheel object |
| `WheelsOnGround`, `WheelCount` | ground contact; useful for a real hover check |
| `MoonVehicleSeats.Find/Pose/Free` | seat placement — the "grab the wheel" interaction target |
