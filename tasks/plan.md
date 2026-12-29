# Implementation Plan: The Incremental Christmas Game About Growing A Tree, second change list

Source spec: `PLAN.md` plus your list of 17 changes. After approval this plan is saved as `tasks/plan.md`, the checklist as `tasks/todo.md`.

## Context

You played the game to the end and sent 17 changes. The rules, controls and menus for them are built and tested, but not committed: jump, crouch, kick, solid gnomes and signs, size limit, denser village, Jollars, percentage, clear Seeds, "Light the fires", wardrobe menu, queue for scenes. What is missing is everything you *see and hear*: the menu entries of the wardrobe change nothing yet, levels bring no new look, only the old arrival scene exists, gnomes do not swear, and the tree still looks cursed from below.

## Architecture decisions

- **Four agents, one per area, in parallel.** Each works in its own full copy of the project and owns its files, so nobody overwrites anybody. I own the shared files (`App.cs`, `Hud.cs`, `Words.cs`, `Assets/Core/*`, UI) and merge.
- **The connections are already in the code**, as empty hooks to fill in: `Gnomes.StartScene(number)`, `Gnomes.Dress()`, `Gnomes.Model(on)`, `Player.StartShowcase(upgrade, tier)`, `Player.EndShowcase()`, `Player.Dress()`, `Player.Model(on)`. Views only read `Game`; they never change its state.
- **Every showing plays once per career** (`GameState.TierSeen`), also after replanting. Otherwise about 40 equipment scenes would repeat in every one of the 4 replants. The debug menu replays them. All can be skipped with Space.
- **Scenes wait until the order sheet is closed**, then play one after the other, 3 to 4 seconds each. Gnome scenes last 10 to 15 seconds, the finale about 30.
- **Swearing is a mix of mild and uncensored, in the speech bubbles.** No slurs, nothing sexual. The voices stay synthesised babble in which the names can be made out. Inspired by the mood of Deep Rock Galactic; no line is copied.
- **Reuse:** `MeshBuilder`/`Paint` for models, `Kit.Spring` and easing, `Rigid` and `Body` for tumbling, `GnomeArrival` as the pattern for scenes, `HandProps` keyframes for hands, `Tools/voices.py`, `Tools/check/film.sh` to look at the result.

## Dependency graph

```
Groundwork (done) ── Task 1: work copies and brief
   ├── Tree agent:   2
   ├── Folk agent:   3 → 4 → 5
   ├── Gear agent:   6 → 7 → 8
   └── Scenes agent: 9 → 10 → 11
              all ── 11b videos for you ── 12 merge ── 13 speed ── 14 review ── 15 release
```

## Tasks

### Phase 1: Foundation

**Task 1: Freeze the groundwork and set up the agents** (S, no dependencies)
- [ ] The groundwork is committed locally; four project copies build from it
- [ ] Each agent has a brief: files it owns, hooks to fill, how to film and check
- Verify: 73 tests and 35 play-through checks pass in the main project; each copy builds with 0 errors
- Files: `.git`, scratch copies only

### Phase 2: Four areas in parallel

**Task 2: A tree that is beautiful from below** (S; needs 1; Tree agent)
- [ ] The flat dark disc under the branches is gone: inside are boughs, twigs, thinner needles, warm light and a proper trunk with bark, roots and snow
- [ ] Looks right from the player's eye at 7, 40, 320 and 1000 m; far away it costs no more than before
- Verify: `film.sh effects tree`, plus a new scene looking straight up at each height
- Files: `TreeView.cs`, `DemoEffects.cs`. Cause already found: the closed bottom of the "dark heart" in `TreeView.Boughs`

**Task 3: Gnomes swear, and call each other by name** (M; needs 1; Folk agent)
- [ ] Every gnome has a fixed name and its own pitch, clearly different from its neighbours
- [ ] At least 60 new lines for: kicked, bumped into, run over, at work, idle, cheering, fire out. They use the names of gnomes that are really there; about one line in four swears
- [ ] The babble contains the names; loudness matches the existing voices
- Verify: test that every line fits the bubble and leaves no placeholder; films `talk`, `skittle`; loudness measured with ffmpeg. How it sounds is for you to judge
- Files: new `GnomeLines.cs`, `Gnomes.cs`, `GnomeJobs.cs`, `Tools/voices.py`

**Task 4: Gnome clothes, hats and beards** (M; needs 3; Folk agent)
- [ ] All 6 clothes, 6 hats and 5 beards from the wardrobe can be told apart at a glance and move with the body
- [ ] Changing them dresses the whole crew at once, without a stumble
- Verify: new film scene with every choice in a line-up; build
- Files: `GnomeBody.cs`, new `GnomeClothes.cs`, `Gnomes.cs`, `DemoGnomes.cs`

**Task 5: Gnome voices, behaviours and the model in the wardrobe** (M; needs 4; Folk agent)
- [ ] 4 voices and 5 behaviours (Professional, Dancers, Clumsy, Dramatic, Ninjas) change what the crew does while working and idling
- [ ] In the wardrobe one gnome stands in front of the camera, shows the choice and says something
- Verify: a film per behaviour; screenshot of the wardrobe
- Files: `GnomeJobs.cs`, `Gnomes.cs`, `DemoGnomes.cs`

**Task 6: New equipment looks, first half, with the showcase stage** (M; needs 1; Gear agent)
- [ ] Boots, gloves, thermos, calculator, grabber, boxed snowball, espresso and sticky snow have one look per 5 levels, each clearly more advanced and sillier than the last; boots, gloves and grabber are also worn in play
- [ ] A first-person showcase for each: brought up, turned, tried out, one joke per tier
- Verify: new film scene `showcase` for each upgrade and tier; no hand passes through the item or the camera
- Files: new `GearModels.cs`, new `Showcase.cs`, `HandProps.cs`, `FirstPerson.cs`, `DemoHands.cs`

**Task 7: Equipment looks, second half, and icons** (M; needs 6; Gear agent)
- [ ] The same for extinguisher, steering wheel (also in the machine), loyalty card, cash box, alarm clock, stamp and clipboard
- [ ] The icons on the order sheet show the current look
- Verify: films as in task 6; screenshot of the sheet at levels 0, 5 and maximum
- Files: `GearModels.cs`, `Showcase.cs`, `Machine.cs`, `Icons.cs`

**Task 8: Mittens, sleeves, and body language for the new moves** (M; needs 7; Gear agent)
- [ ] 8 mittens and 6 sleeves can be told apart in play, also with every tier of the gloves; the wardrobe shows both hands held up
- [ ] Jump, landing, crouch and kick get their own arm and leg movement with weight; nothing shakes when camera motion is off
- Verify: line-up film of all choices; films of jump, crouch and kick
- Files: `Gloves.cs`, `FirstPerson.cs`, `DemoHands.cs`

**Task 9: Gnome scenes for levels 5 and 10** (M; needs 1; Scenes agent)
- [ ] Level 5 "Team building": a trust fall that nobody catches. Level 10 "Promotion": one gets a golden helmet, the others stop cooperating
- [ ] Both can be skipped at any moment and leave nothing behind
- Verify: a film per scene; skip test at three moments each
- Files: `GnomeArrival.cs` split into a base and scenes, new `GnomeScenes.cs`, new `DemoScenes.cs`

**Task 10: Gnome scenes for levels 15 and 20** (M; needs 9; Scenes agent)
- [ ] Level 15 "Strike": picket line with signs, settled with soup. Level 20 "Human resources": the whole crew stacks up to reach the star and collapses
- Verify: as in task 9
- Files: `GnomeScenes.cs`, `DemoScenes.cs`

**Task 11: The finale** (M; needs 10; Scenes agent)
- [ ] After the star is reached: the crew gathers under the lit tree, the boss throws the clipboard into the fire, the smallest gnome gives you a badly knitted mitten and swears while trying to be nice, everybody looks up at the star, group photo, everybody falls over
- [ ] It works with any tree and gnome clothes, and leads into the ending memo; playing on afterwards works
- Verify: film of the whole scene; play-through check of the ending
- Files: new `GnomeFinale.cs`, `DemoScenes.cs`

### Checkpoint after phase 2
- [ ] Every agent's films looked at by me; weak animations go back once
- [ ] You get one video per cutscene, each as its own file (see task 11b), and a contact sheet of the wardrobe

**Task 11b: A video of every cutscene** (S; needs 7, 8 and 11; me)
- [ ] One MP4 each, 1080p, 30 frames per second, with the game's sound: arrival, level 5, 10, 15, 20, finale, and one per equipment showcase (about 40 short ones), sorted into `Videos/Gnomes` and `Videos/Equipment`
- [ ] Extra: one video with all showcases back to back, for quick watching
- [ ] The folder is not published (added to `.gitignore`)
- [ ] After the merge, videos of scenes that changed are rendered again
- How: the demo runner already films at a fixed rate; new is recording the sound with Unity's `AudioRenderer` and joining both with ffmpeg, which is installed. If the sound cannot be recorded, I tell you and deliver them silent
- Files: `DebugTools.cs`, new `Tools/check/video.sh`, `.gitignore`

### Phase 3: Together

**Task 12: Merge** (M; needs 2 to 11; me)
- [ ] All parts are in the main project, one area at a time, each building and passing the tests before the next
- [ ] Play-through extended: every wardrobe page changes the picture, a showcase plays after level 5, every gnome scene starts and can be skipped, the finale ends in the memo
- Files: `App.cs`, `Hud.cs`, `Words.cs`, `DebugTools.cs`, `DebugMenu.cs`

**Task 13: Speed** (S; needs 12; me)
- [ ] At least 180 frames per second in all five areas at 1080p on this computer (now 144 to 219); start of the game under 10 seconds
- [ ] The tests finish in under a minute and a half again, without testing less
- Verify: `tour.sh rings`, start check of the release build
- Files: `WorldView.cs`, `Assets/Core/Game.cs`, tests. First suspect: about 1,660 separate objects, moved and checked every frame

### Checkpoint after phase 3
- [ ] Tests, play-through and reopening checks pass; pacing still 2 to 4 hours
- [ ] Development build ready for you to try

### Phase 4: Finish

**Task 14: Review** (S; needs 13)
- [ ] A fresh reviewer reads all changes; real defects are fixed and the checks repeated

**Task 15: Release** (S; needs 14)
- [ ] `PLAN.md`, `CREDITS.md` and `PLAN-REVIEW-LOG.md` match the game; release build starts, closes and leaves your save alone
- [ ] Committed and pushed to GitHub

## Risks

| Risk | Impact | What I do |
|---|---|---|
| About 40 equipment looks take long and some end up dull | High | One shared stage, one joke per tier, films checked per upgrade; weak ones are redone, not dropped |
| Two agents need the same file | Medium | Fixed owners; wishes for shared files go to me |
| Dense village and more models cost speed | Medium | Task 13 with a fixed target before the review |
| Voices sound bad, and I cannot hear them | Medium | Loudness and pitch are measured; you listen at the checkpoint |
| Old saves | High | Already covered: version 4 converts them, with a test |

## Verification of the whole

`Tools/check`: `tests.sh`, `tour.sh input screens rings`, `reopen.sh`, `film.sh`. Then one full loop by hand in the development build: walk, jump, kick a gnome, sell, buy to level 5, wardrobe, replant, finale through the debug menu.

## What your approval covers

Starting four agents, local commits after each phase, and the final push to your GitHub repository. No downloads are planned.
