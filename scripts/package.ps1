# NextStar Constellation Desktop — Packaging Wrapper (Windows PowerShell 5.1 & PowerShell 7+)
$ErrorActionPreference = "Stop"
$InstallerScript = Join-Path (Split-Path -Parent $PSScriptRoot) "installer\build-installer.ps1"
& powershell -NoProfile -ExecutionPolicy Bypass -File $InstallerScript
if ($LASTEXITCODE -ne 0) { throw "Échec de la création de l'installateur Windows NextStarSetup.exe" }
