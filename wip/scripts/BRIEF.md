# Snowstar: brief for the animation agents

Snowstar is a first-person incremental game in Unity 6 (6000.7.1f1, URP, Windows). You push a snowball through a night-time Christmas village, absorb things, deliver the snow to a tree in a basin, and grow the tree to a star. Satire of corporate Christmas ("Merrily Incorporated"). The user's words: "go all in on the animations, i want to see some cool ass animations". Visual mood: chunky, bevelled, rounded shapes with grainy real-world surfaces, dark scene, warm lamps, glow; goofy, weighty, physical. Never copy characters, props or logos from existing games.

## Your copy
You work in your own full copy of the project (path in your task). Only you use it. Do not open or change `<project folder>`; the main session merges your files. Edit ONLY the files you own (listed in your task) and create new files only with the names given there. If you need a change in a shared file, work around it and list the wish in your report. No git, no downloads, no packages, no new assets: models are generated in code with MeshBuilder, sounds come from the existing names.

## Read first
`Assets/Game/Kit.cs` (Frame, materials, Make/Group/Particles/Spawn/Burst, easing, Spring, Spring3), `Assets/Game/MeshBuilder.cs` (Paint and solids), `Assets/Game/App.cs` (who calls what, order in LateUpdate), `Assets/Core/Game.cs` (rules, state, events), `Assets/Core/Tuning.cs`, `Assets/Game/DebugTools.cs` (demo helpers), `Assets/Game/WorldView.cs`, `Assets/Game/Sound.cs` (sound names), and the current basic versions of your own files. Keep the public members other files already use (grep for them).

## Rules
- Views never change `Game` or its state. They read it and listen to its events.
- `Frame.Dt` is 0 while the game is paused: drive every animation with it, not Time.deltaTime or Time.time, unless it should go on during pauses. Must be stable from 30 to 240 fps (use Kit.Damp and Spring).
- `Bind(Game)` is called for each new or loaded game: reset your state completely, no leftovers and no replayed effects. Events are subscribed on the new Game object there.
- Ball diameter runs from 0.5 to 40 m; everything must scale sensibly. Dozens of absorbs per second happen in late game: pool objects, cap counts, no per-frame allocations worth mentioning, no Instantiate storms. Budget: about 1 ms CPU for your part.
- Models: smooth and detailed (rounded boxes, lathes, tubes), Paint surfaces with texture, warm emissive accents. No flat primitives. Use `Paint.Light` for things that glow, `world.AddLight` or a short-range Light for real light.
- No full-screen flashes or strobing. Camera shake, bob and tilt only if `FirstPerson.Motion` is on.
- Animate with anticipation, overshoot, follow-through, squash and stretch, secondary motion (things that dangle, lag and settle), varied timing between copies. Prefer springs and layered curves to linear lerps. Every action should have weight and a sound (`Sound.Play` / `Sound.PlayAt`).
- C# style of the project: 4 spaces, braces on their own lines, short comments that explain why, `///` summaries, plain English, no regions, no TODOs, no dead code. Simple code, but no cut corners on motion quality.

## Build and look (you must look at your work)
All from Git Bash; <copy> is your project path with forward slashes, <S> is <scratchpad>
1. Build: `powershell -ExecutionPolicy Bypass -File <S>/agent.ps1 "<copy>" build -quit -executeMethod BuildScript.BuildDevelopment` (about 20-40 s; prints compile errors; want `exit 0`).
2. Film: `bash <S>/demo.sh "<copy>/Build/Dev/Snowstar.exe" "<copy>/film" <demo name>` runs your Demo file (`t.Film(label, seconds, every)` saves frames at 30 fps of game time; `every` 1 to 3).
3. Contact sheet: `python <S>/film.py "<copy>/film/<demo>" "<copy>/sheet.png" 4 24` and Read the PNG. Also read single frames at full size to judge details, and consecutive frames to judge timing and arcs.
Write your Demo file as separate short scenes that show each animation from a useful view. For views the player does not have, a demo may set `Camera.main.transform` in a coroutine after `WaitForEndOfFrame`... simpler: disable `t.App.Rig` updates by placing a second Camera with higher depth and destroying it afterwards.
Keep each command within about a minute; keep demos under 30 s of game time per run. Iterate until it looks great: at least four rounds of build, film, look, improve. Judge critically: does it read clearly, does it have weight, does anything clip through the camera, pop, slide or jitter?
Stop only programs you started. Do not spawn further agents.

## Report (your final message)
Files changed, what is animated, public members added that the main session has to call and where, wishes for shared files, known limits, and the path of your best contact sheet. Be brief and honest; say what you did not verify.

# Update: new rules after the player tried the game
Your copy was replaced with the current main version, your own files included (they were merged; keep working on them there). Read the changed parts first: `Assets/Core/Game.cs` (Drive, MakeBall, Heat, SlideProps, events `Made`, `Doused(i)`, `Shoved(i, speed)`), `Frame` in `Kit.cs` (`Heading`, `HasBall`, `Making`, `MakingAt`), `App.cs` (LateUpdate order, Scene screen), `Fires.cs`, `WorldView.Move/Knock`, `Hud.Speak`.
- The ball is only pushed (W) and steered (A/D), never pulled. While pushing, the ball goes along `Frame.Heading`; the view (`Frame.Yaw`) may look elsewhere. Outside pushing, Heading is stale.
- On delivery the ball is gone (`S.HasBall` false, `Frame.HasBall` false). `S.BallX/Z/BallDiameter` then mean nothing: nobody may dodge, light, or hold it. The player rolls a new one by holding the left button on any snow: `Making` runs from 0 to 1 in 1.1 s at `MakingAt` (letting go drops it back to 0), then `Made` fires and the ball lies there, held at once.
- Props move: `Props[i].X/Z` change when kicked or shoved. Fires move too (every second one patrols), and `Braziers[i].Burning` is false for 40 s after the ball rolled into it. Never cache prop or fire positions.
- There are 21 kinds of props (tiers 11 to 20 are small ones near the tree) and 16 upgrades.
- DebugTools: `RingState` has a ball; set `HasBall = false` for scenes without one. `Drive(yaw, pitch, move, push, fast)`: move is relative, x to the side, y ahead.
The user also said "go ALL IN on physics": bodies should be thrown, bounce, tumble, wobble and settle with believable weight. Finish within about 40 minutes of work.
