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

:: 4. Gera o arquivo de configuracao (.sed) do IExpress para criar o EXE unico
set "SED_FILE=%DIR_BUILD%\pacote.sed"
(
echo [Version]
echo Class=IEXPRESS
echo SEDVersion=3
echo [Options]
echo PackagePurpose=InstallApp
echo ShowInstallProgramWindow=0
echo HideExtractAnimation=1
echo UseLongFileName=1
echo InsideCompressed=0
echo CAB_FixedSize=0
echo CAB_ResvCodeSigning=0
echo RebootMode=N
echo InstallPrompt=
echo DisplayLicense=
echo FinishMessage=
echo TargetName=%DIR_BUILD%\setup-win-wallpaper.exe
echo FriendlyName=Instalador win-wallpaper - DX Suporte TI
echo AppLaunched=cmd.exe /c install.bat
echo PostInstallCmd=^<None^>
echo AdminQuietInstCmd=
echo UserQuietInstCmd=
echo SourceFiles=SourceFiles
echo [Strings]
echo FILE0="win-wallpaper.exe"
echo FILE1="install.bat"
echo FILE2="uninstall.bat"
echo [SourceFiles]
echo SourceFiles0=%DIR_BUILD%\
echo [SourceFiles0]
echo %%FILE0%%=
echo %%FILE1%%=
echo %%FILE2%%=
) > "%SED_FILE%"

:: 5. Executa o IExpress nativo do Windows para empacotar tudo
iexpress.exe /N /Q "%SED_FILE%"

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
