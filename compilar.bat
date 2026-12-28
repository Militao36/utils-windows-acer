@echo off
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 (echo Instale o .NET SDK 10 ou mais novo: https://dotnet.microsoft.com/download& goto fim)
dotnet build UtilsWindowsAcer.csproj -c Release -v quiet -nologo
if errorlevel 1 (echo Erro ao compilar.& goto fim)
dotnet build instalador\Instalador.csproj -c Release -v quiet -nologo
if errorlevel 1 (echo Erro ao compilar o instalador.& goto fim)
copy /y instalador\bin\Release\UtilsWindowsAcer-Instalador.exe UtilsWindowsAcer-Instalador.exe >nul
copy /y bin\Release\UtilsWindowsAcer.exe UtilsWindowsAcer.exe >nul
if errorlevel 1 (echo Compilou, mas nao substituiu o UtilsWindowsAcer.exe. Feche o programa e tente de novo.& goto fim)
echo Prontos: UtilsWindowsAcer.exe e UtilsWindowsAcer-Instalador.exe
certutil -hashfile UtilsWindowsAcer-Instalador.exe SHA256
certutil -hashfile UtilsWindowsAcer.exe SHA256
:fim
if not "%1"=="/auto" pause
