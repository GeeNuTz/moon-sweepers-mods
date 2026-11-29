# Changelog

## [1.0.0] - 2026-11-29

First tagged release of the collection. Two BepInEx 6 plugins for Moon Sweepers
(Steam 5335510, Unity 6000.6 / IL2CPP).

### Added

- **Bang 0.6.0** — install-ready package (`Bang-0.6.0.zip`): a hitscan weapon that fires from the
  camera, draws a short tracer and shoves whatever it hits. In co-op that is the other player, who
  gets knocked back instead of damaged. Verified loading in game; the co-op effect has **not** been
  confirmed by a second player.
- **Shipwright source** — `Shipwright-source.zip`: the plugin that adds a hovercraft as its own
  catalogue vehicle (garage card, portrait, price, buy/callback/storage through the game's systems).
- `version.json` and this changelog, so the repository has a version to tag against.

### Known issues

- **Shipwright is work in progress and deliberately has no install package.** The body loads as a
  mesh but its scale and orientation are wrong (it renders as a sliver), so it is not install-ready.
  Source is published so the state is recorded rather than lost.
- Bang's co-op behaviour is unverified with two players.

### Requirements

BepInEx 6.0.0-be.791 (Unity IL2CPP win-x64) plus the MoonSweepers BepInEx Patcher (ModEngine 1.0.2,
Nexus mod #9) — stock BepInEx cannot read this game's IL2CPP metadata v108. See `README.md`.
