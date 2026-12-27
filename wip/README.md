# Where the work stopped (27 December 2026)

This folder holds unfinished work and helper scripts. Unity ignores it. Delete it once everything below is merged.

## State of the main project
Builds without errors, 50 of 50 EditMode tests pass, 25 of 25 play-through checks pass (`-tour`, parts `input` and `screens`). Newest build: `Build/Dev/Snowstar.exe` (F1 cheats, F2 noclip). Merged: new rules, interface, save slots, music, voices, props, signs, final hands and machine. Gnomes and world effects are in as earlier versions.

## Not merged yet
All agents were stopped in the middle of their work. Their files build in their own copies but have not been reviewed or tested in the main project.
- `gnomes/` (also new: `GnomeArrival.cs`): arrival cutscene, voices with speech bubbles, thrown bodies, relighting fires. Known open: skipping the cutscene leaves crate walls in the air; the eye glint shows through closed lids; the run at 240 fps is missing. In the main project the first gnome purchase still has no cutscene (`StartArrival` is empty) and gnomes are silent.
- `effects/` (also new: `Debris.cs`): growing and vanishing ball, dangerous fires, debris, finale. Asked for but not confirmed: things stuck in a big ball must not block the view from the cab.
- `tests/PlayTests.cs`: random long play and save tests, unfinished; whether it compiles was not checked.
- The code review was stopped before it reported anything.

## Next steps
1. Finish and merge `gnomes/` and `effects/` into `Assets/Game/`, feed `Effects.Shake` to the camera, look at both in play.
2. Finish `PlayTests.cs`, copy it to `Assets/Tests/`.
3. Redo the code review, then measure performance per area (`-tour` part `rings`), with 4x MSAA and motion blur on.
4. Release build (`BuildScript.BuildWindows`), check saving, quitting, reopening and offline progress in it.
5. Independent inspection against `PLAN.md`, fixes, push.
6. Later: tabs and polish for the settings.

`scripts/` has the build, test, film and pacing helpers. They contain paths of the old temporary folder that have to be adjusted. `BRIEF.md` is what the agents were told.
