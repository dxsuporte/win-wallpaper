@echo off
title Instalador win-wallpaper - DX Suporte TI

net session >nul 2>&1
if %errorLevel% neq 0 (
    echo [ERRO] Execute este instalador como Administrador!
    pause
    exit /b
)

echo ==================================================
echo       INSTALADOR WIN-WALLPAPER - DX SUPORTE
echo ==================================================
echo.
echo Buscando lista de clientes no GitHub...
echo.

set "URL_JSON=https://github.com/dxsuporte/win-wallpaper/blob/main/client.json?raw=true"

powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12; " ^
  "try { " ^
  "  $json = Invoke-RestMethod -Uri '%URL_JSON%' -Headers @{'User-Agent'='DXSuporte'}; " ^
  "  $chaves = @($json.PSObject.Properties.Name); " ^
  "  if ($chaves.Count -eq 0) { exit 1 } " ^
  "  Write-Host 'Clientes disponiveis:' -ForegroundColor Cyan; " ^
  "  for ($i = 0; $i -lt $chaves.Count; $i++) { " ^
  "    $id = $chaves[$i]; " ^
  "    $nome = $json.$id.oem_nome; " ^
  "    Write-Host ('  [{0}] {1} ({2})' -f ($i + 1), $id, $nome); " ^
  "  } " ^
  "  Write-Host ''; " ^
  "  $escolha = Read-Host 'Digite o numero do cliente'; " ^
  "  $idx = [int]$escolha - 1; " ^
  "  if ($idx -ge 0 -and $idx -lt $chaves.Count) { " ^
  "    $chaves[$idx] | Out-File -FilePath '$env:TEMP\cliente_selecionado.txt' -Encoding ASCII -NoNewline; " ^
  "  } else { exit 1 } " ^
  "} catch { exit 1 }"

if %errorLevel% neq 0 (
    echo.
    echo [ERRO] Nao foi possivel carregar a lista ou opcao invalida.
    pause
    exit /b
)

set /p CLIENTE=<"%TEMP%\cliente_selecionado.txt"
del "%TEMP%\cliente_selecionado.txt" >nul 2>&1

echo.
echo Instalando para o cliente: %CLIENTE% ...

mkdir "C:\ProgramData\win-wallpaper" 2>nul

:: Faz backup dos avatares originais do Windows (apenas na primeira instalacao)
if not exist "C:\ProgramData\win-wallpaper\backup_avatar" (
    mkdir "C:\ProgramData\win-wallpaper\backup_avatar" 2>nul
    copy /Y "C:\ProgramData\Microsoft\User Account Pictures\user*.png" "C:\ProgramData\win-wallpaper\backup_avatar\" >nul 2>&1
)

copy /Y "%~dp0win-wallpaper.exe" "C:\ProgramData\win-wallpaper\win-wallpaper.exe" >nul
copy /Y "%~dp0uninstall.bat" "C:\ProgramData\win-wallpaper\uninstall.bat" >nul

reg add "HKLM\SOFTWARE\WallpaperApp" /v "Cliente" /t REG_SZ /d "%CLIENTE%" /f >nul

schtasks /create /tn "WinWallpaperSync" /tr "\"C:\ProgramData\win-wallpaper\win-wallpaper.exe\"" /sc onstart /ru SYSTEM /rl HIGHEST /f >nul
reg add "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run" /v "WinWallpaperUser" /t REG_SZ /d "\"C:\ProgramData\win-wallpaper\win-wallpaper.exe\" /user" /f >nul

echo Sincronizando imagens e aplicando configuracoes...
"C:\ProgramData\win-wallpaper\win-wallpaper.exe"
"C:\ProgramData\win-wallpaper\win-wallpaper.exe" /user

echo.
echo [OK] Instalacao concluida com sucesso para: %CLIENTE%
pause
