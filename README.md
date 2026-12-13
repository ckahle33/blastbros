# Blast Bros

Knock your friends and bots off floating arenas in free-for-all or team matches with up to 16 fighters. Blast Bros is a first-person Unity arena game with seven cartoon rockets, jump pads, and a locker full of questionable fashion choices.

**First to the score cap wins.** The default is 10. Adjust it from 1 to 100 in the arena picker. If the three-minute clock runs out, you or your team must have the outright lead.

## Run the game

1. Clone the repository.

   ```sh
   git clone --branch netcode https://github.com/ckahle33/blastbros.git
   ```

2. In Unity Hub, add the cloned folder that contains `Assets`, `Packages`, and `ProjectSettings`.
3. Open the project with **Unity 6000.7.0f1** and let Unity finish importing the assets and packages.
4. Open [Arena.unity](Assets/BlastBros/Scenes/Arena.unity), press **Play** in the Unity toolbar, then choose **Play** on the title screen.

The bots fight behind the title screen. Your score and match timer start fresh when you join.

## Online play on the netcode branch

Use the same build on every machine. **Play** still starts an offline match. **Online** opens the multiplayer menu. Online matches use the five built-in arenas. Custom maps are local for now.

### Steam friend invites

1. Sign into Steam and enable the Steam Overlay. Each player needs access to the same game App ID.
2. Pick an arena, fighter count, mode and score cap. Select **Online → Create Room → Invite Friends**.
3. Friends accept the invitation through Steam. The game handles both a running client and an invite that launches the game.
4. When everyone has joined, select **Start Match**. Open seats become bots.

The room owner runs the simulation on their PC. [Steam lobbies](https://partner.steamgames.com/doc/features/multiplayer/matchmaking) handle invitations and [Steam Networking](https://partner.steamgames.com/doc/features/multiplayer/networking) carries game traffic. A departing guest is replaced by a bot. If the host exits, the match ends. Esc opens a local menu while the match continues. Change your outfit before joining.

For development outside Steam, put the numeric App ID in `steam_appid.txt` in the game's working directory. For Unity this is the project root. Launch a local build from its executable folder. Keep this file out of Git and Steam depots. See [Valve’s initialization guide](https://partner.steamgames.com/doc/sdk/api). A live two-account invite test is still required.

### Dedicated server for private tests

The Windows build also runs headless. This early direct connection uses TCP port 27770 without Steam login, encryption or account verification. Use it on a trusted private network. Keep the port off the public internet.

Start the server from PowerShell in the build folder.

```powershell
.\BlastBros.exe -batchmode -nographics -noaudio -bbServer -bbBind 127.0.0.1 -bbMin 2 -bbFighters 6 -bbTeams 2 -bbMap 5 -bbCap 10 -logFile server.log
```

Open two more copies of the game. In each one select **Online → Direct Server**, keep `127.0.0.1` and choose **Join Server**. To test from another machine, set `-bbBind` to the server PC’s private IPv4 address and enter that same address on each client.

| Flag | Default | Meaning |
| --- | --- | --- |
| `-bbBind` | 127.0.0.1 | Loopback or a private IPv4 address assigned to the server |
| `-bbMin` | 2 | Players needed to start the five-second countdown |
| `-bbFighters` | 6 | Total seats including bots, from 2 to 16 |
| `-bbTeams` | 0 | Free-for-all at 0, or 2 to 4 teams |
| `-bbMap` | 1 | Arena number from 1 to 5 in picker order |
| `-bbCap` | 10 | Winning score from 1 to 100 |

The server runs independently of the players. It reopens the lobby when the last player leaves or six seconds after a result. Joining mid-round, host migration and reconnecting to a previous seat are not implemented.

### Verification

In the Windows Unity editor, choose **Blast Bros → Test dedicated server...** and select the built game executable. Leave port 27770 free. The test starts its own loopback server, connects two clients, checks the match settings and replicated shot, verifies the next lobby opens, then stops its server.

- [SteamRoom.cs](Assets/BlastBros/Scripts/SteamRoom.cs) handles Steam invites and lobby membership.
- [MatchSession.cs](Assets/BlastBros/Scripts/MatchSession.cs) manages seats, handshake and connection lifetime.
- [MatchWorld.cs](Assets/BlastBros/Scripts/MatchWorld.cs) handles input, authoritative state, effects and results. Guests interpolate server positions. Movement prediction and lag compensation are future work.
- [DedicatedServer.cs](Assets/BlastBros/Scripts/DedicatedServer.cs) parses server options.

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

An enemy yeet awards the attacker one point if the last hit was less than eight seconds ago. In team matches an uncredited fall or self-KO costs the victim and their team one point, even at zero. Free-for-all records uncredited falls without deducting points.

## Rocket lineup

| Slot | Rocket | What it does |
| --- | --- | --- |
| 1 | Old Faithful | Flies straight and has the shortest cooldown. |
| 2 | Boing | Bounces up to three times. |
| 3 | Party Popper | Splits into six bouncing bomblets. |
| 4 | Clingy | One shot per purple pickup. Curves toward a nearby opponent. |
| 5 | Gum Bomb | Sticks to a player or surface before popping. |
| 6 | Moon Rocket | Leaves a low-gravity zone for six seconds. |
| 7 | Mega Yeet | Moves slowly, has googly eyes, and delivers the most knockback. |

## Locker

Open **Locker** from the title, pause, or results screen.

- **Gear** lets you mix hats, faces, accessories, and colors. Try a pancake stack, disco shades, and a duck floatie.
- **Weapons** lets you pick a starting rocket and one of five paint jobs. Slot 4 requires a pickup during the match.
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
