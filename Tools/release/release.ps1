# Makes ChristmasTree-Windows.zip and ChristmasTree-Setup.exe from Build\ (build it first with BuildScript.BuildWindows).
param([Parameter(Mandatory)][string]$Version, [Parameter(Mandatory)][string]$Out)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path "$PSScriptRoot\..\.."
$stage = Join-Path $Out 'ChristmasTree-Windows'
if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
New-Item -ItemType Directory -Force $stage | Out-Null
# Left out: development builds, Unity's symbol backups and builds under the game's old name.
Get-ChildItem "$root\Build" | Where-Object { $_.Name -notmatch '^(Dev|Film|Snowstar.*)$|BackUpThisFolder' } | Copy-Item -Destination $stage -Recurse
Copy-Item "$root\LICENSE" "$stage\LICENSE.txt"
Copy-Item "$root\Assets\Fonts\OFL.txt", "$root\CREDITS.md" $stage
Compress-Archive $stage (Join-Path $Out 'ChristmasTree-Windows.zip') -Force
$iscc = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
& $iscc /Q "/DVersion=$Version" "/DStage=$stage" "/DOut=$Out" "$PSScriptRoot\installer.iss"
if ($LASTEXITCODE) { throw "ISCC failed: $LASTEXITCODE" }
Get-ChildItem $Out -File | Select-Object Name, Length
