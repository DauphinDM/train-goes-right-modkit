#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")/.."

GAME_DIR="${GAME_DIR:-$HOME/.local/share/Steam/steamapps/common/Train Goes Right Demo}"
WORK_DIR="${WORK_DIR:-$PWD/.melonmcp}"

if [[ ! -d "$GAME_DIR/MelonLoader/net6" ]]; then
  echo "MelonLoader/net6 not found in $GAME_DIR" >&2
  echo "Run scripts/install-melonloader.sh and launch the game once." >&2
  exit 1
fi

if [[ ! -d "$WORK_DIR" ]]; then
  git clone --depth 1 https://github.com/elliotttate/MelonMCP.git "$WORK_DIR"
fi

cat > "$WORK_DIR/MelonMCP/NullableShim.cs" <<'SHIM'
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
SHIM

sed -i '/\[HarmonyPatch\]/d' "$WORK_DIR/MelonMCP/MelonMCPPlugin.cs"

python3 - "$WORK_DIR/MelonMCP/MelonMCP.csproj" "$GAME_DIR" <<'PY'
import sys
path, game = sys.argv[1], sys.argv[2]
xml = f'''<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>net6.0</TargetFramework>
    <ImplicitUsings>disable</ImplicitUsings>
    <Nullable>disable</Nullable>
    <LangVersion>latest</LangVersion>
    <AssemblyName>MelonMCP</AssemblyName>
    <RootNamespace>MelonMCP</RootNamespace>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <CopyLocalLockFileAssemblies>true</CopyLocalLockFileAssemblies>
    <GameDir Condition="'$(GameDir)' == ''">{game}</GameDir>
    <UnityPath Condition="'$(UnityPath)' == ''">$(GameDir)/MelonLoader/Il2CppAssemblies</UnityPath>
    <MelonPath Condition="'$(MelonPath)' == ''">$(GameDir)/MelonLoader/net6</MelonPath>
  </PropertyGroup>

  <ItemGroup>
    <Reference Include="MelonLoader">
      <HintPath>$(MelonPath)/MelonLoader.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="0Harmony">
      <HintPath>$(MelonPath)/0Harmony.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine">
      <HintPath>$(UnityPath)/UnityEngine.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine.CoreModule">
      <HintPath>$(UnityPath)/UnityEngine.CoreModule.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine.IMGUIModule">
      <HintPath>$(UnityPath)/UnityEngine.IMGUIModule.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine.ImageConversionModule">
      <HintPath>$(UnityPath)/UnityEngine.ImageConversionModule.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine.ScreenCaptureModule">
      <HintPath>$(UnityPath)/UnityEngine.ScreenCaptureModule.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine.TextRenderingModule">
      <HintPath>$(UnityPath)/UnityEngine.TextRenderingModule.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <PackageReference Include="Newtonsoft.Json" Version="13.0.3">
      <PrivateAssets>all</PrivateAssets>
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
  </ItemGroup>

</Project>
'''
open(path, "w").write(xml)
PY

dotnet build "$WORK_DIR/MelonMCP/MelonMCP.csproj" -c Release -p:GameDir="$GAME_DIR"
cp "$WORK_DIR/MelonMCP/bin/Release/net6.0/MelonMCP.dll" "$GAME_DIR/Mods/"
echo "Installed MelonMCP.dll to $GAME_DIR/Mods"
