param([switch]$NoDeploy)

$ErrorActionPreference = 'Stop'
# Build PvzRhMods and copy the DLL into the game's MelonLoader/Mods folder.
#   .\scripts\build.ps1            -> build + deploy
#   .\scripts\build.ps1 -NoDeploy  -> build only

$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$dotnet = Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet-sdk8\dotnet.exe'
if (-not (Test-Path $dotnet)) { throw "dotnet 8 SDK not found at $dotnet" }
$env:DOTNET_ROOT = Split-Path -Parent $dotnet

$proj = Join-Path $root 'src\PvzRhMods\PvzRhMods.csproj'
& $dotnet build $proj -c Release --nologo -v minimal
if ($LASTEXITCODE -ne 0) { throw "build failed: $LASTEXITCODE" }

if (-not $NoDeploy) {
    $game = 'C:\pvz_RH\植物大战僵尸融合版4.2\植物大战僵尸融合版4.2'
    $mods = Join-Path $game 'Mods'
    if (-not (Test-Path $mods)) { throw "Mods not found at $mods (install MelonLoader first)" }
    $out = Join-Path $root 'src\PvzRhMods\bin\Release\BetterMysteryMode.dll'
    if (-not (Test-Path $out)) { throw "build output missing: $out" }
    Copy-Item -LiteralPath $out -Destination (Join-Path $mods 'BetterMysteryMode.dll') -Force
    $legacy = Join-Path $mods 'PvzRhMods.dll'
    if (Test-Path $legacy) { Remove-Item -LiteralPath $legacy -Force }
    Write-Host "Deployed -> $(Join-Path $mods 'BetterMysteryMode.dll')"
}
