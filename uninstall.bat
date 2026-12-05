@echo off
title Desinstalador win-wallpaper - DX Suporte TI

net session >nul 2>&1
if %errorLevel% neq 0 (
    echo [ERRO] Execute este desinstalador como Administrador!
    pause
    exit /b
)

echo Removendo tarefas agendadas e registros...
schtasks /delete /tn "WinWallpaperSync" /f >nul 2>&1
reg delete "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run" /v "WinWallpaperUser" /f >nul 2>&1
reg delete "HKLM\SOFTWARE\WallpaperApp" /f >nul 2>&1
reg delete "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\PersonalizationCSP" /f >nul 2>&1
reg delete "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\OEMInformation" /f >nul 2>&1
reg delete "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer" /v "UseDefaultTile" /f >nul 2>&1

echo Restaurando avatar padrao do Windows...
if exist "C:\ProgramData\win-wallpaper\backup_avatar" (
    copy /Y "C:\ProgramData\win-wallpaper\backup_avatar\user*.png" "C:\ProgramData\Microsoft\User Account Pictures\" >nul 2>&1
)

echo Restaurando papel de parede padrao do Windows...
set "WALL_PADRAO=C:\Windows\Web\Wallpaper\Windows\img0.jpg"
if exist "%WALL_PADRAO%" (
    reg add "HKCU\Control Panel\Desktop" /v "Wallpaper" /t REG_SZ /d "%WALL_PADRAO%" /f >nul
    reg add "HKCU\Control Panel\Desktop" /v "WallpaperStyle" /t REG_SZ /d "10" /f >nul
    reg add "HKCU\Control Panel\Desktop" /v "TileWallpaper" /t REG_SZ /d "0" /f >nul
    RUNDLL32.EXE user32.dll,UpdatePerUserSystemParameters ,1 ,True
)

echo Removendo pasta de instalacao...
rmdir /S /Q "C:\ProgramData\win-wallpaper" >nul 2>&1

echo.
echo [OK] Desinstalacao concluida e padrao do Windows restaurado!
pause
