# Public C# API

Reference `TrainGoesRight.ModKit.dll` from another MelonLoader mod. The runtime
is created by the bootstrap on the first frame after the IL2CPP support module
is ready, so poll `ModKitMod.Instance` instead of assuming it exists during your
`OnInitializeMelon`.

```csharp
using MelonLoader;
using TrainGoesRight.ModKit;
using TrainGoesRight.ModKit.Core;

public sealed class MyMod : MelonMod
{
    private bool _registered;

    public override void OnUpdate()
    {
        if (_registered || ModKitMod.Instance?.Commands == null)
        {
            return;
        }

        ModKitMod.Instance.Commands.Register(
            "my.command",
            "my.command <text>",
            "Example command.",
            ctx => "hello " + ctx.Rest(0));

        _registered = true;
    }
}
```

## Command registry

```csharp
ModKitMod.Instance.Commands.Register(
    name: "my.tp",
    usage: "my.tp <x> <y> <z>",
    description: "Teleport the player.",
    handler: ctx =>
    {
        ctx.Require(3, "my.tp <x> <y> <z>");
        var x = float.Parse(ctx.Arg(0));
        var y = float.Parse(ctx.Arg(1));
        var z = float.Parse(ctx.Arg(2));
        GameApi.Player.Teleport(new UnityEngine.Vector3(x, y, z));
        return "teleported";
    });
```

`CommandContext` exposes `Arg(index)`, `Rest(startIndex)`, `Args`, `Raw` and
`Require(count, usage)`. Return a string; it is sent back to the remote client.
Throw an exception for an error; the registry formats it.

## Game adapters

```csharp
GameApi.Player.FindPlayerObject();
GameApi.Player.Position;
GameApi.Player.Teleport(new UnityEngine.Vector3(0, 2, 0));
GameApi.Player.Info();
GameApi.Player.Drop();

GameApi.Train.FindTrains();
GameApi.Train.FindNearestTrainObject();
GameApi.Train.Info(0);
GameApi.Train.AddFuel(25f, 0);
GameApi.Train.AddWater(50f, 0);
GameApi.Train.SetHeat(1500f, 0);
GameApi.Train.SetDamper(0.7f, 0);
GameApi.Train.Teleport(new UnityEngine.Vector3(0, 1, 0), 0);

GameApi.Inventory.FindInventories();
GameApi.Inventory.List();
GameApi.Inventory.Give("Wood", 10);
GameApi.Inventory.Remove("Wood", 10);

GameApi.World.SceneName;
GameApi.World.TimeScale = 0.5f;
GameApi.World.LoadScene("Base");
GameApi.World.Screenshot();

GameApi.Quantum.Invoke("help");
GameApi.Quantum.Open();
GameApi.Quantum.Close();
```

## Multiplayer

```csharp
using TrainGoesRight.ModKit.Game;

Coop.Status();
Coop.Host(4);
Coop.Join("109775242715478563");
Coop.Invite();
Coop.Leave();
Coop.LobbyId;
```

`Coop` creates `NetworkManager`, `FacepunchTransport` and `SteamLobby` on a
DontDestroyOnLoad object, wires the transport, and calls the game's own
`StartHost` / `StartClient` methods.

## Reflection helpers

```csharp
var type = TypeResolver.FindOrThrow("Il2CppLitho.TrainGame.LocoSim.FireboxBehaviour");
var fireboxes = ReflectionUtil.FindObjectsOfType(type);
var firebox = fireboxes[0];

ReflectionUtil.GetMember(firebox, "LastPacket");
ReflectionUtil.SetMember(firebox, "damperPosition", "0.5");
ReflectionUtil.Call(firebox, "AddFuel", new[] { "5" });
ReflectionUtil.CallTyped(firebox, "AddFuel", 5f);
ReflectionUtil.Format(firebox);
ReflectionUtil.DescribeType(type);
```

`Il2CppType.From(System.Type)` is handled internally. Do not pass a raw
`System.Type` to Unity APIs from a consumer mod; use the helpers above.

## Runtime patches

```csharp
var record = ModKitMod.Instance.Patches.Patch(
    "Il2CppQFSW.QC.QuantumConsole",
    "LogToConsole",
    "log");

ModKitMod.Instance.Patches.List();
ModKitMod.Instance.Patches.Unpatch(record.Id);
```

Modes: `log` and `block`. Unpatch is automatic on mod shutdown.

## Lifecycle

| Member | Thread | Purpose |
|---|---|---|
| `ModKitMod.Instance` | any | runtime singleton; may be null early |
| `ModKitMod.Instance.Commands` | main | command registry |
| `ModKitMod.Instance.Patches` | main | Harmony patch manager |
| `ModKitMod.Instance.Dispatcher` | any | queue work onto Unity main thread |
| `ModKitMod.Instance.RunCommand(string)` | main | execute a command and return output |
| `ModKitMod.Instance.OnUpdate` | main | event with `Time.deltaTime` |
| `ModKitMod.Instance.OnCommand` | main | event with the raw command text |

If you need to call Unity from a background thread:

```csharp
var result = ModKitMod.Instance.Dispatcher.Invoke(
    () => GameApi.World.Info(),
    timeoutMs: 10000);
```

## Loading order

MelonLoader loads `TrainGoesRight.ModKit.Bootstrap.dll` as the mod. The heavy
`TrainGoesRight.ModKit.dll` lives in `Mods/ModKit/` and is loaded by the
bootstrap after the support module. Consumer mods that want a compile-time
reference can also put the runtime in `UserLibs/`; the bootstrap checks both. A consumer mod may load before or after the
bootstrap; always guard with `ModKitMod.Instance?.Commands != null`.
