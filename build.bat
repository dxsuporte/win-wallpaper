@echo off
title Build win-wallpaper (Instalador Unico C#)

set "DIR_PROJ=%~dp0"
set "DIR_BUILD=%DIR_PROJ%build"

:: 1. Limpa e recria a pasta build
if exist "%DIR_BUILD%" rmdir /S /Q "%DIR_BUILD%"
mkdir "%DIR_BUILD%"

:: 2. Compila o agente principal (win-wallpaper.exe)
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /r:System.Web.Extensions.dll /out:"%DIR_BUILD%\win-wallpaper.exe" "%DIR_PROJ%main.cs"

if %errorLevel% neq 0 (
    echo [ERRO] Falha na compilacao do main.cs.
    pause
    exit /b
)

:: 3. Copia os scripts para a pasta build
copy /Y "%DIR_PROJ%install.bat" "%DIR_BUILD%\install.bat" >nul
copy /Y "%DIR_PROJ%uninstall.bat" "%DIR_BUILD%\uninstall.bat" >nul

:: 4. Compila o instalador unico embutindo os 3 arquivos dentro dele
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe ^
  /resource:"%DIR_BUILD%\win-wallpaper.exe",win-wallpaper.exe ^
  /resource:"%DIR_BUILD%\install.bat",install.bat ^
  /resource:"%DIR_BUILD%\uninstall.bat",uninstall.bat ^
  /out:"%DIR_BUILD%\setup-win-wallpaper.exe" "%DIR_PROJ%installer.cs"

if %errorLevel% equ 0 (
    echo.
    echo [OK] Instalador unico gerado com sucesso!
    echo Arquivo pronto para distribuicao:
    echo   - build\setup-win-wallpaper.exe
) else (
    echo.
    echo [ERRO] Falha ao gerar o setup-win-wallpaper.exe.
)
pause
