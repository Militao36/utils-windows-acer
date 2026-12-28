@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /win32icon:recursos\icone.ico /win32manifest:recursos\app.manifest /resource:recursos\icone.ico,icone.ico /resource:recursos\jogos.txt,jogos.txt /r:System.Management.dll /out:UtilsWindowsAcer.exe /recurse:src\*.cs
if errorlevel 1 (echo Erro ao compilar. Feche o programa se ele estiver aberto.) else (echo Pronto: UtilsWindowsAcer.exe)
if not "%1"=="/auto" pause
