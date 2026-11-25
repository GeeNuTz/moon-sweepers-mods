# Bang — shooting mod for Moon Sweepers

Hitscan ray + impulse on co-op partners. The game has **no health, no damage,
no weapons** (verified against all 1,009 types in `Assembly-CSharp`), so this
mod invents the interaction client-side.

## Keys

Config: `BepInEx/config/geenutz.moonsweepers.bang.cfg`

| key (default) | config entry | action |
|---|---|---|
| `F8` | `Keys.Fire` | fire at whatever the camera looks at |
| `F9` | `Keys.Dump` | dump every `MoonRemotePlayer` and its components |

Keys are **checked against the game's own action map** on load. A key that the
game already binds is reported as an error and must be changed in the config;
the mod never silently takes a game binding. (`H` is the game's manual — that is
why the first build, which hardcoded `H`, was unusable.)

> Keys are read through the new Input System (`Keyboard.current.fKey`); `UnityEngine.Input` throws SEHException in this build.

## Status: 0.1.0 — probe build

Fires, applies an impulse to the remote body when it has a non-kinematic
rigidbody, and writes exactly what it found to `BepInEx/LogOutput.log`.
The `G` dump exists because the next step depends on facts we can only get
from a live session: whether a remote avatar carries `MoonAstronautRagdoll`,
a `Rigidbody`, or only an interpolated collider.

Local-only by design: nothing is sent to the other player's game.

## Build

```sh
../sdk/dotnet build -c Release     # SDK is inside work/, not on PATH
./install.sh                                # writes <game>/BepInEx/plugins/Bang/Bang.dll
```

## Read the result

```sh
tail -n 60 "$HOME/.local/share/Steam/steamapps/common/Moon Sweepers/BepInEx/LogOutput.log"
```
