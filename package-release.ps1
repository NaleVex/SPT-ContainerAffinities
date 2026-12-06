# Builds and stages a Forge-ready zip that extracts into the SPT root.
$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

$version = "1.1.0"
$pluginFolder = "ContainerAffinities"
$dllName = "ContainerAffinities.dll"
$zipStem = "FunApple-ContainerAffinities-$version"

Write-Host "Building Release..."
dotnet build "$root\ContainerFilterLists.csproj" -c Release
if ($LASTEXITCODE -ne 0) {
    throw "Build failed."
}

$dll = Join-Path $root "bin\Release\$dllName"
if (-not (Test-Path $dll)) {
    throw "Missing build output: $dll"
}

$dist = Join-Path $root "dist"
$stage = Join-Path $dist $zipStem
$pluginStage = Join-Path $stage "BepInEx\plugins\$pluginFolder"
$zipPath = Join-Path $dist "$zipStem.zip"

if (Test-Path $dist) {
    Remove-Item $dist -Recurse -Force
}

New-Item -ItemType Directory -Path $pluginStage -Force | Out-Null
Copy-Item $dll (Join-Path $pluginStage $dllName) -Force
Copy-Item (Join-Path $root "README.md") (Join-Path $pluginStage "README.md") -Force
Copy-Item (Join-Path $root "LICENSE") (Join-Path $pluginStage "LICENSE") -Force

if (Test-Path $zipPath) {
    Remove-Item $zipPath -Force
}

Compress-Archive -Path (Join-Path $stage "BepInEx") -DestinationPath $zipPath -Force

Write-Host "Packaged: $zipPath"
Get-ChildItem $pluginStage | ForEach-Object { Write-Host ("  " + $_.Name) }
