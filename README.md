# Train Goes Right ModKit

A runtime modding interface for **Train Goes Right** (Unity 6 / IL2CPP), built on
MelonLoader. It gives you a command console, a local TCP API, reflection-based
game function calls, runtime Harmony patches, and small wrappers for the player,
trains, inventories, world state and the game's Quantum Console.

Tested against:

| Component | Version |
|---|---|
| Train Goes Right Demo | `0.3.3.5-e4759829-StandaloneLinux64` |
| Unity | `6000.0.60f1` |
| MelonLoader | `0.7.3` |
| .NET runtime | `6.0.36` |

The game is IL2CPP. All game types are exposed through Il2CppInterop assemblies;
the kit scans every loaded scene and DontDestroyOnLoad so it keeps working while
the game sits on its `GameSceneLoader` screen.

## Related projects

- [Retail multiplayer mod](https://github.com/DauphinDM/train-goes-right-multiplayer)
- [Example mods](https://github.com/DauphinDM/train-goes-right-mods)
- [PerfProbe profiler](https://github.com/DauphinDM/train-goes-right-perfprobe)
- [Legacy demo multiplayer mod](https://github.com/DauphinDM/train-goes-right-multiplayer-legacy)

## Features

- **Reflection console** — `find`, `type`, `members`, `get`, `set`, `call`,
  `new`, `clone`, `spawn`, `destroy`, `setactive`, `enum`, `resolve`.
- **Live game wrappers** — `player info|pos|tp|drop|carry`, `train list|info|fuel|water|heat|damper|speed|tp`, `inv list|give|take|items`, `world info|scene|load|unlock|quit`.
- **Automatic scene/player recovery** — if the demo stays on `GameSceneLoader`,
  ModKit kicks `SceneLoader.LoadScenes` after 20 seconds in the loader and
  calls `LocalPlayerJoin.Join()` 8 seconds after the world becomes active.
- **Remote API** — newline-delimited JSON on `127.0.0.1:27016`, usable from
  Python, Node, curl-via-socket, or any agent runtime.
- **Multiplayer recovery** — `coop status|host|join|invite|leave` recreates the
  dormant `NetworkManager`, `FacepunchTransport` and `SteamLobby` objects and
  starts a Steam lobby.
- **Runtime Harmony patches** — `patch log <type> <method>` and
  `patch block <type> <method>`, with `patch list` and `patch off <id>`.
- **Quantum Console access** — `qc <command>`, `qc.open`, `qc.close`, `ui on|off`.
- **Public C# API** — other MelonLoader mods can register commands and call the
  same reflection/game helpers. See [docs/API.md](docs/API.md).

## Install

Prerequisites: MelonLoader 0.7.3 installed in the game, and a .NET 6 runtime
available. On Arch the runtime can live anywhere; the scripts default to
`~/.dotnet6`.

```bash
git clone https://github.com/DauphinDM/train-goes-right-modkit.git
cd train-goes-right-modkit
./scripts/install-melonloader.sh   # only if MelonLoader is not installed
./scripts/build.sh
./scripts/install.sh
```

`install.sh` copies:

```
<Game>/Mods/TrainGoesRight.ModKit.Bootstrap.dll
<Game>/Mods/ModKit/TrainGoesRight.ModKit.dll
<Game>/UserLibs/TrainGoesRight.ModKit.dll   # for consumer mods
```

The bootstrap is deliberately tiny. It loads the reflection-heavy runtime from
`Mods/ModKit/` only after the IL2CPP support module is ready, which avoids a race
that can crash Unity during startup. Consumer mods can place the runtime in
`UserLibs/` instead; the bootstrap checks both locations.

## Launch

Use the direct launcher when Steam's Linux Runtime wrapper is unstable with a
host .NET 6 install:

```bash
./scripts/launch.sh
```

Or launch from a terminal:

```bash
cd "<Game>"
DOTNET_ROOT="$HOME/.dotnet6" \
SteamAppId=4178440 SteamGameId=4178440 \
LD_LIBRARY_PATH="$PWD:$LD_LIBRARY_PATH" \
LD_PRELOAD="MelonLoader.Bootstrap.so:$LD_PRELOAD" \
./TrainGoesRight.x86_64
```

If you launch through Steam, add the same variables to the game's launch
options. On some systems Steam's `scout-on-soldier` runtime cannot load the host
.NET 6 runtime; the direct launcher in this repo is the supported path there.

## Remote API

The kit listens on `127.0.0.1:27016`. Every request and response is one JSON
line.

```python
import json, socket

s = socket.create_connection(("127.0.0.1", 27016))
f = s.makefile("rwb", buffering=0)

def run(command):
    f.write((json.dumps({"id": 1, "command": command}) + "\n").encode())
    return json.loads(f.readline())

print(run("status"))
print(run("train info 0"))
print(run("player pos"))
print(run("get type:UnityEngine.Application productName"))
print(run("patch log Il2CppQFSW.QC.QuantumConsole LogToConsole"))
print(run("patch off 1"))
```

Request:

```json
{"id": 1, "command": "train info 0"}
```

Response:

```json
{"id": 1, "ok": true, "output": "Train[0]: Demo-Rocket (1)/LocoSIm\n..."}
```

Set `TGR_MODKIT_PORT` to use a different port.

## Common commands

```text
help
status
find Il2CppLitho.TrainGame.LocoSim.LocomotiveSimBehaviour
type Il2CppLitho.TrainGame.LocoSim.FireboxBehaviour
members player
get player transform.position
set player transform.position -10,2,0
call player Drop
callfield Il2CppLitho.TrainGame.GameSceneLoader _instance DoneLoading

player info
player tp -10 2 0
train list
train info 0
train fuel 25 0
train water 50 0
train heat 1500 0
train damper 0.7 0
inv list
inv give Wood 10
world info
world unlock       # manual fallback if auto-recovery did not run
coop host 4        # create a Steam lobby
coop status        # shows host/client/lobby ID
ui on
qc help
```

Full reference: [docs/COMMANDS.md](docs/COMMANDS.md),
[docs/MULTIPLAYER.md](docs/MULTIPLAYER.md),
[docs/REMOTE_API.md](docs/REMOTE_API.md), and
[docs/TROUBLESHOOTING.md](docs/TROUBLESHOOTING.md).

## In-game access

The Unity build has IMGUI stripped; drawing an `OnGUI` window crashes inside
`UnityPlayer`. The kit therefore uses the game's own **Quantum Console** as the
in-game UI. Open it with `ui on` from the remote API, or with the game's normal
console key, and run native Quantum Console commands with `qc <command>`.
ModKit commands are reached over the remote API.

## MelonMCP

The repo includes a reproducible installer for
[MelonMCP](https://github.com/elliotttate/MelonMCP), which exposes Unity runtime
inspection and C#-expression tools over its own MCP bridge on port `27015`:

```bash
./scripts/install-melonmcp.sh
```

See [docs/MELONMCP.md](docs/MELONMCP.md) for the bridge config and the two
compatibility patches required for MelonLoader 0.7.3 / .NET 6.

## Example mod

A working example mod is in
[DauphinDM/train-goes-right-mods](https://github.com/DauphinDM/train-goes-right-mods).
It registers `example.status`, `example.train`, `example.tp` and
`example.patchlog`.

## UI toolkit

`TrainGoesRight.ModKit.Ui` is a library-only UI layer for mods that need the
game's native look. It creates a persistent overlay canvas, looks up native
scene objects without `FindObjectOfType`, clones native buttons and panels,
caches TMP text, and clears its caches when a scene unloads. All calls must run
on Unity's main thread, normally from `OnUpdate`, `OnSceneWasLoaded`, or a
button callback.

Minimal menu button and overlay panel:

```csharp
using Il2CppTMPro;
using MelonLoader;
using TrainGoesRight.ModKit.Ui;
using UnityEngine;

public sealed class MyMod : MelonMod
{
    private MenuButtonSlot _menu;
    private GameObject _panel;
    private TMP_Text _status;

    public override void OnInitializeMelon()
    {
        _menu = new MenuButtonSlot("MainMenu", "Canvas",
            "AspectRatioFilter/ButtonRegion/Four/WishlistButton", "MY MOD", Toggle);
    }

    public override void OnUpdate()
    {
        _menu.Tick();
    }

    public override void OnSceneWasUnloaded(int buildIndex, string sceneName)
    {
        if (sceneName == "MainMenu")
        {
            _menu.Reset();
            if (_panel != null) _panel.SetActive(false);
        }
    }

    private void Toggle()
    {
        if (_panel != null)
        {
            _panel.SetActive(!_panel.activeSelf);
            return;
        }

        var template = UiClone.ButtonTemplate(_menu.Container);

        _panel = UiWidgets.Panel(UiRoot.Get(), "MyModPanel", Vector2.zero, new Vector2(640, 440));
        UiWidgets.Label(_panel.transform, "Title", "MY MOD", new Vector2(0, 160), new Vector2(560, 44));
        _status = UiWidgets.Status(_panel.transform, "Status", new Vector2(0, -170), new Vector2(560, 36));
        UiWidgets.Button(_panel.transform, template, "Close", "CLOSE",
            new Vector2(0, -100), new Vector2(240, 48), () => _panel.SetActive(false));
        UiWidgets.SetStatus(_status, "Ready", false);
    }
}
```

`MenuButtonSlot` clones the whole native slot container, copies its rect, hides
the original, strips cloned scripts, removes serialized listeners, rebuilds the
`Button`, and applies the new label. Call `Tick()` from `OnUpdate`; it retries a
missing slot every 0.5 seconds and recreates the button after a scene reload.
`Container` returns the cloned button root once it exists, which is a convenient
native template for `UiWidgets.Button`.

Native Settings-style panel:

```csharp
var template = UiScene.FindRoot("SettingsMenu", "Panel");
if (template == null) return;

var panel = UiClone.NativePanel(template.gameObject, "MyModPanel", "MY MOD");
if (panel == null) return;

var content = UiClone.Content(panel);
UiWidgets.Label(content.transform, "Title", "HELLO", new Vector2(0, 140), new Vector2(500, 40));
UiWidgets.Button(content.transform, UiClone.ButtonTemplate(template.gameObject), "Close", "CLOSE",
    new Vector2(0, -140), new Vector2(300, 48), () => panel.SetActive(false));
```

The native Settings panel template only exists while the `SettingsMenu` scene is
loaded. Open the game's Settings screen before calling `NativePanel`, or clone
the panel from your own scene-load callback. `NativePanel` hides the stock tab
view, hides the stock button row, builds a parchment background, and returns a
panel with a `Content` root under `OuterContainer/InnerContainer`.

Other helpers:

- `UiRoot.Get()` returns the persistent `DontDestroyOnLoad` overlay canvas.
  `UiRoot.Destroy()` removes it.
- `UiScene.FindRoot(scene, nameOrPath)` and `UiScene.FindComponent<T>(scene)`
  cache results per scene and retry misses at most twice per second. A slash
  path searches every scene root, so use `Canvas/...` when a scene contains more
  than one object named `Canvas`. `UiScene.ClearCache()` clears the caches;
  `UiScene.SceneChanged` fires after a scene unload.
- `UiText.Set(root, text)` updates the first TMP label under `root`;
  `UiText.SetAll(root, text)` updates all of them. Unchanged text is skipped.
- `UiClone.Container`, `CopyRect`, `StripScripts`, `ClearListeners`,
  `RebuildButton`, `NativeButton`, `NativePanel`, `Content` and `ButtonTemplate`
  expose the individual clone steps.
- `UiWidgets.Label`, `Button`, `Input`, `Panel`, `Status` and `SetStatus` build
  small controls. Button and input creation reuse a native template so the TMP
  font and native sprite stay consistent.

Retail-specific pitfalls this layer handles:

- Clone the whole `WishlistButton` container, not its `Button` child. The TMP
  label is a sibling, so cloning only the child leaves `WISHLIST` behind.
- Do not use `FindObjectOfType<T>(true)`; the retail IL2CPP build can throw
  `NotSupportedException: Method unstripping failed`. The toolkit walks loaded
  scene roots and calls `GetComponentInChildren<T>(true)` instead.
- Do not call `GameObject.Find` or ModKit's `ReflectionUtil.FindGameObject` in a
  per-frame path; the fallback scans every GameObject and stalls the menu.
- Cloned native buttons retain serialized persistent listeners. Clearing
  `onClick` is not enough; the toolkit rebuilds the `Button` component.
- TMP text updates call `ForceMeshUpdate` only when the text actually changes,
  and all UI caches are cleared on scene unload.
- TMP input fields reuse the font asset from a native label instead of relying
  on a default font.

The full consumer example is in
[examples/UiToolkitExample.cs](examples/UiToolkitExample.cs).

## Repository layout

```
src/                       ModKit runtime (library)
src/Bootstrap/             tiny MelonLoader entry assembly
scripts/                   build, install, launcher, MelonLoader/MelonMCP setup
docs/                      command, API, remote protocol, MelonMCP notes
examples/                  small API examples
```

## Known limitations

- `execute_csharp` inside MelonMCP is a reflection evaluator, not Roslyn. Use
  ModKit `call` / `set` / `patch` for multi-step game logic, or write a small
  MelonLoader mod against the public API.
- The game can remain in `GameSceneLoader` while the world is active. Use
  `find` / `findall` and the wrappers, not the active scene name alone.
- IL2CPP interop returns base `UnityEngine.Object` proxies from some APIs; the
  kit casts them with `Il2CppObjectBase.TryCast` before reading members.
- Patching abstract or stripped methods is refused or fails; Harmony logs the
  failure to the MelonLoader log.
- Do not use this in online co-op with players who did not agree to it.

## Verification

Live verification output for 0.3.0 is saved in
[docs/VERIFICATION.md](docs/VERIFICATION.md). The smoke test is runnable:

```bash
python3 tests/smoke_test.py
```

## License

MIT. MelonLoader is Apache-2.0; MelonMCP is MIT. Game code and assets remain the
property of Molecular Cohesion LLC.
