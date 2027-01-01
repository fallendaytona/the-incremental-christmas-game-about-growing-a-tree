; Built by release.ps1, which passes Version, Stage and Out.
; Updater: the AppId never changes, so running a newer setup over an install replaces its files in place.
; Saves live in %USERPROFILE%\AppData\LocalLow\Snowstar\Snowstar, outside {app}, and are never touched.
[Setup]
AppId={{6F1C2A74-3B0E-4C55-9D57-2C8E5B1A9F43}
AppName=The Incremental Christmas Game About Growing A Tree
AppVersion={#Version}
AppPublisher=fallendaytona
DefaultDirName={autopf}\ChristmasTree
DefaultGroupName=Christmas Tree
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
CloseApplications=yes
RestartApplications=no
UsePreviousTasks=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
LicenseFile={#Stage}\LICENSE.txt
OutputDir={#Out}
OutputBaseFilename=ChristmasTree-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=logo.ico
UninstallDisplayIcon={app}\logo.ico

[InstallDelete]
; Inno keeps files from older builds unless told otherwise. Clear the build's own folders before copying new ones.
; Saves are in LocalLow, so nothing the player made is under these.
Type: filesandordirs; Name: "{app}\ChristmasTree_Data"
Type: filesandordirs; Name: "{app}\MonoBleedingEdge"
Type: filesandordirs; Name: "{app}\D3D12"

[Tasks]
Name: desktopicon; Description: "Create a desktop shortcut"; Flags: unchecked

[Files]
Source: "{#Stage}\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion
Source: "logo.ico"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\The Incremental Christmas Game About Growing A Tree"; Filename: "{app}\ChristmasTree.exe"; IconFilename: "{app}\logo.ico"
Name: "{autodesktop}\Christmas Tree"; Filename: "{app}\ChristmasTree.exe"; IconFilename: "{app}\logo.ico"; Tasks: desktopicon

[Run]
Filename: "{app}\ChristmasTree.exe"; Description: "Start the game"; Flags: nowait postinstall skipifsilent
