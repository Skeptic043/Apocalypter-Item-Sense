param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\2019.1.10f1\Editor\Unity.exe',
    [string]$ProjectDir = (Join-Path $PSScriptRoot '../.local/shader-bundle')
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$ProjectDir = [IO.Path]::GetFullPath($ProjectDir)
$editorDir = Join-Path $ProjectDir 'Assets/Editor'
$output = Join-Path $ProjectDir 'Out/itemsense_shaders.bundle'
$log = Join-Path $ProjectDir 'build.log'

New-Item -ItemType Directory -Force $editorDir | Out-Null
Copy-Item (Join-Path $root 'assets/ItemSenseOutline.shader') (Join-Path $ProjectDir 'Assets') -Force
Copy-Item (Join-Path $PSScriptRoot 'ShaderBundleBuilder.cs') $editorDir -Force
if (Test-Path $output) { Remove-Item $output }

$process = Start-Process $Unity -Wait -PassThru -ArgumentList '-batchmode', '-nographics', '-quit', '-projectPath', "`"$ProjectDir`"", '-executeMethod', 'ShaderBundleBuilder.Build', '-logFile', "`"$log`""
if ($process.ExitCode -or -not (Test-Path $output)) { throw "Unity did not build the bundle. See $log" }
$errors = Select-String -Path $log -Pattern 'Shader error'
if ($errors) { throw ($errors.Line -join "`n") }

Copy-Item $output (Join-Path $root 'assets/itemsense_shaders.bundle') -Force
"Updated assets/itemsense_shaders.bundle ($((Get-Item $output).Length) bytes)"
