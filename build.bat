@echo off
title Build win-wallpaper (Instalador Unico)

set "DIR_PROJ=%~dp0"
set "DIR_BUILD=%DIR_PROJ%build"

:: 1. Limpa e recria a pasta build
if exist "%DIR_BUILD%" rmdir /S /Q "%DIR_BUILD%"
mkdir "%DIR_BUILD%"

:: 2. Compila o agente principal
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /target:winexe /r:System.Web.Extensions.dll /out:"%DIR_BUILD%\win-wallpaper.exe" "%DIR_PROJ%main.cs"

if %errorLevel% neq 0 (
    echo [ERRO] Falha na compilacao do main.cs.
    pause
    exit /b
)

:: 3. Copia os scripts para a pasta build
copy /Y "%DIR_PROJ%install.bat" "%DIR_BUILD%\install.bat" >nul
copy /Y "%DIR_PROJ%uninstall.bat" "%DIR_BUILD%\uninstall.bat" >nul

:: 4. Gera o arquivo .sed limpo via PowerShell (sem barra final no SourceFiles0)
set "SED_FILE=%DIR_BUILD%\pacote.sed"
powershell -NoProfile -Command ^
  "$sed = @(" ^
  "'[Version]', 'Class=IEXPRESS', 'SEDVersion=3'," ^
  "'[Options]', 'PackagePurpose=InstallApp', 'ShowInstallProgramWindow=0', 'HideExtractAnimation=1', 'UseLongFileName=1', 'InsideCompressed=0', 'CAB_FixedSize=0', 'CAB_ResvCodeSigning=0', 'RebootMode=N', 'InstallPrompt=', 'DisplayLicense=', 'FinishMessage='," ^
  "'TargetName=%DIR_BUILD%\setup-win-wallpaper.exe'," ^
  "'FriendlyName=Instalador win-wallpaper - DX Suporte TI'," ^
  "'AppLaunched=cmd.exe /c install.bat'," ^
  "'PostInstallCmd=<None>', 'AdminQuietInstCmd=', 'UserQuietInstCmd=', 'SourceFiles=SourceFiles'," ^
  "'[Strings]', 'FILE0=\"win-wallpaper.exe\"', 'FILE1=\"install.bat\"', 'FILE2=\"uninstall.bat\"'," ^
  "'[SourceFiles]', 'SourceFiles0=%DIR_BUILD%'," ^
  "'[SourceFiles0]', '%%FILE0%%=', '%%FILE1%%=', '%%FILE2%%='" ^
  "); Set-Content -Path '%SED_FILE%' -Value $sed -Encoding ASCII"

:: 5. Executa o IExpress nativo do Windows
C:\Windows\System32\iexpress.exe /N /Q "%SED_FILE%"

:: 6. Remove o arquivo temporario .sed
del "%SED_FILE%" >nul 2>&1

if exist "%DIR_BUILD%\setup-win-wallpaper.exe" (
    echo.
    echo [OK] Instalador unico gerado com sucesso!
    echo Arquivo pronto para distribuicao:
    echo   - build\setup-win-wallpaper.exe
) else (
    echo.
    echo [ERRO] Falha ao gerar o pacote IExpress.
)
pause
