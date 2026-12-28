@echo off
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 (echo Instale o .NET SDK 10 ou mais novo: https://dotnet.microsoft.com/download& goto fim)
dotnet build UtilsWindowsAcer.csproj -c Release -v quiet -nologo
if errorlevel 1 (echo Erro ao compilar.& goto fim)
copy /y bin\Release\UtilsWindowsAcer.exe UtilsWindowsAcer.exe >nul
if errorlevel 1 (echo Compilou, mas nao substituiu o .exe. Feche o programa e tente de novo.) else (echo Pronto: UtilsWindowsAcer.exe)
:fim
if not "%1"=="/auto" pause
