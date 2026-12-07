# NextStar Constellation Desktop v3.0 — Eco-CPU Windows Setup Builder
# Builds NextStar.Desktop on a single core (-m:1) to keep CPU cool, embeds payload.zip,
# and produces the native Windows graphical installer: installer\NextStarSetup.exe

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot
$PublishAppDir = Join-Path $RepoRoot "artifacts\NextStarDesktop"
$PayloadDir = Join-Path $RepoRoot "src\NextStar.Installer\Payload"
$PayloadZip = Join-Path $PayloadDir "payload.zip"
$InstallerOutDir = Join-Path $RepoRoot "artifacts\InstallerOut"
$FinalSetupExe = Join-Path $PSScriptRoot "NextStarSetup.exe"

Write-Host "[1/4] Nettoyage des dossiers temporaires..." -ForegroundColor Cyan
if (Test-Path $PublishAppDir) { Remove-Item $PublishAppDir -Recurse -Force }
if (Test-Path $InstallerOutDir) { Remove-Item $InstallerOutDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $PayloadDir | Out-Null

Write-Host "[2/4] Publication Eco-CPU (-m:1) de NextStar.Desktop (Windows x64)..." -ForegroundColor Cyan
dotnet publish (Join-Path $RepoRoot "src\NextStar.Desktop\NextStar.Desktop.csproj") `
    -c Release -r win-x64 --self-contained false `
    -m:1 /p:BuildInParallel=false /p:DebugType=None /p:DebugSymbols=false `
    -o $PublishAppDir --nologo
if ($LASTEXITCODE -ne 0) { throw "Échec de la publication de NextStar.Desktop" }

Write-Host "[3/4] Optimisation & compression de l'archive applicative embarquée (payload.zip)..." -ForegroundColor Cyan
Get-ChildItem -Path $PublishAppDir -Recurse -Include *.pdb, *.xml | Remove-Item -Force -ErrorAction SilentlyContinue
if (Test-Path $PayloadZip) { Remove-Item $PayloadZip -Force }
Compress-Archive -Path (Join-Path $PublishAppDir "*") -DestinationPath $PayloadZip -CompressionLevel Optimal -Force

Write-Host "[4/4] Compilation de l'installateur graphique Windows NextStarSetup.exe..." -ForegroundColor Cyan
dotnet publish (Join-Path $RepoRoot "src\NextStar.Installer\NextStar.Installer.csproj") `
    -c Release -r win-x64 --self-contained false `
    -m:1 /p:BuildInParallel=false /p:PublishSingleFile=true /p:DebugType=None /p:DebugSymbols=false `
    -o $InstallerOutDir --nologo
if ($LASTEXITCODE -ne 0) { throw "Échec de la compilation de NextStarSetup.exe" }

Copy-Item (Join-Path $InstallerOutDir "NextStarSetup.exe") -Destination $FinalSetupExe -Force
$SizeMb = [Math]::Round((Get-Item $FinalSetupExe).Length / 1MB, 2)
Write-Host "SUCCÈS ! Installateur Windows généré : $FinalSetupExe ($SizeMb Mo)" -ForegroundColor Green
