# Checks

For Git Bash on Windows, with Python and Pillow. Unity can only build while Unity Hub is open, because the licence comes from there. `export SNOW_OUT=/some/folder` first; all results go there. None of this touches real saves.

- `powershell -ExecutionPolicy Bypass -File Tools/check/unity.ps1 build -quit -executeMethod BuildScript.BuildDevelopment` builds `Build/Dev/ChristmasTree.exe`, which everything below except the tests needs. `BuildScript.BuildWindows` builds the release version.
- `tests.sh`: the EditMode tests.
- `tour.sh input screens rings`: plays the game by itself. `input` uses keyboard and mouse, `screens` goes through every menu, the saves and the ending, `rings` measures the frame rate per area (run it alone).
- `reopen.sh`: quits, waits an hour on paper and opens the game again.
- `film.sh gnomes|effects <columns> <frames> <scene>...`: films animations as contact sheets. The scene names are in `DemoGnomes.cs` and `DemoEffects.cs`.
