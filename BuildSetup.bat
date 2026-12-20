@echo off
rem Makes dist\LiveScripture-Setup.exe: the standard Windows setup for Live Scripture.
rem Needs the .NET 8 SDK (https://dotnet.microsoft.com/download) and Inno Setup 6 (https://jrsoftware.org/isinfo.php).
rem Put the light speech model (.gguf) in a folder named Models beside this file first.
setlocal
cd /d "%~dp0"
set "ISCC=%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe"
if not exist "%ISCC%" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if not exist "%ISCC%" (echo Inno Setup 6 is not installed. Get it from https://jrsoftware.org/isinfo.php & exit /b 1)
if not exist "Models\*.gguf" (echo Put a speech model in the Models folder first. & exit /b 1)
if exist publish rmdir /s /q publish
dotnet publish src\LiveScripture\LiveScripture.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:DebugType=none -o publish || exit /b 1
"%ISCC%" /Qp %* setup\LiveScripture.iss || exit /b 1
echo Done.
