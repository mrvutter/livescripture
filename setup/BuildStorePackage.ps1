# Makes the Microsoft Store package of Live Scripture: dist\LiveScripture.msix
# Run BuildSetup.bat first. Microsoft signs the package after checking it, so people never see the "unknown publisher" warning.
# The identity below is the one Partner Center gave this app (Product management, Product identity).
param(
  [string]$Name = "VutterLimited.LiveScripture",
  [string]$Publisher = "CN=EC72E167-CD46-495B-A20B-1BC72F99083C",
  [string]$PublisherDisplayName = "Vutter Limited"
)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot
$publish = Join-Path $root "publish"
$exe = Join-Path $publish "LiveScripture.exe"
if (-not (Test-Path $exe)) { throw "Run BuildSetup.bat first." }
$makeappx = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\makeappx.exe" | Sort-Object { [version]$_.Directory.Parent.Name } | Select-Object -Last 1
if (-not $makeappx) { throw "The Windows SDK is not installed: https://developer.microsoft.com/windows/downloads/windows-sdk" }
$v = (Get-Item $exe).VersionInfo
if ($v.FilePrivatePart -ne 0) { throw "The Store keeps the fourth part of the number for itself. Give the app a three-part version (such as 1.3.7) for the Store." }
$version = "$($v.FileMajorPart).$($v.FileMinorPart).$($v.FileBuildPart).0"
$esc = { param($s) [Security.SecurityElement]::Escape($s) }

$work = Join-Path $root "publish-store"
New-Item -ItemType Directory -Force $work | Out-Null
$manifest = Join-Path $work "AppxManifest.xml"
@"
<?xml version="1.0" encoding="utf-8"?>
<Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10" xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10" xmlns:rescap="http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities" IgnorableNamespaces="uap rescap">
  <Identity Name="$(& $esc $Name)" Publisher="$(& $esc $Publisher)" Version="$version" ProcessorArchitecture="x64" />
  <Properties>
    <DisplayName>Live Scripture</DisplayName>
    <PublisherDisplayName>$(& $esc $PublisherDisplayName)</PublisherDisplayName>
    <Logo>Assets\StoreLogo.png</Logo>
  </Properties>
  <Dependencies>
    <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.17763.0" MaxVersionTested="10.0.26100.0" />
  </Dependencies>
  <Resources><Resource Language="en-us" /></Resources>
  <Applications>
    <Application Id="App" Executable="LiveScripture.exe" EntryPoint="Windows.FullTrustApplication">
      <uap:VisualElements DisplayName="Live Scripture" Description="Listens to the sermon and finds the scriptures as they are spoken" BackgroundColor="transparent" Square150x150Logo="Assets\Square150x150Logo.png" Square44x44Logo="Assets\Square44x44Logo.png" />
    </Application>
  </Applications>
  <Capabilities>
    <rescap:Capability Name="runFullTrust" />
    <DeviceCapability Name="microphone" />
  </Capabilities>
</Package>
"@ | Set-Content $manifest -Encoding utf8

$map = @('[Files]', "`"$manifest`" `"AppxManifest.xml`"")
$map += Get-ChildItem $publish -Recurse -File | Where-Object Extension -ne ".pdb" | ForEach-Object { "`"$($_.FullName)`" `"$($_.FullName.Substring($publish.Length + 1))`"" }
$map += Get-ChildItem (Join-Path $PSScriptRoot "store") -File | ForEach-Object { "`"$($_.FullName)`" `"Assets\$($_.Name)`"" }
$map += Get-ChildItem (Join-Path $root "Models\*.gguf"), (Join-Path $root "licences\*.txt") | ForEach-Object { "`"$($_.FullName)`" `"Models\$($_.Name)`"" }
$list = Join-Path $work "files.txt"
$map | Set-Content $list -Encoding utf8
$out = Join-Path $root "dist\LiveScripture.msix"
& $makeappx.FullName pack /o /f $list /p $out | Select-Object -Last 2
if ($LASTEXITCODE) { throw "The package was not made." }
