# SOURCES — bibliography

Every claim in this repo should trace to a row here. A "book" is anything that informed a decision:
a decompiled artifact, a wiki page, an API doc, a measurement, or someone else's working mod.

| # | Source | Kind | Used for | Where |
|---|--------|------|----------|-------|
| 1 | `BepInEx/interop/Assembly-CSharp.dll` (decompiled with `ilspycmd -t`) | decompiled | `MoonPrototypeVehicle.Enter/FitDriverControls/WheelsOnGround`, `MoonVehicleSeats` | game folder |
| 2 | `MoonSweepers_Data/il2cpp_data/Metadata/global-metadata.dat` | binary | established metadata **v108**, Unity **6000.6.0f1** | game folder |
| 3 | Cpp2IL 2022.0.7 | tool (blocked) | refused: supports 24–29 only | github.com/SamboyCoding/Cpp2IL |
| 4 | Il2CppDumper 6.7.46 | tool (blocked) | same refusal, net6 + net7 | github.com/Perfare/Il2CppDumper |
| 5 | Il2CppDumper fork `lxraa` | tool (blocked) | v32–39, Windows-only | github.com/lxraa/Il2CppDumper |
| 6 | [Moon Sweepers wiki — cleaning vehicles](https://www.moonsweepers.wiki/en/guide/moon-sweepers-cleaning-vehicles) | wiki | vehicle role, dust→upgrade loop | moonsweepers.wiki |
| 7 | [Moon Sweepers wiki — lunar dust](https://www.moonsweepers.wiki/en/guide/moon-sweepers-lunar-dust) | wiki | collection/depot loop | moonsweepers.wiki |
| 8 | [Vehicle Sweep Guide (Nexus)](https://www.nexusmods.com/moonsweepers/mods/70) | community mod | next read: real hook points from a working mod | nexusmods.com |
| 9 | `BepInEx/LogOutput.log` | measurement | hover height, surface, rigidbody state, mesh bounds | game folder |
| 10 | `docs/dump/*.cs` | decompiled | committed signatures of the vehicle classes | this repo |

Rule: no number ships unless a row explains where it came from (LAW-21, LAW-24).
