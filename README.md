# Blast Bros

Knock five bots off a floating island before they do the same to you. Blast Bros is a first-person Unity arena game with seven cartoon rockets, jump pads, and a locker full of questionable fashion choices.

**First to 10 ring-outs wins.** If the three-minute clock runs out, you need a higher score than every bot. A tie counts as a loss.

## Run the game

1. Clone the repository.

   ```sh
   git clone https://github.com/ckahle33/blastbros.git
   ```

2. In Unity Hub, add the cloned folder that contains `Assets`, `Packages`, and `ProjectSettings`.
3. Open the project with **Unity 6000.7.0f1** and let Unity finish importing the assets and packages.
4. Open [Arena.unity](Assets/BlastBros/Scenes/Arena.unity), press **Play** in the Unity toolbar, then choose **Play** on the title screen.

The bots fight behind the title screen. Your score and match timer start fresh when you join.

## Controls

| Action | Keyboard and mouse |
| --- | --- |
| Move | WASD or arrow keys |
| Look around | Mouse |
| Jump | Space. Hold to hop again on landing. |
| Fire | Left mouse button. Hold to repeat. |
| Switch rockets | Mouse wheel or number keys 1–7 |
| Pause or resume | Esc |
| Rotate a locker preview | Click and drag |

## How ring-outs work

The higher your damage percentage, the farther you fly when you get hit. At **90%**, a hit delivers twice the knockback it would at 0%. Respawning resets your percentage.

You get a point if you were the last opponent to hit a bot less than eight seconds before it went out. The same rule applies when a bot knocks you off. A fall with no recent hit gives nobody a point.

## Rocket lineup

| Slot | Rocket | What it does |
| --- | --- | --- |
| 1 | Old Faithful | Flies straight and has the shortest cooldown. |
| 2 | Boing | Bounces up to three times. |
| 3 | Party Popper | Splits into six bouncing bomblets. |
| 4 | Clingy | Curves toward a nearby opponent. |
| 5 | Gum Bomb | Sticks to a player or surface before popping. |
| 6 | Moon Rocket | Leaves a low-gravity zone for six seconds. |
| 7 | Mega Yeet | Moves slowly, has googly eyes, and delivers the most knockback. |

## Locker

Open **Locker** from the title, pause, or results screen.

- **Gear** lets you mix hats, faces, accessories, and colors. Try a pancake stack, disco shades, and a duck floatie.
- **Weapons** lets you pick a starting rocket and one of five paint jobs. All seven rockets stay available during a match.
- **Surprise Me** randomizes the current tab. **Equip** saves your choices locally. **Back** or **Esc** discards the preview.

## Working on the project

Unity resolves the Universal Render Pipeline, Cinemachine, and Input System from the [package manifest](Packages/manifest.json).

| To change | Start here |
| --- | --- |
| Match rules and scoring | [GameLoop.cs](Assets/BlastBros/Scripts/GameLoop.cs) and the **Game** object in the arena |
| Movement and knockback | [Bro.cs](Assets/BlastBros/Scripts/Bro.cs) |
| Controls | [Input actions](Assets/InputSystem_Actions.inputactions) and [PlayerBrain.cs](Assets/BlastBros/Scripts/PlayerBrain.cs) |
| Rocket types | [Rockets.cs](Assets/BlastBros/Scripts/Rockets.cs) |
| Outfits and previews | [BroModel.cs](Assets/BlastBros/Scripts/BroModel.cs) and [Locker.cs](Assets/BlastBros/Scripts/Locker.cs) |
| Menus and sound effects | [Hud.cs](Assets/BlastBros/Scripts/Hud.cs) and [Sfx.cs](Assets/BlastBros/Scripts/Sfx.cs) |
| Arena layout and colors | [ArenaBuilder.cs](Assets/BlastBros/Editor/ArenaBuilder.cs) and [Palette.cs](Assets/BlastBros/Scripts/Palette.cs) |

> **Before rebuilding the arena**, commit any scene edits you want to keep. **Blast Bros → Rebuild Arena Scene** overwrites the saved arena and regenerates its materials and volume profile. The included scene is ready to play without rebuilding.

## Fonts

The title and large callouts use [Lilita One](Assets/BlastBros/Fonts/LilitaOne-OFL.txt). Smaller labels use [Nunito ExtraBold](Assets/BlastBros/Fonts/Nunito-OFL.txt). Both fonts are bundled under the SIL Open Font License.
