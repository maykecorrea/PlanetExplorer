param(
    [Parameter(Mandatory=$true)][string]$SteamUser,
    [string]$SteamCmdPath = "C:\steamcmd\steamcmd.exe",
    [string]$AppBuildVdf = "$PSScriptRoot\app_build_planet_discover.vdf"
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path $SteamCmdPath)) {
    throw "steamcmd.exe não encontrado em '$SteamCmdPath'. Baixe o Steamworks SDK -> tools\ContentBuilder\builder\steamcmd.exe e informe -SteamCmdPath."
}

$winExe = Resolve-Path "$PSScriptRoot\..\Game\Builds\Windows64\Planet Discover.exe" -ErrorAction SilentlyContinue
if (-not $winExe) {
    throw "Build Windows x64 não encontrado em Game\Builds\Windows64\Planet Discover.exe. Execute Installer\build_windows_installer.ps1 ou o menu Unity primeiro."
}

New-Item -ItemType Directory -Force -Path "$PSScriptRoot\output" | Out-Null

Write-Host "[SteamPipe] Enviando Planet Discover para a Steam como usuário '$SteamUser'..." -ForegroundColor Cyan
& $SteamCmdPath +login $SteamUser +run_app_build "$AppBuildVdf" +quit
if ($LASTEXITCODE -ne 0) {
    throw "SteamCMD falhou com código $LASTEXITCODE."
}
Write-Host "[SteamPipe] Upload concluído com sucesso! Verifique a aba Builds no painel Steamworks." -ForegroundColor Green
