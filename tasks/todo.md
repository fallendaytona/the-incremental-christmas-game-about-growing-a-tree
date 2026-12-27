# Snowstar, second change list: tasks

Details and reasons: `tasks/plan.md`.


## Phase 1: Foundation


- [x] Task 1: Freeze the groundwork and set up the agents (S, no dependencies)
  - [ ] The groundwork is committed locally; four project copies build from it
  - [ ] Each agent has a brief: files it owns, hooks to fill, how to film and check
  - Verify: 73 tests and 35 play-through checks pass in the main project; each copy builds with 0 errors

## Phase 2: Four areas in parallel


- [ ] Task 2: A tree that is beautiful from below (S; needs 1; Tree agent)
  - [ ] The flat dark disc under the branches is gone: inside are boughs, twigs, thinner needles, warm light and a proper trunk with bark, roots and snow
  - [ ] Looks right from the player's eye at 7, 40, 320 and 1000 m; far away it costs no more than before
  - Verify: `film.sh effects tree`, plus a new scene looking straight up at each height

- [ ] Task 3: Gnomes swear, and call each other by name (M; needs 1; Folk agent)
  - [ ] Every gnome has a fixed name and its own pitch, clearly different from its neighbours
  - [ ] At least 60 new lines for: kicked, bumped into, run over, at work, idle, cheering, fire out. They use the names of gnomes that are really there; about one line in four swears
  - [ ] The babble contains the names; loudness matches the existing voices
  - Verify: test that every line fits the bubble and leaves no placeholder; films `talk`, `skittle`; loudness measured with ffmpeg. How it sounds is for you to judge

- [ ] Task 4: Gnome clothes, hats and beards (M; needs 3; Folk agent)
  - [ ] All 6 clothes, 6 hats and 5 beards from the wardrobe can be told apart at a glance and move with the body
  - [ ] Changing them dresses the whole crew at once, without a stumble
  - Verify: new film scene with every choice in a line-up; build

- [ ] Task 5: Gnome voices, behaviours and the model in the wardrobe (M; needs 4; Folk agent)
  - [ ] 4 voices and 5 behaviours (Professional, Dancers, Clumsy, Dramatic, Ninjas) change what the crew does while working and idling
  - [ ] In the wardrobe one gnome stands in front of the camera, shows the choice and says something
  - Verify: a film per behaviour; screenshot of the wardrobe

- [ ] Task 6: New equipment looks, first half, with the showcase stage (M; needs 1; Gear agent)
  - [ ] Boots, gloves, thermos, calculator, grabber, boxed snowball, espresso and sticky snow have one look per 5 levels, each clearly more advanced and sillier than the last; boots, gloves and grabber are also worn in play
  - [ ] A first-person showcase for each: brought up, turned, tried out, one joke per tier
  - Verify: new film scene `showcase` for each upgrade and tier; no hand passes through the item or the camera

- [ ] Task 7: Equipment looks, second half, and icons (M; needs 6; Gear agent)
  - [ ] The same for extinguisher, steering wheel (also in the machine), loyalty card, cash box, alarm clock, stamp and clipboard
  - [ ] The icons on the order sheet show the current look
  - Verify: films as in task 6; screenshot of the sheet at levels 0, 5 and maximum

- [ ] Task 8: Mittens, sleeves, and body language for the new moves (M; needs 7; Gear agent)
  - [ ] 8 mittens and 6 sleeves can be told apart in play, also with every tier of the gloves; the wardrobe shows both hands held up
  - [ ] Jump, landing, crouch and kick get their own arm and leg movement with weight; nothing shakes when camera motion is off
  - Verify: line-up film of all choices; films of jump, crouch and kick

- [ ] Task 9: Gnome scenes for levels 5 and 10 (M; needs 1; Scenes agent)
  - [ ] Level 5 "Team building": a trust fall that nobody catches. Level 10 "Promotion": one gets a golden helmet, the others stop cooperating
  - [ ] Both can be skipped at any moment and leave nothing behind
  - Verify: a film per scene; skip test at three moments each

- [ ] Task 10: Gnome scenes for levels 15 and 20 (M; needs 9; Scenes agent)
  - [ ] Level 15 "Strike": picket line with signs, settled with soup. Level 20 "Human resources": the whole crew stacks up to reach the star and collapses
  - Verify: as in task 9

- [ ] Task 11: The finale (M; needs 10; Scenes agent)
  - [ ] After the star is reached: the crew gathers under the lit tree, the boss throws the clipboard into the fire, the smallest gnome gives you a badly knitted mitten and swears while trying to be nice, everybody looks up at the star, group photo, everybody falls over
  - [ ] It works with any tree and gnome clothes, and leads into the ending memo; playing on afterwards works
  - Verify: film of the whole scene; play-through check of the ending

## Checkpoint after phase 2

  - [ ] Every agent's films looked at by me; weak animations go back once
  - [ ] You get one video per cutscene, each as its own file (see task 11b), and a contact sheet of the wardrobe

- [ ] Task 11b: A video of every cutscene (S; needs 7, 8 and 11; me)
  - [ ] One MP4 each, 1080p, 30 frames per second, with the game's sound: arrival, level 5, 10, 15, 20, finale, and one per equipment showcase (about 40 short ones), sorted into `Videos/Gnomes` and `Videos/Equipment`
  - [ ] Extra: one video with all showcases back to back, for quick watching
  - [ ] The folder is not published (added to `.gitignore`)
  - [ ] After the merge, videos of scenes that changed are rendered again

## Phase 3: Together


- [ ] Task 12: Merge (M; needs 2 to 11; me)
  - [ ] All parts are in the main project, one area at a time, each building and passing the tests before the next
  - [ ] Play-through extended: every wardrobe page changes the picture, a showcase plays after level 5, every gnome scene starts and can be skipped, the finale ends in the memo

- [ ] Task 13: Speed (S; needs 12; me)
  - [ ] At least 180 frames per second in all five areas at 1080p on this computer (now 144 to 219); start of the game under 10 seconds
  - [ ] The tests finish in under a minute and a half again, without testing less
  - Verify: `tour.sh rings`, start check of the release build

## Checkpoint after phase 3

  - [ ] Tests, play-through and reopening checks pass; pacing still 2 to 4 hours
  - [ ] Development build ready for you to try

## Phase 4: Finish


- [ ] Task 14: Review (S; needs 13)
  - [ ] A fresh reviewer reads all changes; real defects are fixed and the checks repeated

- [ ] Task 15: Release (S; needs 14)
  - [ ] `PLAN.md`, `CREDITS.md` and `PLAN-REVIEW-LOG.md` match the game; release build starts, closes and leaves your save alone
  - [ ] Committed and pushed to GitHub
