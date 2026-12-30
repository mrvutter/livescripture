; Live Scripture setup. Built by BuildSetup.bat; needs Inno Setup 6 (https://jrsoftware.org/isinfo.php).
; Standard Windows setup for the current user: no administrator password, listed in Settings > Apps, and removable there.
; /DUpdate builds the small one: only for computers that have the app (and so its listening file) already.
; /DTest builds a copy that can be installed and removed on a computer in use without touching the real app.

#define AppName "Live Scripture"
#define AppExe "Live Scripture.exe"
#define FileVersion GetVersionNumbersString("..\publish\LiveScripture.exe")
#define LastPart Copy(FileVersion, RPos(".", FileVersion) + 1)
; 1.3.6.0 is called 1.3.6, and 1.3.6.5 is called 1.3.6.05, as in the app.
#define AppVersion Copy(FileVersion, 1, RPos(".", FileVersion) - 1) + (LastPart == "0" ? "" : (Len(LastPart) < 2 ? ".0" : ".") + LastPart)

[Setup]
#ifdef Test
AppId=mrvutter.LiveScripture.Test
AppName={#AppName} Test
#ifdef Update
OutputBaseFilename=Test Update
#else
OutputBaseFilename=Test Setup
#endif
#else
AppId=mrvutter.LiveScripture
AppName={#AppName}
; The app holds this name while it is open, so setup asks for it to be closed instead of closing it during a service.
AppMutex=LiveScripture.SingleInstance
#ifdef Update
OutputBaseFilename=LiveScripture-Update
#else
OutputBaseFilename=LiveScripture-Setup
#endif
#endif
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Vutter Limited
AppPublisherURL=https://github.com/mrvutter/livescripture
AppSupportURL=https://github.com/mrvutter/livescripture/issues
AppCopyright=Copyright (C) 2026 Vutter Limited
VersionInfoVersion={#FileVersion}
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
#ifndef Update
; The speech model: already packed tightly, so it is stored as it is.
Source: "..\Models\*.gguf"; DestDir: "{app}\Models"; Flags: ignoreversion nocompression
; A larger model kept in a "Models" folder beside the setup is installed too.
Source: "{src}\Models\*.gguf"; DestDir: "{app}\Models"; Flags: external ignoreversion skipifsourcedoesntexist
Source: "{src}\Models\*.txt"; DestDir: "{app}\Models"; Flags: external ignoreversion skipifsourcedoesntexist
#endif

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


[Code]
// Setup says what it is about to do: a first install, an update, or putting the same version in again.
var
  Before: String;     // the version already on this computer, or empty

function InstalledVersion: String;
begin
  if not RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#SetupSetting("AppId")}_is1', 'DisplayVersion', Result) then
    Result := '';
end;

function Compare(A, B: String): Integer;
var
  X, Y: Int64;
begin
  Result := 0;
  if StrToVersion(A, X) and StrToVersion(B, Y) then
    Result := ComparePackedVersion(X, Y);
end;

function IsUpdate: Boolean;
begin
  Result := Before <> '';
end;

function InitializeSetup: Boolean;
begin
  Result := True;
  Before := InstalledVersion;
#ifdef Update
  if not IsUpdate then
  begin
    SuppressibleMsgBox('This is the small update, for computers that already have {#AppName}.' + #13#10#13#10 +
      'To install {#AppName} here, get the full setup from github.com/mrvutter/livescripture/releases', mbInformation, MB_OK, IDOK);
    Result := False;
    Exit;
  end;
#endif
  if IsUpdate then
  begin
    Log('Already installed: ' + Before);
    if Compare(Before, '{#AppVersion}') > 0 then
      Result := SuppressibleMsgBox('This computer already has a newer {#AppName}, version ' + Before + '.' + #13#10#13#10 +
        'Go back to version {#AppVersion}?', mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES;
  end;
end;

procedure InitializeWizard;
var
  Kept: String;
begin
  if not IsUpdate then Exit;
  Kept := #13#10#13#10 + 'Your settings, Bibles, screen look and sermon notes stay as they are.' + #13#10#13#10 + 'Click Next to continue.';
  if Compare(Before, '{#AppVersion}') = 0 then
  begin
    WizardForm.WelcomeLabel1.Caption := '{#AppName} {#AppVersion} is already installed';
    WizardForm.WelcomeLabel2.Caption := 'Setup will put version {#AppVersion} in again, which repairs any missing or damaged file.' + Kept;
  end
  else
  begin
    WizardForm.WelcomeLabel1.Caption := 'Update {#AppName}';
    WizardForm.WelcomeLabel2.Caption := 'Version ' + Before + ' is on this computer. Setup will update it to version {#AppVersion}.' + Kept;
  end;
end;

procedure CurPageChanged(CurPageID: Integer);
var
  Same: Boolean;
begin
  if not IsUpdate then Exit;
  Same := Compare(Before, '{#AppVersion}') = 0;
  if CurPageID = wpReady then
  begin
    if Same then
    begin
      WizardForm.PageNameLabel.Caption := 'Ready to Repair';
      WizardForm.PageDescriptionLabel.Caption := 'Version {#AppVersion} will be put in again.';
      WizardForm.ReadyLabel.Caption := 'Click Repair to continue.';
      WizardForm.NextButton.Caption := '&Repair';
    end
    else
    begin
      WizardForm.PageNameLabel.Caption := 'Ready to Update';
      WizardForm.PageDescriptionLabel.Caption := 'Version ' + Before + ' will become version {#AppVersion}.';
      WizardForm.ReadyLabel.Caption := 'Click Update to continue.';
      WizardForm.NextButton.Caption := '&Update';
    end;
  end
  else if CurPageID = wpInstalling then
  begin
    if Same then WizardForm.PageNameLabel.Caption := 'Repairing' else WizardForm.PageNameLabel.Caption := 'Updating';
    WizardForm.PageDescriptionLabel.Caption := 'Please wait. This takes a minute or two.';
  end
  else if CurPageID = wpFinished then
  begin
    if Same then WizardForm.FinishedHeadingLabel.Caption := '{#AppName} is repaired' else WizardForm.FinishedHeadingLabel.Caption := '{#AppName} is up to date';
    WizardForm.FinishedLabel.Caption := 'This computer now has version {#AppVersion}.' + #13#10#13#10 + 'Click Finish to close Setup.';
  end;
end;
