# Changelog

## 0.3.0

- Added automatic `GameSceneLoader` recovery (`SceneLoader.LoadScenes`,
  `GameSceneLoader.DoneLoading`) after the loader is stuck.
- Added automatic `LocalPlayerJoin.Join()` once the world is active, so the
  player character appears without a manual `world unlock`.
- Fixed `player` resolution to use `LocalPlayerJoin.Character`.
- Fixed `player drop` / carry lookup by casting the interop `CarryController`.
- Added public `OnUpdate` and `OnCommand` events.
- Added live smoke test and MelonMCP bridge test.
- Installer copies the runtime to `Mods/ModKit` and `UserLibs`.

## 0.2.0

- Split the mod into a tiny bootstrap and a lazy-loaded runtime.
- Added `spawn`, `clone`, `setactive`, `callfield`, task awaiting, and asset
  targets.
- Added `world unlock`, troubleshooting docs, and example mod.

## 0.1.0

- Initial reflection console, game wrappers, remote TCP API, runtime patches.
