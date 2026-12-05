@echo off
title Build win-wallpaper
set "DIR_PROJ=%~dp0"
set "DIR_BUILD=%DIR_PROJ%build"
set "TEMP_EXE=%TEMP%\win-wallpaper.exe"
set "CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if not exist "%DIR_PROJ%config.txt" (
    echo [ERRO] Arquivo config.txt nao encontrado na raiz do projeto.
    pause
    exit /b
)

if exist "%DIR_BUILD%" rmdir /S /Q "%DIR_BUILD%"
mkdir "%DIR_BUILD%"

"%CSC%" /nologo /target:winexe /r:System.Web.Extensions.dll /out:"%TEMP_EXE%" "%DIR_PROJ%main.cs"
if %errorLevel% neq 0 (
    echo [ERRO] Falha ao compilar main.cs.
    pause
    exit /b
)

"%CSC%" /nologo /target:exe /r:System.Web.Extensions.dll ^
    /resource:"%TEMP_EXE%",win-wallpaper.exe ^
    /resource:"%DIR_PROJ%config.txt",config.txt ^
    /out:"%DIR_BUILD%\setup-win-wallpaper.exe" "%DIR_PROJ%installer.cs"

del "%TEMP_EXE%" >nul 2>&1

if %errorLevel% equ 0 (
    echo [OK] Gerado: build\setup-win-wallpaper.exe
) else (
    echo [ERRO] Falha ao gerar o instalador.
)
pause
