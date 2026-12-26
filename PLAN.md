# Snowstar: plan

## Goal
A complete first-person incremental game in Unity 6 for Windows. You push a snowball through one village, bring it to a sapling, and grow the tree until it touches the North Star. The star looks unreachable at first and becomes reachable through upgrades and replanting.

## Confirmed by the user
- Snowball plus Star Tree on one village map.
- Windows PC, mouse and keyboard.
- First person. The player walks freely. Next to the snowball a prompt appears; holding the left mouse button pushes the ball with WASD. Upgrades suit that idea.
- More realistic graphics with smoother, more detailed models. Mood, finish and graphic style take inspiration from the CRACK screenshots the user sent: chunky bevelled shapes, grainy real-world surfaces, dark scenes with warm lamps and glow, tools in the foreground, a thin outlined HUD. No characters, props, logos or text are copied.
- Approved free assets: CC0 sounds (OpenGameArt), CC0 surface textures (Poly Haven), Barlow Condensed (OFL). Sources are listed in `CREDITS.md`. Models are still made in code.
- A polished, smooth and simple interface.
- When the ball is taller than the player, a company pushing machine with a dashboard takes over and its cab rises with the ball.
- Go all in on animation. Separate agents build it in parallel.
- 2-4 hours to finish, with offline progress.
- No outside research.
- The currency is called Cheer, so it is not confused with the snow the ball is made of.
- The game has satire. The target is corporate Christmas: the village is run by a company that treats the tree as a quarterly growth target. It mocks management-speak and holiday commerce, never a real company or person.

## Core loop
1. Walk freely with WASD, look with the mouse, hold Shift to sprint. Within 1.4 m of the ball's surface and facing it (60 degrees to either side), a prompt offers to push. While the left mouse button is held, WASD pushes the ball relative to the view and the player stands behind it as seen from the view direction. If that spot is blocked by a wall, the basin or a prop, the player takes the nearest free spot around the ball, so letting go never leaves them inside anything; the view eases there. The ball keeps 0.9 m to a closed ice wall for this reason. Releasing the button lets go; the ball rolls out and melts as usual. The player is a circle that is blocked by the ball, the basin, the closed ice wall and present props larger than 1 m.
   Below 1.7 m the player pushes with gloved hands. Above that the pushing machine unfolds when the player takes hold and folds away on release or when the ball falls below 1.5 m. Its cab stays inside the ball's outline as seen from above and higher than its top, so it cannot enter buildings or walls that the ball itself cannot touch. The machine only changes the view, not the rules.
   Shift while pushing charges: 1.5x speed, and props up to 0.85 x `d` can be absorbed, while stamina lasts. Stamina refills while not charging. Once it is empty, Shift has to be released before the next charge.
2. Absorb props no larger than 0.7 x ball diameter `d`. New diameter is `cbrt(d^3 + k * propSize^3)`. Rolling over snow also adds a little volume. Bigger props block the ball. If growth makes the ball overlap a blocker, the controller pushes it out along the shortest free direction; if none is free, it returns to the last free position.
3. The ball melts: it loses a fraction of its volume per second, faster near braziers and occupied cottages. It never drops below the starting diameter.
4. Roll into the tree's basin to deposit. `gain = (d^3 - d0^3) * yield * seedMultiplier`, where `d0` is the current starting diameter. Gain is never negative, and a gain of about zero is not a deposit. When `d0` changes, the carried ball changes volume by the same amount (`d^3 += newD0^3 - oldD0^3`), so the collected snow keeps its value. The ball must leave the basin before it can deposit again. Gain is added both to spendable Cheer and to the run's Water. The interface shows Cheer and tree height only; Water stays internal. The ball resets to the starting size.
5. Tree height is a function of Water only: `H = a * Water^b`, `b < 1`. Spending Cheer never shrinks the tree.

Absorbed props respawn after a delay, so the village never empties. A prop does not respawn while the ball or the player overlaps its spot.

Layout rules: the tree stands in the centre of five concentric rings. A circular ice wall closes each ring and disappears completely when its milestone is reached, so there are no gate openings to fit through. Four straight avenues lead to the tree. A prop of size `s` only blocks balls smaller than `s / 0.7`, so every prop keeps at least `1.6 * s` between its centre and each avenue's axis; that leaves any ball it can block a corridor 1.5x the ball's width. The ball deposits when it touches the basin, so any size fits. Each ring has a growth cap: absorbing or rolling in that ring cannot grow the ball past it. The cap only limits growth and never shrinks a ball carried in from another ring. A "company shuttle" key returns the ball to just outside the basin and costs 30% of the collected snow, so it is a way out and not a free trip home.

## Progression
- Prop tiers: pebble, mitten, bucket, sled, fence, snowman, cart, shed, cottage, church, pine hill. Each tier needs a larger ball.
- Tree height milestones open village rings (ice walls melt) and offer a choice of 1 of 3 ornaments, which last until replanting.
- Cheer upgrades, presented as work equipment: speed (boots), stamina (espresso), pack density (`k`), cold (less melt), deposit yield, magnet radius, starting size, snow gnomes.
- Snow gnomes roll snowballs on their own and give passive Cheer and Water. They are the only source of offline progress: 25% of the gnome rate for up to 2 hours away, so at most 30 minutes of gnome income per break. A negative elapsed time (clock moved back) gives zero. Before the first win, offline Water can cross milestones but stops just below the star. It never lowers existing Water, and after the win there is no such limit. During play, any Water gain that reaches the star wins, from a deposit or from gnomes.
- One gain can cross several milestones. Each one queues its own ornament choice, shown one after another. Claimed milestones and pending choices, with their offered options, are saved.
- Replant: available from a height threshold. Resets Water, Cheer, upgrades (gnomes included), ornaments, claimed milestones, pending choices, ice walls (closed) and props (all present). The ball returns to its starting size beside the tree, so no old mass carries over. Seeds, settings, statistics and the won flag stay. Grants Seeds from the height reached. Each Seed raises the permanent multiplier. A confirmation dialog lists what is lost and gained. Expected 4-6 replants before winning.
- Win: height reaches the star. Ending scene, run statistics, then the player may keep playing. The won flag is saved, so the ending does not replay on its own.

## Full-game surface
Title screen, continue and new game (new game confirms before overwriting a save), pause menu, settings (music and sound volume, fullscreen, mouse sensitivity, field of view, camera motion on or off), first-run hints, ending screen, quit.

Absorbable props have an outline. The nearest props that are still too big carry a tag with the ball size they need, so nothing depends on colour alone. No flashing effects. The HUD is small: a work order with the next goal, Cheer, and a ball panel with size, value and stamina. Upgrades are bought on a requisition sheet opened with Tab, which also holds the replant button. The mouse pointer is locked during play and free on every other screen and when the window loses focus. After any screen closes, the left mouse button has to be pressed again to take hold.

Pause menu, requisition sheet, ornament choice and confirmation dialogs pause everything: movement, melt, gnomes and respawn. The game runs in the background, so an unfocused window keeps playing.

## Technical approach
- Unity 6000.7.1f1 (installed, with Windows build support), URP (Universal 3D template), Input System package, UI Toolkit (UXML and USS in text).
- One scene with one bootstrap component. Village, props, gloves, machine, gnomes and tree are generated in code from rounded boxes, turned profiles and displaced spheres with smooth normals, with a fixed layout seed. The layout data (tier, size, count and position per ring) lives in `Game.Core`, shared by the game and the tests.
- One custom URP surface shader: tint and surface index per vertex, two texture arrays (colour with roughness, normals) projected from three sides, snow settling on faces that point up. It has shadow, depth and depth-normals passes. Night lighting with a cool moon, warm lamps, ambient occlusion, bloom and film tone mapping.
- Animation is procedural code driven by `Game` events and state, split into files with one owner each: hands, camera and machine (`FirstPerson.cs`, `Machine.cs`); gnome workers (`Gnomes.cs`); world effects such as absorbing, depositing, tree growth, ice walls, replanting and the ending (`Effects.cs`). Animation never changes the rules' state. Each agent works in its own copy of the project; the main session merges.
- Lamp posts, gnomes and footprints are decoration. They never block the ball or the player: big balls knock lamps over and flatten gnomes, who get up again.
- Materials (lit, emissive, transparent, outline) are saved assets referenced by the bootstrap component and cloned at runtime. No `Shader.Find`, so the build does not strip them.
- The project is a Git repository with a Unity `.gitignore`.
- Walking, pushing, collision, absorbing, melting and depositing are circle rules in `Game.Core`, stepped with a fixed time step. No Rigidbody physics. The game and the tests run the same code; `Game.Unity` only displays the result and feeds input.
- Sound effects are recorded CC0 sounds. The music and a few extra sounds are synthesised in code.
- `Game.Core` assembly: world step, layout, economy, upgrades, ornaments, replant, offline progress and save data as plain C# with no scene dependencies. `Game.Unity` assembly: world view, camera, input, UI, audio, satirical text. Tuning constants live in one file in `Game.Core`.
- Save: versioned JSON in `Application.persistentDataPath`, written to a temp file then swapped in, keeping one backup. Autosave every 30 s, on deposit, on purchase and on quit. An unreadable save falls back to the backup; if both fail, the files are kept (renamed) and the player is told. Values are range-checked on load. Offline gain is computed from the timestamp of the save that was loaded, and the game saves right after applying it, so it is never credited twice.
- Saves from before the stamina upgrade load with that upgrade at level 0 and the player beside the ball.
- Numbers are `double`, shown with suffixes.

Non-goals: other platforms, controller support, localisation, multiplayer, cloud save, achievements.

## Milestones
0. First third-person version: done, replaced by the milestones below.
1. Project setup, `Game.Core`, its tests and the pacing simulation.
2. Ball, camera, props, absorb, melt, deposit, tree growth (playable loop). First Windows build, checked by eye for missing materials.
3. Upgrades, ornaments, gnomes, gates, replant, save and offline progress.
4. Menus, settings, hints, ending, audio, visual polish.
5. Windows build and manual playtest.

## Risks
- Pacing: the simulation models a player, not a real one. Constants need a manual playtest.
- Performance with many props: pool props and share materials; target 60 fps at 1080p.

## Verification
From the project folder, with the installed editor. Unity is started with `Start-Process -Wait -PassThru` and its `.ExitCode` is checked. `test-results.xml` and `Build/` are deleted first.

1. `Unity.exe -batchmode -projectPath . -runTests -testPlatform EditMode -testResults test-results.xml -logFile test.log`
   Expected: exit code 0, no failed tests, and a non-zero test count. Tests cover absorb and melt rules, walking and its blockers, taking hold and letting go, letting go beside walls, props and the basin, no respawn on top of the player, charging and stamina, loading an old save, costs, ornaments, replant, offline cap and negative time, offline gain not credited twice, no win from offline Water, offline credit after a win, starting-size upgrade bought mid-roll, avenue clearance for every prop, shuttle cost, save round trip (pending choices included), corrupt save fallback, no gain from an unchanged ball, re-arming the basin, full replant reset, several milestones in one deposit.
2. Pacing test (inside step 1): a greedy bot steers the ball through the real `Game.Core` world step at 80% of full speed, with and without charging, and wins in 2-4 simulated hours, with no wait longer than 5 minutes for the next purchase or milestone. These runs go through every ring with melt, respawn and milestones. A second test checks the fixed limits: each ring's growth cap allows its own largest tier and the next ring's smallest one. A third adds a long break in every run and shows that no single break wins or replaces a whole replant cycle.
3. `Unity.exe -batchmode -quit -projectPath . -executeMethod BuildScript.BuildWindows -logFile build.log`
   `BuildWindows` exits with code 1 unless the build report says `Succeeded`. Expected: exit code 0 and `Build/Snowstar.exe` exists.
4. Manual: run the build, do one full loop (walk, push, deposit, buy, replant with a debug time scale in development builds), quit and reopen to confirm the save and offline gain. Using a debug state loader, play a trip in every ring and compare the Cheer earned per minute with the bot's. Differences above 30% mean retuning the bot and rerunning step 1.
