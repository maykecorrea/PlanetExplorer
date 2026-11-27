param(
    [switch]$SkipUnityBuild,
    [string]$Version = "1.0.0"
)

$ErrorActionPreference = "Stop"
$RepoRoot = (Resolve-Path "$PSScriptRoot\..").Path
$UnityExe = Join-Path $RepoRoot "6000.3.28f1\Editor\Unity.exe"
$GameDir = Join-Path $RepoRoot "Game"
$BuildDir = Join-Path $GameDir "Builds\Windows64"
$OutDir = Join-Path $PSScriptRoot "output"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

if (-not $SkipUnityBuild) {
    $running = Get-Process -Name Unity -ErrorAction SilentlyContinue
    if ($running) {
        throw "Já existe uma instância do Unity em execução (PID $($running[0].Id)). Feche-a antes de compilar."
    }

    $logFile = Join-Path $GameDir "Logs\build_win64.log"
    New-Item -ItemType Directory -Force -Path (Split-Path $logFile) | Out-Null
    Write-Host "[1/3] Compilando Planet Discover Windows x64 AAA na Unity 6..." -ForegroundColor Cyan
    $proc = Start-Process -FilePath $UnityExe -ArgumentList "-batchmode -nographics -quit -projectPath `"$GameDir`" -buildTarget Win64 -executeMethod PlanetDiscover.Editor.PlanetDiscoverDesktopBuilder.BuildWindows64Batch -logFile `"$logFile`"" -Wait -PassThru
    if ($proc.ExitCode -ne 0) {
        throw "Build Unity Windows x64 falhou com ExitCode=$($proc.ExitCode). Veja o log em $logFile"
    }
}

$ExePath = Join-Path $BuildDir "Planet Discover.exe"
if (-not (Test-Path $ExePath)) {
    throw "Executável não encontrado em '$ExePath'."
}

# Remove pastas de debug que não vão para o jogador final
Get-ChildItem $BuildDir -Directory -Filter "*_DoNotShip*" -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force
Get-ChildItem $BuildDir -Directory -Filter "*_BackUpThisFolder_*" -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force

# Gera pacote portátil limpo (.zip) para testes e distribuição direta
$ZipPath = Join-Path $OutDir "PlanetDiscover_${Version}_Win64_Portable.zip"
if (Test-Path $ZipPath) { Remove-Item $ZipPath -Force }
Write-Host "[2/3] Empacotando versão portátil limpa em $ZipPath..." -ForegroundColor Cyan
Compress-Archive -Path "$BuildDir\*" -DestinationPath $ZipPath -CompressionLevel Optimal

# Compila Instalador Inno Setup se ISCC.exe estiver instalado
$Iscc = Get-Command iscc -ErrorAction SilentlyContinue
if (-not $Iscc) {
    $candidates = @(
        "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
        "C:\Program Files\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    )
    foreach ($c in $candidates) {
        if (Test-Path $c) { $Iscc = Get-Item $c; break }
    }
}

$SetupExe = Join-Path $OutDir "PlanetDiscover_Setup_${Version}_Win64.exe"
if ($Iscc) {
    $isccExe = if ($Iscc.Source) { $Iscc.Source } else { $Iscc.FullName }
    Write-Host "[3/3] Gerando Instalador Windows via Inno Setup ($isccExe)..." -ForegroundColor Cyan
    & $isccExe "$PSScriptRoot\PlanetDiscover_Windows.iss"
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup falhou com código $LASTEXITCODE" }
} else {
    Write-Host "[3/3] Inno Setup 6 não encontrado — gerando Instalador Local rápido PowerShell (.cmd) + Portable .zip..." -ForegroundColor Yellow
    $InstallCmd = Join-Path $OutDir "Instalar_PlanetDiscover_Local.cmd"
    @"
@echo off
title Instalador Local - Planet Discover v$Version
echo ============================================================
echo   PLANET DISCOVER v$Version - INSTALACAO LOCAL (SEM ADMIN)
echo ============================================================
set "TARGET=%LOCALAPPDATA%\Programs\Planet Discover"
echo Instalando em: %TARGET%
if not exist "%TARGET%" mkdir "%TARGET%"
powershell -NoProfile -ExecutionPolicy Bypass -Command "Expand-Archive -Path '%~dp0PlanetDiscover_${Version}_Win64_Portable.zip' -DestinationPath '%TARGET%' -Force; `$ws = New-Object -ComObject WScript.Shell; `$sc = `$ws.CreateShortcut([Environment]::GetFolderPath('Desktop') + '\Planet Discover.lnk'); `$sc.TargetPath = '%TARGET%\Planet Discover.exe'; `$sc.WorkingDirectory = '%TARGET%'; `$sc.Save()"
echo.
echo Instalacao concluida! Atalho criado na Area de Trabalho.
echo Abrindo Planet Discover...
start "" "%TARGET%\Planet Discover.exe"
"@ | Set-Content -Path $InstallCmd -Encoding ASCII
}

# Gera SHA256SUMS.txt para verificação pública de integridade
$HashFile = Join-Path $OutDir "SHA256SUMS.txt"
$HashLines = @()
Get-ChildItem $OutDir -File | Where-Object { $_.Extension -in @(".exe", ".zip") } | ForEach-Object {
    $h = (Get-FileHash $_.FullName -Algorithm SHA256).Hash
    $HashLines += "$h  $($_.Name)"
}
$HashLines | Set-Content -Path $HashFile -Encoding UTF8

Write-Host "BUILD_AND_PACKAGE_COMPLETE!" -ForegroundColor Green
Get-ChildItem $OutDir -File | Select-Object Name, @{N="MB";E={[math]::Round($_.Length/1MB,2)}} | Format-Table -AutoSize
