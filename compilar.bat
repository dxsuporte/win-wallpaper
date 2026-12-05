@echo off
title Compilar IdentidadeVisual.exe

C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /target:winexe /r:System.Web.Extensions.dll /out:IdentidadeVisual.exe IdentidadeVisual.cs

if %errorLevel% equ 0 (
    echo.
    echo [OK] IdentidadeVisual.exe compilado com sucesso!
) else (
    echo.
    echo [ERRO] Falha na compilacao.
)
pause
