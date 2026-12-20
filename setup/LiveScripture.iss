; Live Scripture setup. Built by BuildSetup.bat; needs Inno Setup 6 (https://jrsoftware.org/isinfo.php).
; Standard Windows setup for the current user: no administrator password, listed in Settings > Apps, and removable there.
; /DTest builds a copy that can be installed and removed on a computer in use without touching the real app.

#define AppName "Live Scripture"
#define AppExe "Live Scripture.exe"
#define AppVersion GetVersionNumbersString("..\publish\LiveScripture.exe")
#define AppVersion Copy(AppVersion, 1, RPos(".", AppVersion) - 1)

[Setup]
#ifdef Test
AppId=mrvutter.LiveScripture.Test
AppName={#AppName} Test
OutputBaseFilename=Test Setup
#else
AppId=mrvutter.LiveScripture
AppName={#AppName}
; The app holds this name while it is open, so setup asks for it to be closed instead of closing it during a service.
AppMutex=LiveScripture.SingleInstance
OutputBaseFilename=LiveScripture-Setup
#endif
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Vutter Limited
AppPublisherURL=https://github.com/mrvutter/livescripture
AppSupportURL=https://github.com/mrvutter/livescripture/issues
AppCopyright=Copyright (C) 2026 Vutter Limited
VersionInfoVersion={#AppVersion}
VersionInfoDescription={#AppName} Setup
VersionInfoProductName={#AppName}
#ifdef Test
DefaultDirName={localappdata}\Temp\SetupTest\{#AppName}
#else
DefaultDirName={localappdata}\Programs\{#AppName}
#endif
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.14393
DisableWelcomePage=no
DisableProgramGroupPage=yes
WizardStyle=modern dark
WizardBackColor=#141414
WizardImageBackColor=#141414
WizardSmallImageBackColor=#141414
WizardImageFile=wizard.png
WizardSmallImageFile=wizard-small.png
SetupIconFile=..\src\LiveScripture\app.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
OutputDir=..\dist
Compression=lzma2/max
SolidCompression=yes

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\publish\LiveScripture.exe"; DestDir: "{app}"; DestName: "{#AppExe}"; Flags: ignoreversion
Source: "..\publish\*"; DestDir: "{app}"; Excludes: "LiveScripture.exe,*.pdb"; Flags: ignoreversion recursesubdirs
Source: "..\licences\*.txt"; DestDir: "{app}\Models"; Flags: ignoreversion
; The speech model: already packed tightly, so it is stored as it is.
Source: "..\Models\*.gguf"; DestDir: "{app}\Models"; Flags: ignoreversion nocompression
; A larger model kept in a "Models" folder beside the setup is installed too.
Source: "{src}\Models\*.gguf"; DestDir: "{app}\Models"; Flags: external ignoreversion skipifsourcedoesntexist
Source: "{src}\Models\*.txt"; DestDir: "{app}\Models"; Flags: external ignoreversion skipifsourcedoesntexist

[Icons]
#ifdef Test
Name: "{app}\..\Desktop\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon
Name: "{app}\..\Start\{#AppName}"; Filename: "{app}\{#AppExe}"
#else
Name: "{userdesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon
Name: "{userprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"

[Registry]
; Versions before this one listed themselves; remove that line so the app is not listed twice.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Uninstall\LiveScripture"; Flags: deletekey dontcreatekey
#endif

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: files; Name: "{app}\Models\*.gguf"
Type: files; Name: "{app}\Models\*.txt"
Type: dirifempty; Name: "{app}\Models"
Type: dirifempty; Name: "{app}"
