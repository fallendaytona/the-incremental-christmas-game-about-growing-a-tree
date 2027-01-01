; Built by release.ps1, which passes Version, Stage and Out.
[Setup]
AppId={{6F1C2A74-3B0E-4C55-9D57-2C8E5B1A9F43}
AppName=The Incremental Christmas Game About Growing A Tree
AppVersion={#Version}
AppPublisher=fallendaytona
DefaultDirName={autopf}\ChristmasTree
DefaultGroupName=Christmas Tree
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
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
