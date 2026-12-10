# Command Reference

All commands run on the Unity main thread. From the remote API use the exact
same text.

## Targets

Most reflection commands take a target:

| Form | Meaning |
|---|---|
| `type:Namespace.Type` | static type |
| `obj:Name` or `go:Name` | GameObject by name or path |
| `comp:Name:Type` | component on a GameObject |
| `asset:Type:NameOrId` | loaded asset (ScriptableObject / prefab) |
| `id:12345` | Unity instance ID |
| `player` | current local player object |
| `train` | nearest locomotive |
| `Namespace.Type` | falls back to a static type |
| `Name` | falls back to a GameObject |

`get`, `set`, `call` and `members` also accept dotted member paths, for example
`get player transform.position`.

## Core

| Command | Description |
|---|---|
| `help [command]` | list commands or explain one |
| `status` | scene, remote port, queue, patches, player/train/inventory counts |
| `clear` | clear the in-process output buffer |
| `echo <text>` | print text |
| `ui [on|off|toggle]` | open/close the game's Quantum Console |
| `timescale [value]` | read/write `Time.timeScale` |
| `scene` | active scene name |
| `quit` | quit the game |
| `screenshot [file]` | write a screenshot to `persistentDataPath` |
| `gc` | force managed garbage collection |

## Reflection

| Command | Description |
|---|---|
| `types <pattern> [limit]` | search all loaded types |
| `type <name>` | list properties, fields and methods |
| `members <target>` | list members on a target's runtime type |
| `find <type> [limit]` | list loaded objects of a type |
| `findall <type>` | list objects/assets via `Resources.FindObjectsOfTypeAll` |
| `objects [limit]` | root GameObjects in the active scene |
| `components <gameobject>` | components on a GameObject |
| `get <target> <member>` | read a property, field, or zero-argument method |
| `set <target> <member> <value...>` | write a property or field |
| `call <target> <method> [args...]` | invoke a method (waits 5 s for `Task` results) |
| `callfield <type> <static-member> <method> [args...]` | invoke a method on a static field/property value |
| `new <type> [args...]` | construct an object |
| `spawn <prefab> [x y z]` | instantiate a prefab asset |
| `clone <target> [x y z]` | clone a GameObject/component |
| `setactive <target> <true|false>` | enable or disable a GameObject |
| `destroy <target>` | destroy a Unity object |
| `enum <type>` | list enum names and values |
| `resolve <target>` | show how a target resolves |

Values are converted to the member type: numbers, bools, enums, `Vector2`,
`Vector3`, `Vector4`, `Quaternion` (Euler angles), `Color`, strings, and Unity
objects (`obj:`, `comp:`, `asset:`, `id:`).

## Player

| Command | Description |
|---|---|
| `player info` | object path, position, velocity, carried item |
| `player pos` | position |
| `player tp <x> <y> <z>` | teleport the player/handcart |
| `player carry` | what is being carried |
| `player drop` | call `CarryController.Drop()` |

`player` resolves the first active `BoardVehicle`, `LocalPlayerJoin`, `Character`
or `CarryController`; on the demo it resolves the handcart ride zone.

## Train

| Command | Description |
|---|---|
| `train list` | all `LocomotiveSimBehaviour` instances |
| `train info [index]` | firebox/boiler/water tank readouts and speed |
| `train fuel <kg> [index]` | `FireboxBehaviour.AddFuel` |
| `train water <kg> [index]` | `BoilerBehaviour.AddWater` (and tank) |
| `train heat <watts> [index]` | `BoilerBehaviour.SetHeatInput` |
| `train damper <0-1> [index]` | `FireboxBehaviour.SetDamperPosition` |
| `train speed [index]` | rigidbody speed |
| `train tp <x> <y> <z> [index]` | teleport the locomotive |

Index defaults to `0`. `train list` also exposes the sawmill boiler, which is a
valid locomotive simulator.

## Inventory

| Command | Description |
|---|---|
| `inv list` | contents of the first scene inventory |
| `inv items` | available `InventoryItem` assets |
| `inv give <item> [qty]` | `Inventory.AddItem` |
| `inv take <item> [qty]` | `Inventory.RemoveItemByID` |

## Multiplayer

| Command | Description |
|---|---|
| `coop status` | host/client/lobby state |
| `coop host [max]` | create Steam lobby and start host |
| `coop join <lobbyId>` | join a Steam lobby |
| `coop invite` | open Steam invite overlay |
| `coop leave` | stop host or disconnect |

Requires Steam running and logged in. See [MULTIPLAYER.md](MULTIPLAYER.md).

## World and Quantum Console

| Command | Description |
|---|---|
| `world info` | scene, time scale, frame, realtime, resolution |
| `world scene` | active scene |
| `world load <scene>` | load a scene by name |
| `world quit` | quit |
| `world unlock` | signal `GameSceneLoader.DoneLoading`, `SceneLoader` completion, and local player join |
| `qc <command>` | run a native Quantum Console command |
| `qc.open` / `qc.close` | open/close Quantum Console |

## Patches

| Command | Description |
|---|---|
| `patch log <type> <method>` | log every call with arguments |
| `patch block <type> <method>` | skip the original method |
| `patch list` | list records and state |
| `patch off <id>` | remove one patch |

Example:

```text
patch log Il2CppQFSW.QC.QuantumConsole LogToConsole
patch list
patch off 1
```

Patching is runtime-only and is removed when the game exits or the mod is
deinitialized.
