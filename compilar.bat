@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /win32icon:icone.ico /win32manifest:app.manifest /resource:icone.ico,icone.ico /out:UtilsWindowsAcer.exe /r:System.Management.dll Programa.cs TrocaDireta.cs Processador.cs Sensores.cs Acer.cs Inicio.cs ModoJogo.cs CurvaVentoinha.cs Economia.cs TelaMonitor.cs
if errorlevel 1 (echo Erro ao compilar. Feche o programa se ele estiver aberto.) else (echo Pronto: UtilsWindowsAcer.exe)
if not "%1"=="/auto" pause
