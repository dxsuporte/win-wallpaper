@echo off
title Instalador de Identidade Visual - DX Suporte TI

net session >nul 2>&1
if %errorLevel% neq 0 (
    echo [ERRO] Execute este instalador como Administrador!
    pause
    exit /b
)

set /p CLIENTE="Digite o ID exato do cliente (ex: cliente_teste): "

if "%CLIENTE%"=="" (
    echo [ERRO] O ID do cliente nao pode ficar vazio.
    pause
    exit /b
)

echo.
echo Instalando arquivos...
mkdir "C:\ProgramData\WallpaperApp" 2>nul
copy /Y "%~dp0IdentidadeVisual.exe" "C:\ProgramData\WallpaperApp\IdentidadeVisual.exe" >nul

reg add "HKLM\SOFTWARE\WallpaperApp" /v "Cliente" /t REG_SZ /d "%CLIENTE%" /f >nul

schtasks /create /tn "IdentidadeVisualSync" /tr "\"C:\ProgramData\WallpaperApp\IdentidadeVisual.exe\"" /sc onstart /ru SYSTEM /rl HIGHEST /f >nul
reg add "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run" /v "IdentidadeVisualUser" /t REG_SZ /d "\"C:\ProgramData\WallpaperApp\IdentidadeVisual.exe\" /user" /f >nul

echo Sincronizando imagens e aplicando configuracoes...
"C:\ProgramData\WallpaperApp\IdentidadeVisual.exe"
"C:\ProgramData\WallpaperApp\IdentidadeVisual.exe" /user

echo.
echo Instalacao concluida com sucesso para o cliente: %CLIENTE%
pause
