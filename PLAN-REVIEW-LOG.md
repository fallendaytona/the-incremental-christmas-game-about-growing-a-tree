# Plan review log

- Host and builder: Claude Code (Claude). Reviewer and inspector: fresh Claude sessions (Codex and Gemini not installed, so blind spots are shared).
- Models: CLI defaults.
- Scope: The Incremental Christmas Game About Growing A Tree, PLAN.md. Research: none.
- Authorization: planning and review only. Building needs the user's sign-off.
- Limits: 5 review rounds, 2 fix rounds, 2 inspection rounds.

## Round 1: REVISE (observed model claude-sonnet-5-6)

Result: ~/.council/runs/claudex-rejsj_6d/result.json

```json
{
  "verdict": "REVISE",
  "summary": "The scope covers what the user confirmed, but the plan has one economy exploit: the ball resets inside the basin and still has a positive deposit value. It also leaves offline progress, replant reset state, large-ball movement and several transitions underspecified. The pacing test as described cannot show that the real village can be finished, and two of the Windows verification and build assumptions are unsafe.",
  "findings": [
    {
      "id": "F1",
      "severity": "high",
      "path": "PLAN.md (Core loop 3-4)",
      "evidence": "`gain = d^3 * yield * seedMultiplier`, and after a deposit the ball resets to the starting size, which is above zero. The ball is still inside the basin. If the deposit is an overlap check, it fires every frame: a player parked there gets unlimited Snow and Water, and each frame also triggers an autosave. Even with an enter-only trigger, rocking in and out pays d0^3 each time, and the starting size upgrade increases that payout.",
      "fix": "Set gain to (d^3 - d0^3) * yield * seedMultiplier, with no deposit when the result is about 0. Require the ball to leave the basin before it can deposit again. Add EditMode tests for both."
    },
    {
      "id": "F2",
      "severity": "medium",
      "path": "PLAN.md (Progression: snow gnomes; Verification 2)",
      "evidence": "The whole game is meant to take 2-4 hours, but offline credit is `rate x elapsed time`, capped at 8 hours. That is 2-4 times the full game length at the current gnome rate. One overnight break could buy every upgrade, cross all milestones or reach the star. The pacing simulation models only active play, so it cannot detect this. The plan also does not say whether offline Water can trigger a win.",
      "fix": "Bound offline gain against the game length, for example with a much shorter cap or a reduced offline efficiency. Simulate a session with a long break, and assert that one break cannot skip a replant cycle or win. Define what happens when offline Water crosses milestones or the star height."
    },
    {
      "id": "F3",
      "severity": "medium",
      "path": "PLAN.md (Progression: replant, milestones; Technical approach: save)",
      "evidence": "Replant resets only Water, Snow, upgrades and ornaments. The carried ball is not listed, so a player can grow a huge ball, replant from the menu, then deposit old-run mass into the new run. It is also unstated whether gates close again, whether props respawn, and where the ball goes (it could be left inside a closed ring). One large or offline deposit can cross several milestones at once, and no ornament queue is defined. Quitting while the 1-of-3 choice is open can lose it, because the pending choice is not listed as saved.",
      "fix": "Specify the replant reset in full: ball size and position, gates, props and gnomes. Persist claimed milestones, pending ornament choices with their offered options, and the won flag so the ending does not replay. Queue multiple choices. Cover these in EditMode tests."
    },
    {
      "id": "F4",
      "severity": "medium",
      "path": "PLAN.md (Core loop 2, 4; Technical approach: ball movement)",
      "evidence": "The ball grows about 100x inside one village, and props larger than 0.7d block it. A ball that grows while beside a wall or blocker ends up overlapping it, with no depenetration rule. A ball wider than a street or gate opening cannot pass. If the tree or basin surroundings are too tight, a large ball cannot deposit. The only way out would be waiting to melt.",
      "fix": "Define layout rules: gate and path widths and basin radius measured against the maximum diameter reachable in each ring. Define the push-out behaviour when growth causes overlap. Add an unstuck or return-to-tree action."
    },
    {
      "id": "F5",
      "severity": "medium",
      "path": "PLAN.md (Verification 2; Milestone 1)",
      "evidence": "The simulation uses a fixed assumption for snow gathered per trip per tier. That bypasses the things that decide whether the game can be finished: the absorb ladder, melt proportional to volume (which caps size where intake equals loss), prop counts and respawn delay in each ring, and ring gating. The test could pass while the real village cannot supply a ball big enough for the next tier or the next gate height. The manual step does only one loop.",
      "fix": "Put the layout data (prop tier, count and position per ring) in Game.Core. Derive trip yield from the absorb, melt and respawn rules, or add a reachability test: for every ring, the accessible props minus melt can reach each required tier and milestone. In the manual step, measure trips at several tiers, using a debug state loader."
    },
    {
      "id": "F6",
      "severity": "medium",
      "path": "PLAN.md (Technical approach: scene, URP)",
      "evidence": "The village is generated entirely in code with one bootstrap component. In URP builds, shaders and variants that no asset or scene references are stripped. A material created through `Shader.Find` can then work in the Editor but render magenta or be null in ChristmasTree.exe, and the same applies to the outline shader.",
      "fix": "Keep serialized material assets (lit, outline, any emissive or transparent variants) referenced by the bootstrap component or placed in Resources, and clone them at runtime. Check the built player visually early, in milestone 2."
    },
    {
      "id": "F7",
      "severity": "medium",
      "path": "PLAN.md (Verification 1 and 3)",
      "evidence": "On Windows, PowerShell does not wait for a GUI-subsystem program such as Unity.exe when it is run directly, so the expected exit code is not reliably captured. A failed BuildPipeline build returns a BuildReport and does not throw, so with `-quit` it can exit 0. An old Build/ChristmasTree.exe would then satisfy the existence check.",
      "fix": "Run both commands with `Start-Process -Wait -PassThru` and check `.ExitCode`. Have BuildWindows call `EditorApplication.Exit(1)` unless the report result is Succeeded. Delete Build/ and test-results.xml before running, and check that the results file reports a non-zero test count."
    },
    {
      "id": "F8",
      "severity": "low",
      "path": "PLAN.md (Progression: offline; Full-game surface)",
      "evidence": "The plan does not say whether melt, gnomes and respawn stop in the pause menu, ornament choice or confirmation dialog. It also does not cover a minimised or unfocused window. With Unity's run-in-background off, gnomes freeze there and no offline credit is given, because offline progress applies only on load. Falling back to the backup save also restores an older timestamp, and it is not stated how offline time is computed from it.",
      "fix": "Define which systems run while paused or in dialogs. Either enable run in background or credit the gap when focus returns. Save immediately after applying offline gain, and add a test that it is not credited twice."
    }
  ],
  "coverage": [
    "Read PLAN.md in full.",
    "Read PLAN-REVIEW-LOG.md.",
    "Listed the project folder: only those two files exist, so there are no callers or writers of shared state to trace.",
    "Checked the plan against its own 'Confirmed by the user' list, and checked the economy, replant, offline, save, movement and verification steps for edge cases."
  ],
  "limitations": [
    "There is no code or Unity project, so findings are about the design as written.",
    "Nothing was run: no tests, build or pacing simulation.",
    "The Unity and PowerShell behaviour in F6 and F7 comes from general knowledge, not from documentation or an installed editor.",
    "The supplied plan SHA256 was not verified.",
    "The original user conversation was not available, so spec fidelity was judged only from the plan's confirmed list."
  ]
}
```

### Dispositions

Round 1 dispositions (all accepted, PLAN.md revised):
- F1: gain subtracts d0^3, zero gain is no deposit, ball must leave basin to re-arm; tests added.
- F2: offline is 25% of gnome rate for at most 2 h; offline Water stops below the star; long-break test added.
- F3: full replant reset listed; claimed milestones, queued choices and won flag saved; tests added.
- F4: layout width rules, max diameter per ring, push-out rule, return-to-tree key.
- F5: layout data moved to Game.Core; trips derived from the real rules; reachability test; per-ring measurement in the manual step.
- F6: saved material assets, no Shader.Find; early build check in milestone 2.
- F7: Start-Process -Wait -PassThru, BuildReport check, stale outputs deleted, non-zero test count.
- F8: dialogs pause everything, run in background on, offline from loaded save's timestamp, save right after credit.
Also: Unity 6000.7.1f1 is now installed, so that risk was removed.

## Round 2: REVISE (observed model claude-sonnet-5-6)

Result: ~/.council/runs/claudex-dg0gkqen/result.json

```json
{
  "verdict": "REVISE",
  "summary": "The round 1 findings are addressed in the revised plan. The new deposit formula and ring rules leave two material gaps: a starting size purchase can make the deposit gain negative, and the per-ring size cap does not say what happens to a large ball carried back to the tree. There is also one minor edge case in the offline star clamp.",
  "findings": [
    {
      "id": "R2-1",
      "severity": "medium",
      "path": "PLAN.md (Core loop 3-4; Progression: snow upgrades)",
      "evidence": "`gain = (d^3 - d0^3) * yield * seedMultiplier` uses the current starting diameter. Buying the starting size upgrade while the ball is smaller than the new d0 makes the gain negative. The plan only says a gain of about zero is not a deposit, so entering the basin could subtract Snow and Water and shrink the tree, against Core loop 5. A ball somewhat above the new d0 also silently loses part of the value of what it had collected. The melt rule does not say whether the ball grows when d0 rises.",
      "fix": "On any change to d0, grow the carried ball by volume (d^3 increases by new d0^3 minus old d0^3), so the collected amount is preserved. Also clamp gain at 0 or above. Add an EditMode test that buys the upgrade mid-roll."
    },
    {
      "id": "R2-2",
      "severity": "medium",
      "path": "PLAN.md (Core loop: Layout rules)",
      "evidence": "`Game.Core` enforces a maximum diameter per ring, but the plan does not say what the cap applies to. A ball grown in an outer ring has to come back to the central tree. If the cap follows the ring the ball is in, rolling inward shrinks it and destroys the deposit. If the cap only limits growth, inner streets need only fit the rings they connect, so an outer-ring ball can exceed them and get blocked on the way. Only the basin and 'its approach' are sized for the largest ball.",
      "fix": "State that the cap limits growth only and never shrinks a ball, using the largest unlocked ring or the ring where absorption happens. Require every route from each ring to the basin to be at least 1.5x that ring's cap, and check this from the layout data in a test."
    },
    {
      "id": "R2-3",
      "severity": "low",
      "path": "PLAN.md (Progression: snow gnomes, Win)",
      "evidence": "'Offline Water ... stops just below the star' does not exempt a player who has already won and kept playing. Implemented as a plain clamp, the next offline credit would lower their Water and shrink the tree. It is also unclear whether 'only a deposit can win' covers gnome Water earned during play. If it does, gnomes can push the height past the star with no ending.",
      "fix": "Apply the clamp only when the won flag is false, and never reduce existing Water. State that any Water gain during live play that reaches the star triggers the win, or clamp live gnome Water the same way. Add a test for offline credit after winning."
    }
  ],
  "coverage": [
    "Read the revised PLAN.md in full and compared it with the supplied plan text.",
    "Listed the project folder: only PLAN.md and PLAN-REVIEW-LOG.md exist, so there is no code to trace.",
    "Checked the F1-F8 dispositions against the revised text; none are reopened. R2-1 to R2-3 are gaps in or next to the new wording.",
    "Rechecked deposit, upgrade, ring cap, offline, win, replant and verification edge cases."
  ],
  "limitations": [
    "There is no code or Unity project, so this is a design review only.",
    "No tests, build or simulation were run.",
    "The plan SHA256 and the claim that Unity 6000.7.1f1 is installed were not verified.",
    "PLAN-REVIEW-LOG.md was not re-read this round.",
    "The original user conversation was not available beyond the plan's confirmed list."
  ]
}
```

### Dispositions

Round 2 dispositions (all accepted, PLAN.md revised):
- R2-1: carried ball gains the d0^3 difference, gain clamped at 0, test added.
- R2-2: cap limits growth only, applies to the ring where growth happens; whole route to the basin sized to 1.5x the ring's cap; test added.
- R2-3: offline clamp only before the first win and never lowers Water; any live gain reaching the star wins; test added.

## Round 3: APPROVED (observed model claude-sonnet-5-6)

Result: ~/.council/runs/claudex-0eu3bpf9/result.json
Plan SHA-256: 988295a124e452643acfc5dfde999647fda8a68505418e950db50816ba48b166

```json
{
  "verdict": "APPROVED",
  "summary": "R2-1, R2-2 and R2-3 are resolved in this revision, and I found no new material defect in the changed wording. The plan is sound enough to build from. Pacing, feel and Unity behaviour still have to be proven by the planned tests, build and playtest.",
  "findings": [],
  "coverage": [
    "Reviewed the revised plan text supplied in this request.",
    "R2-1: the carried ball keeps its collected volume when d0 changes, gain cannot be negative, and a mid-roll upgrade test is listed.",
    "R2-2: the cap limits growth only and never shrinks a ball, the whole route to the basin is sized to the ring's cap, and a route width test is listed.",
    "R2-3: the offline clamp applies only before the first win and never lowers Water, live gains that reach the star win, and a post-win offline test is listed.",
    "Checked the changed wording against deposit, replant, offline, win and movement rules for new conflicts."
  ],
  "limitations": [
    "There is no code or Unity project, so this approves the design only.",
    "No tests, build or simulation were run.",
    "I did not re-read the files on disk this round, so I did not confirm that PLAN.md matches the supplied text or its SHA256.",
    "The installed Unity version was not verified."
  ]
}
```

## After round 3: plan changed

Changes after the round 3 approval, requested by the user or simplifying the build:
- User: currency renamed to Cheer; satire of corporate Christmas added.
- Host: rings are concentric with full-circle ice walls that vanish, so there are no gate openings; avenue clearance rule replaces street widths; shuttle costs 30% of collected snow so it does not skip the return trip.
- Host: movement and collision moved into Game.Core, so the pacing bot plays the real world step instead of an approximation.
- Host: outline plus required-size tags replace outline plus icon.

## Round 4: APPROVED (fresh session)

Result: ~/.council/runs/claudex-x23v2g03/result.json

Low findings, handled in the build without changing the plan:
- R4-1: the HUD also shows the current ball size, in the same unit as the tags.
- R4-2: every prop's collision radius is `s / 2`; braziers do not block.
- R4-3: satire appears in upgrade and ornament descriptions, milestone memos, hints, the offline report, the replant dialog, the title and the ending.

## After round 4: the user changed the direction

The user saw the first build and changed the direction:
- First person with free walking. A prompt at the snowball allows holding the left mouse button to push it with WASD.
- More realistic graphics and more detailed models. Mood and graphic style inspired by the CRACK screenshots, without copying content.
- Free sounds, textures and a font, each approved with source and size.
- A polished, smooth, simple interface.
- A pushing machine once the ball is taller than the player.
- Go all in on animation, built by separate agents.
Existing state: Game.Core, 30 passing tests and the third-person view are built.

## Round 5: REVISE (fresh Claude session)

- R5-1 high, player placed inside walls, trunk or props while pushing: fixed. The rules pick the nearest free spot around the ball; the ball keeps 0.9 m to closed walls; test `PushingPlayerIsNeverInsideAnything`.
- R5-2 medium, props return on the player and taking hold while facing away: fixed. Respawn waits for the player; taking hold requires facing the ball; test added.
- R5-3 medium, charging not covered by pacing: fixed. The bot can charge; two charging runs added.
- R5-4 medium, ring test does not simulate melt: plan wording corrected. The full bot runs cover every ring through the real step; the static test only checks limits.
- R5-5 low, charge pulses while Shift is held: fixed. Shift must be released after exhaustion.
- R5-6 low, machine flickers around 1.7 m: fixed in the plan with a lower fold limit of 1.5 m.
- R5-7 low, pointer lock and fresh press: added to the plan.

## Round 6: REVISE (fresh Claude session)

All three findings are about code that did not yet follow the plan, so the plan text stays as it is.

- R6-1 medium, ball wedged between two blockers: fixed. The ball takes the nearest free spot, or the last free one; undone movement collects no snow; test `BallThatGrowsBetweenTwoBlockersComesFree`.
- R6-2 low, last wait before the win not measured: fixed in the bot.
- R6-3 low, unchecked save fields: clamped on load; test extended.

The user had already asked for the build to start. The final inspection checks the plan and the code together.

## After round 6: the user played a build and sent a list of changes

They are listed in the plan under "Confirmed by the user". The rules changed the most: push only, balls made by hand and used up by selling, growth by rolling, patrolling fires that can be doused, props that can be kicked and shoved, eight more upgrades. No new plan review was run, because the user asked for the changes directly; the final inspection covers them.

## Code review of the merged build (27 December 2026)

A reviewer agent of the same family (Claude) read all rules and nearly all views. No high finding, 5 medium, 8 low. Fixed: a save held by another program stopped the game from starting; two running copies could overwrite each other; covered buttons still worked by keyboard; cheats leaked past the title screen; fire carts turned too slowly above 60 fps; heat warning without a ball; shuttle key cancelling the sale; camera left behind after replanting from the machine; hats and a gnome left over; text rebuilt every frame; unused code. Left as it is: similar mesh code in five places and two small solvers for tumbling bodies, because they do no harm.

## Final inspection, round 1: REVISE (fresh Claude session)

Codex and Gemini are not installed, so the inspector is of the same family as the builder. All seven findings were accepted and fixed:
- F1 medium, cottages reported as fires: `Game.InWarmth` with a text of its own; test `CottageWarmsWithoutBeingCalledAFire`.
- F2 medium, shuttle could leave the ball behind the player: the view turns to the ball; checked in the play-through.
- F3 low, memos ran out behind other screens: they wait now.
- F4 low, backup notice repeated at every start: the backup is written back at once; test extended.
- T1 to T3 low, three checks that proved too little: rewritten.

## Final inspection, round 2: REVISE (fresh Claude session)

It confirmed the fixes of round 1 and found four more points. All were accepted and fixed; no third round was run, so these fixes and the settings below are checked by the tests and play-through only.
- F1 medium, the long break was only tested early in a run: tested at 10, 20, 30 and 40 minutes now, and it holds.
- F2 low, a failed save could go unnoticed in the pause menu: the menu says it, and the warning comes again after the title.
- F3 low, a ball beside a warm cottage no longer looked wet: it does again.
- F4 low, a hiring crate could be reused while its walls were still flying: fixed.

Not done from the plan's verification: comparing the Cheer per minute of a real player with the bot's in every ring. That needs a person to play.

After the inspection the user asked for the settings that had been set aside: four pages with reset buttons, new options, and a larger or smaller interface.

## Second change list: code review (27 December 2026)

Four agents built the parts, a fifth of the same family (Claude) read all changes. One high, three medium, six low findings, all accepted and fixed:
- High: Escape closed the order sheet and skipped the scene that started with it, for good.
- Medium: scenes got stuck behind the replant dialog; kicking a gnome or a sign played the kick into the air; a scene counted as seen before it had played.
- Low: quitting during the ending lost the finale (`EndingSeen`, save version 5); gnomes fled from a parked ball while the rules stood still; a shooting star depended on the frame rate; small leaks of meshes and textures; unused code; missing checks for the two worst cases.

Not checked by anybody but the automatic checks: these fixes. Nobody but the user can judge how voices, music and pace feel.
