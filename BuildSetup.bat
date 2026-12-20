@echo off
rem Makes "dist\Live Scripture Setup.exe": the app and every file in the Models folder, in one file.
rem Put the light speech model (.gguf) in a folder named Models beside this file first. The licence texts are added by themselves.
setlocal
cd /d "%~dp0"
dotnet publish src\LiveScripture\LiveScripture.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist || exit /b 1
set FILES=
for %%f in (Models\*.gguf) do call set FILES=%%FILES%% "%%~ff"
if not defined FILES (echo No Models folder: the setup will have no speech model inside. & copy /y dist\LiveScripture.exe "dist\Live Scripture Setup.exe" & exit /b 0)
for %%f in (licences\*.txt) do call set FILES=%%FILES%% "%%~ff"
start "" /wait dist\LiveScripture.exe --make-setup "%~dp0dist\Live Scripture Setup.exe" %FILES% || exit /b 1
echo Done: dist\Live Scripture Setup.exe
