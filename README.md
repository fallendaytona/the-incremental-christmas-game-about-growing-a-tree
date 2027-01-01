# The Incremental Christmas Game About Growing A Tree

<p align="center"><img src="docs/logo.png" alt="The Incremental Christmas Game About Growing A Tree" width="480"></p>

**A heartwarming tale of quarterly growth.**

The Incremental Christmas Game About Growing A Tree is a first-person incremental game about a snowball, a tree and a company that treats both as a target. Roll snow through a Christmas village at night, sell it to the tree, and spend the money on equipment that makes the next ball bigger. The tree starts as a twig. The North Star is 1000 metres up.

![Gameplay](docs/gameplay.gif)

[Watch it with sound](docs/gameplay.mp4)

## Install (Windows)

1. Download [ChristmasTree-Setup.exe](https://github.com/fallendaytona/the-incremental-christmas-game-about-growing-a-tree/releases/latest/download/ChristmasTree-Setup.exe).
2. Run it and follow the steps. No administrator rights are needed.
3. Start the game from the Start menu.

To update, close the game, download the installer again and run it. It installs over the old version and keeps your saves.

The installer is not code-signed, so Windows may show "Windows protected your PC". Choose **More info**, then **Run anyway**. To uninstall, use **Settings > Apps > Installed apps**. Your saves stay.

Without an installer: download [ChristmasTree-Windows.zip](https://github.com/fallendaytona/the-incremental-christmas-game-about-growing-a-tree/releases/latest/download/ChristmasTree-Windows.zip), extract it and start `ChristmasTree.exe`. To remove it, delete the folder.

## What you do

- **Roll.** The ball grows on snow and swallows everything it is big enough for, from pine cones to churches.
- **Sell.** Push it into the basin under the tree. The tree grows, and you get Jollars.
- **Spend.** Seventeen upgrades. Every fifth level changes how your equipment looks, with a short scene to show it off.
- **Hire gnomes.** They earn money while you are away, and they have opinions about it. You can kick them. They have opinions about that too.
- **Open the village.** At certain heights the next ice wall comes down. Every new area allows bigger balls.
- **Replant.** Fell a good tree, get Seeds, and earn more for ever. You will do this about four times.

It takes about 2 to 4 hours to reach the star.

| | |
|---|---|
| ![Pushing a small ball between presents](docs/rolling.jpg) | ![Gnomes on strike](docs/strike.jpg) |
| ![The view from the pushing machine](docs/machine.jpg) | ![A big ball between the houses](docs/village.jpg) |
| ![Looking up at the tree](docs/tree.jpg) | ![A thermos flask with a small reactor](docs/thermos.jpg) |
| ![The order sheet](docs/orders.jpg) | ![The wardrobe](docs/wardrobe.jpg) |

The gnomes swear, sometimes without holding back. Everything else is suitable for the office.

## Controls

| Key | |
|---|---|
| W A S D, mouse | Walk and look; with the ball: push and steer |
| Right mouse button | Hold to take the ball, or to roll a new one from any snow |
| Left mouse button | Kick |
| Shift | Run; with the ball: charge |
| Space, Ctrl | Jump, crouch |
| Tab | Order equipment |
| R | Company shuttle: brings you and the ball back to the tree |
| Esc | Break: settings, wardrobe, save |

There are three save slots. The game saves by itself.

## Build it

To build it yourself you need Windows and [Unity 6000.7.1f1](https://unity.com/releases/editor/archive) with Windows build support.

1. Clone this repository and open the folder in Unity Hub.
2. In Unity, choose **ChristmasTree > Build for Windows**.
3. Start `Build/ChristmasTree.exe`.

In a development build, F1 opens a menu with cheats and F2 lets you fly.

## How it is made

- `Assets/Core` holds every rule as plain C#, without Unity. The game, the tests and a bot that plays the whole game to check its pace all use the same code.
- `Assets/Game` shows it. There is one scene with one component; the village, the gnomes, the hands and the machine are modelled and animated in code.
- `Assets/Tests` has the rule tests, the bot, long random play and damaged saves.
- `Tools` makes the music and the voices. `Tools/check` plays the game by itself, measures it and films it.

[PLAN.md](PLAN.md) describes the whole design.

## Credits

Textures from Poly Haven, sounds from OpenGameArt (both CC0) and the font Barlow Condensed (OFL). Details are in [CREDITS.md](CREDITS.md).

Merrily Incorporated does not exist. All joy reserved.

## License

All rights reserved: you may play the game and read the code. See [LICENSE](LICENSE). Third-party assets keep their own licenses.
