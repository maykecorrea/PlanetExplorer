@echo off
title Instalador - Planet Discover v1.0.0 (PC Ultra AAA)
echo ============================================================
echo   PLANET DISCOVER v1.0.0 - INSTALACAO WINDOWS x64 (AAA)
echo ============================================================
set "TARGET=%LOCALAPPDATA%\Programs\Planet Discover"
echo Instalando em: %TARGET%
if not exist "%TARGET%" mkdir "%TARGET%"
powershell -NoProfile -ExecutionPolicy Bypass -Command "Expand-Archive -Path '%~dp0PlanetDiscover_1.0.0_Win64_Portable.zip' -DestinationPath '%TARGET%' -Force; $ws = New-Object -ComObject WScript.Shell; $dt = [Environment]::GetFolderPath('Desktop') + '\Planet Discover.lnk'; $sc = $ws.CreateShortcut($dt); $sc.TargetPath = '%TARGET%\Planet Discover.exe'; $sc.WorkingDirectory = '%TARGET%'; $sc.IconLocation = '%TARGET%\Planet Discover.exe,0'; $sc.Save(); $sm = [Environment]::GetFolderPath('Programs') + '\Planet Discover.lnk'; $sc2 = $ws.CreateShortcut($sm); $sc2.TargetPath = '%TARGET%\Planet Discover.exe'; $sc2.WorkingDirectory = '%TARGET%'; $sc2.IconLocation = '%TARGET%\Planet Discover.exe,0'; $sc2.Save()"
echo.
echo Instalacao concluida! Atalhos criados na Area de Trabalho e no Menu Iniciar.
echo Abrindo Planet Discover...
start "" "%TARGET%\Planet Discover.exe"
