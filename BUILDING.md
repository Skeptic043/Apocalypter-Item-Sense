# Building Item Sense

## Requirements

- Windows with PowerShell 7 and the .NET SDK. The tests need .NET 10.
- .NET Framework 4.7.2 reference assemblies.
- A local Apocalypter installation with BepInEx 5 (or another `BepInEx.dll` passed with `-p:BepInExPath=...`).
- Unity 2019.1.10f1, only when changing the shader.

Game and loader assemblies are build references only. They are not included in this repository or its packages.

## Build

From the repository folder:

```powershell
dotnet build ItemSense.csproj -c Release -p:GameManagedPath="C:\Games\Apocalypter\Apocalypter_Data\Managed"
```

Use the path for your own installation. The output is `bin/Release/ItemSense.dll`.

## Test

```powershell
dotnet run --project tests/ItemSenseChecks -c Release -p:GameManagedPath="C:\Games\Apocalypter\Apocalypter_Data\Managed"
```

The checks cover wave timing, label layout, item groups, loose item detection and the mod API. Any failure makes the command fail.

## Package

```powershell
pwsh -File ./Package.ps1 -GameManagedPath "C:\Games\Apocalypter\Apocalypter_Data\Managed"
```

Pass `-BepInExPath` as well if `BepInEx.dll` lives outside that game folder. This builds and tests the mod, then writes `artifacts/ItemSense-<version>.zip` with `BepInEx/plugins/ItemSense/`. It never overwrites an existing ZIP, so raise the version first in `ItemSense.csproj`, `src/AssemblyInfo.cs` and `src/Plugin.cs`.

## Shader

The outlines and the wave are drawn by `assets/ItemSenseOutline.shader`, which is embedded in the DLL as `assets/itemsense_shaders.bundle`. Rebuild the bundle after every change to the shader:

```powershell
pwsh -File ./tools/Build-ShaderBundle.ps1
```
