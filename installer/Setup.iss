; Inno Setup script for MusicBee Milkdrop Visualiser, with MilkDrop 3 bundled.
; Build:  installer\build.ps1 -MilkDrop "<folder holding 'MilkDrop 3.exe'>"
; (or: iscc /DMilkDropDir="..." installer\Setup.iss after building the plugin in Release)

#define AppName "MusicBee Milkdrop Visualiser"
#define AppVersion "3.10.0"
#ifndef MilkDropDir
  #error Pass /DMilkDropDir="<folder holding 'MilkDrop 3.exe'>"
#endif
#define PluginDll "..\plugin\bin\Release\net48\mb_MilkdropVisualiser.dll"

[Setup]
AppId={{6B0C7E2A-5D41-4F3C-9B7E-2F6A1C3D8E51}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=toasty-wheeler
AppPublisherURL=https://github.com/toasty-wheeler/musicbee-milkdrop-visualiser
; MusicBee loads plugins from %APPDATA%\MusicBee\Plugins; a portable or Program Files install
; can be chosen on the folder page instead.
DefaultDirName={userappdata}\MusicBee\Plugins
DirExistsWarning=no
AppendDefaultDirName=no
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
; MusicBee holds the DLL open while it runs: offer to close it
CloseApplications=yes
RestartApplications=no
OutputDir=..\dist
OutputBaseFilename=MusicBee-Milkdrop-Visualiser-{#AppVersion}-Setup
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
UninstallDisplayName={#AppName}
UninstallFilesDir={app}\MilkDrop3\uninstall
LicenseFile=license.txt

[Messages]
SelectDirLabel3=Setup will install the plugin into MusicBee's Plugins folder, and MilkDrop 3 into a MilkDrop3 folder inside it.
SelectDirBrowseLabel=For a portable or Program Files copy of MusicBee, choose its Plugins folder instead.

[Files]
Source: "{#PluginDll}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#MilkDropDir}\*"; DestDir: "{app}\MilkDrop3"; Excludes: "settings.ini,uninstall\*"; Flags: recursesubdirs createallsubdirs ignoreversion
Source: "milkdrop-settings.ini"; DestDir: "{app}\MilkDrop3"; DestName: "settings.ini"; Flags: onlyifdoesntexist

[UninstallDelete]
Type: filesandordirs; Name: "{app}\MilkDrop3\Milkdrop3\cache"

[Run]
Filename: "{app}\MilkDrop3\LICENSE.txt"; Description: "Read the MilkDrop 3 licence"; Flags: postinstall shellexec skipifsilent unchecked
