@echo off
title Desinstalador de Identidade Visual - DX Suporte TI

net session >nul 2>&1
if %errorLevel% neq 0 (
    echo [ERRO] Execute este desinstalador como Administrador!
    pause
    exit /b
)

echo Removendo tarefas e registros...
schtasks /delete /tn "IdentidadeVisualSync" /f >nul 2>&1
reg delete "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run" /v "IdentidadeVisualUser" /f >nul 2>&1
reg delete "HKLM\SOFTWARE\WallpaperApp" /f >nul 2>&1
reg delete "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\PersonalizationCSP" /f >nul 2>&1
reg delete "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\OEMInformation" /f >nul 2>&1
reg delete "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer" /v "UseDefaultTile" /f >nul 2>&1

echo Removendo pasta do programa...
rmdir /S /Q "C:\ProgramData\WallpaperApp" >nul 2>&1

echo.
echo Desinstalacao concluida com sucesso!
pause
