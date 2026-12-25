param(
    [string]$GameManagedPath = 'C:\Steam Games\steamapps\common\Apocalypter\Apocalypter_Data\Managed',
    [string]$BepInExPath = '',
    [string]$OutputDir = (Join-Path $PSScriptRoot 'artifacts')
)

$ErrorActionPreference = 'Stop'
$version = ([regex]::Match((Get-Content (Join-Path $PSScriptRoot 'src/Plugin.cs') -Raw), 'PluginVersion\s*=\s*"([^"]+)"')).Groups[1].Value
if (-not $version) { throw 'Could not read PluginVersion from src/Plugin.cs' }

$zipPath = Join-Path $OutputDir "ItemSense-$version.zip"
if (Test-Path $zipPath) { throw "$zipPath already exists. Raise the version first." }

$buildArgs = @('build', (Join-Path $PSScriptRoot 'ItemSense.csproj'), '-c', 'Release', "-p:GameManagedPath=$GameManagedPath")
if ($BepInExPath) { $buildArgs += "-p:BepInExPath=$BepInExPath" }
& dotnet @buildArgs
if ($LASTEXITCODE) { throw 'Build failed' }
dotnet run --project (Join-Path $PSScriptRoot 'tests/ItemSenseChecks') -c Release "-p:GameManagedPath=$GameManagedPath"
if ($LASTEXITCODE) { throw 'Checks failed' }

$dll = Join-Path $PSScriptRoot 'bin/Release/ItemSense.dll'
$files = @($dll) + ('README.md', 'CHANGELOG.md', 'LICENSE' | ForEach-Object { Join-Path $PSScriptRoot $_ })
New-Item -ItemType Directory -Force $OutputDir | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::Open($zipPath, 'Create')
try {
    foreach ($file in $files) {
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file, "BepInEx/plugins/ItemSense/$(Split-Path $file -Leaf)")
    }
}
finally { $zip.Dispose() }

"Packaged $zipPath"
"DLL SHA-256: $((Get-FileHash $dll).Hash)"
"ZIP SHA-256: $((Get-FileHash $zipPath).Hash)"
