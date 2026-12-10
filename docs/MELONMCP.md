# MelonMCP on Train Goes Right

[MelonMCP](https://github.com/elliotttate/MelonMCP) runs inside the Unity process
and exposes runtime inspection, scene manipulation and a reflection-based C#
expression evaluator over a TCP socket. It is independent of ModKit and uses
port `27015`.

## Requirements

- MelonLoader 0.7.3 (already installed by `scripts/install-melonloader.sh`)
- .NET 6 runtime (`~/.dotnet6` by default)
- Python 3.8+ for `mcp-bridge.py`
- `python3` on `PATH` (the bridge is a plain stdlib script)

## Install

```bash
./scripts/install-melonmcp.sh
```

The script clones MelonMCP, applies the two compatibility changes below, builds
it against the game's IL2CPP assemblies, and copies `MelonMCP.dll` into
`<Game>/Mods/`.

## Compatibility changes

The upstream `MelonMCP.csproj` contains Windows absolute HintPaths and only
references `UnityEngine.dll` / `UnityEngine.CoreModule.dll` if `UnityPath` is
set. For this IL2CPP game we use:

```xml
<GameDir Condition="'$(GameDir)' == ''">/path/to/Train Goes Right Demo</GameDir>
<UnityPath Condition="'$(UnityPath)' == ''">$(GameDir)/MelonLoader/Il2CppAssemblies</UnityPath>
```

and reference:

```xml
<Reference Include="MelonLoader">
  <HintPath>$(GameDir)/MelonLoader/net6/MelonLoader.dll</HintPath>
</Reference>
<Reference Include="0Harmony">
  <HintPath>$(GameDir)/MelonLoader/net6/0Harmony.dll</HintPath>
</Reference>
<Reference Include="UnityEngine">
  <HintPath>$(UnityPath)/UnityEngine.dll</HintPath>
</Reference>
<Reference Include="UnityEngine.CoreModule">
  <HintPath>$(UnityPath)/UnityEngine.CoreModule.dll</HintPath>
</Reference>
```

When targeting `net6.0` with a newer SDK, the compiler asks for nullable
metadata attributes that the IL2CPP reference set does not expose. Add
`NullableShim.cs` to the project:

```csharp
namespace System.Runtime.CompilerServices
{
    [AttributeUsage(AttributeTargets.All, Inherited = false, AllowMultiple = true)]
    internal sealed class NullableAttribute : Attribute
    {
        public NullableAttribute(byte value) { }
        public NullableAttribute(byte[] value) { }
    }

    [AttributeUsage(AttributeTargets.All, Inherited = false, AllowMultiple = true)]
    internal sealed class NullableContextAttribute : Attribute
    {
        public NullableContextAttribute(byte value) { }
    }
}
```

The installer also removes `[HarmonyPatch]` from MelonMCP's focus patch
classes. MelonMCP applies those patches manually; leaving the attribute lets
MelonLoader's automatic `HarmonyInit` try to patch an undefined target and log a
`HarmonyException` during startup.

Build:

```bash
dotnet build MelonMCP/MelonMCP.csproj -c Release \
  -p:GameDir="/path/to/Train Goes Right Demo"
cp MelonMCP/bin/Release/net6.0/MelonMCP.dll "<Game>/Mods/"
```

## MCP client config

A copy of the bridge is included at `tools/mcp-bridge.py`:

```json
{
  "mcpServers": {
    "melonmcp": {
      "command": "python3",
      "args": [
        "/absolute/path/to/train-goes-right-modkit/tools/mcp-bridge.py",
        "--host", "127.0.0.1",
        "--port", "27015"
      ]
    }
  }
}
```

Launch the game first. The bridge reconnects automatically when the game starts
or restarts.

## What it is good for

- `get_scene_info`, `list_game_objects`, `find_game_object`
- `list_components`, `inspect_component`
- `set_property`, `invoke_method`, `set_transform`
- `list_assemblies`, `list_types`, `get_type_info`
- `find_objects_of_type`
- `set_time_scale`, `cursor_control`, `load_scene`
- `read_logs`, `take_screenshot`
- `execute_csharp` / `evaluate_expression` for short reflection expressions

`execute_csharp` is not Roslyn. It understands simple chains such as:

```text
UnityEngine.GameObject.Find("Quantum Console (SRP)").name
UnityEngine.Application.productName
```

For loops, multiple statements, or anything involving generics beyond its parser,
use ModKit commands (`call`, `set`, `patch`) or a compiled companion mod.

## Port conflicts

| Port | Owner |
|---|---|
| `27015` | MelonMCP |
| `27016` | ModKit |

Both bind loopback only. Change ModKit with `TGR_MODKIT_PORT`; change MelonMCP in
its source (`GetConfiguredPort`) or with the bridge port argument.

## Security

Both servers execute arbitrary local code. Do not expose them to a network, do
not port-forward them, and do not run untrusted commands from another agent.
