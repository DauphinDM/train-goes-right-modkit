# Troubleshooting

## Game exits during "Loading Mods" / support module

MelonLoader 0.7.3 on this IL2CPP build has a startup race with more than one mod.
The game can exit with `SIGSEGV`/`SIGABRT` before any mod initializes. Launch
again; the second attempt usually succeeds. This is a MelonLoader/Unity startup
race, not a ModKit command failure.

If it repeats, remove one mod from `Mods/` temporarily to isolate:

```bash
mv "<Game>/Mods/MelonMCP.dll" /tmp/
```

## Steam launch does not work

Steam may run the native game through the `scout-on-soldier` runtime. A host
.NET 6 install can fail to load there. Use the direct launcher:

```bash
./scripts/launch.sh
```

or remove the custom launch options from Steam and start the game from a terminal
with the variables in `scripts/launch.sh`.

## Game stays on `GameSceneLoader`

The active scene can remain `GameSceneLoader` while the world is loaded
elsewhere. ModKit now auto-recovers: after 20 seconds in the loader it calls
`SceneLoader.LoadScenes` / `GameSceneLoader.DoneLoading`, then calls
`LocalPlayerJoin.Join()` 8 seconds after the world scene count increases. This
is what makes the player character appear.

If it still does not recover, run the same sequence manually:

```text
world unlock
```

then wait a few seconds and retry `player info` / `find
Il2CppMoreMountains.TopDownEngine.Character`.

## Port already in use

```bash
ss -ltnp | grep -E '27015|27016'
```

MelonMCP uses `27015`; ModKit uses `27016`. Change ModKit with
`TGR_MODKIT_PORT=...`.

## `Type not found`

Game types live under the `Il2Cpp` prefix. Use `types <fragment>` first:

```text
types TrainGame.LocoSim
types Inventory
```

Then pass the exact full name to `type`, `find` or `call`.

## `Member ... not found`

Interop exposes many fields as properties. Use:

```text
members <target>
```

and use the exact name shown.

## IMGUI window missing

The build has IMGUI stripped. Do not add an `OnGUI` overlay to this game; it
crashes inside `UnityPlayer`. Use `ui on` to open the game's Quantum Console, or
the remote API.
