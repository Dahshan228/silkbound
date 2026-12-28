<p align="center">
  <img src="Launcher/Assets/silkbound-icon.png" alt="Silkbound" width="136" />
</p>

<h1 align="center">Silkbound — Hollow Knight: Silksong Co-op Mod</h1>

<p align="center"><strong>Play all of Hollow Knight: Silksong together, from the opening to the credits.</strong></p>

<p align="center">
  <a href="https://dahshan228.github.io/silkbound/">Website</a> &bull;
  <a href="https://github.com/Dahshan228/silkbound/releases/latest">Latest Release</a> &bull;
  <a href="https://www.nexusmods.com/hollowknightsilksong/mods/1509">Nexus Mods</a>
</p>

<p align="center">
  <a href="https://ko-fi.com/dahshan228"><img src="https://img.shields.io/badge/Ko--fi-Support_Silkbound-499ea3?style=for-the-badge&logo=ko-fi&logoColor=white" alt="Support Silkbound on Ko-fi" /></a>
</p>

Silkbound is a co-op mod for Hollow Knight: Silksong. Two to four players share one save and one world: the
story, the map, the money, the bosses and the cutscenes. It runs on Windows, for the Steam and Xbox app (Game Pass)
versions of the game, and on Linux and the Steam Deck (Steam), and they can all play together.

**Sea of Sorrow:** Silkbound supports Silksong 1.1 and its DLC from 0.3.38. Both players need the same game update
(the join screen says which one the host has). The launcher offers each Silkbound update as soon as it's out.

Silkbound is an unofficial fan project. It builds on [SSMP](https://github.com/Extremelyd1/SSMP), the multiplayer mod
for Silksong, and continues [Silksong Together](https://github.com/Ceplargo/SilksongTogether) by Ceplargo.

## Screenshots

| Boss fights wait for everyone | Rebind: save a downed friend |
|---|---|
| ![Waiting for everyone to reach the boss arena](docs/images/boss-arena-wait.png) | ![Binding at a downed teammate's cocoon to revive them](docs/images/rebind-rescue.png) |

| Explore Pharloom together | Native multiplayer menus |
|---|---|
| ![Two players arriving at Saltbreak Manor in the Sea of Sorrow on a shared save](docs/images/coop-saltbreak-manor.png) | ![In-game Multiplayer menu with name and dress colour](docs/images/multiplayer-menu.png) |

<p align="center">
  <strong>Silkbound Launcher (Windows and Linux)</strong><br />
  <img src="docs/images/launcher.png" alt="Silkbound Launcher with one-click updates and dress colour picker" width="680" />
</p>

## Features

**Start together**
- The host picks a save and waits in a Waiting Room that lists everyone who has joined. When the host presses
  Start, every player's game starts at the same moment. On a new save you all watch the opening together.
- Anyone who joins later, or reconnects after a drop, goes straight into the game.
- Join with an invite code (works between Steam and Game Pass), a Steam invite, or an IP address. The code is hidden
  until you ask to see it, so it never shows on a stream.

**One world, one save**
- The story, quests, doors, levers and everything picked up in the world are shared.
- The host's game saves by itself every few minutes and whenever a friend leaves. A friend's own saves are never
  touched.
- Each player keeps their own health, silk, bench, crest and equipped tools, and picks a dress colour everyone sees.

**A shared economy**
- One wallet of rosaries and shell shards. An enemy drops the same coins on every screen, and a coin one player
  picks up is gone for everyone and pays once. Caches, deposits and pots work the same way.
- Shops and quest rewards are bought or paid once, for everyone.
- When someone dies, the wallet goes into a cocoon that every player sees and anyone can break.

**Boss fights built for co-op**
- A boss fight or a wave arena starts once everyone has reached it. Until then, the way in stays open and the chat says
  who it is waiting for.
- Bosses get more health for each extra player in the arena (50% each by default). Act 3's void enemies do too, and more
  the further your needles are upgraded.
- A player who goes down during a boss fight watches their friends instead of dying. When the boss is beaten, they
  get back up next to the others at full health. If everyone goes down, it is a normal death.
- This covers every act, including Act 3's final bosses and refights of bosses someone woke earlier.

**Rebind: save a downed friend**
- A player who runs out of masks while a friend is in the same room is bound in their cocoon instead of dying. The
  friend can stand at the cocoon and Bind there, and that Bind's healing goes to the downed player. The cocoon waits
  until a friend frees it; the downed player can hold Jump to let go.
- A ring around the cocoon shows how close to stand.

**The same enemies on every screen**
- Enemies, their attacks, their looks and their sounds match for every player in the room, including
  black-threaded enemies and their void attacks.
- Enemies that grab (Gloomflies, barnacles, Rosary thieves and others) can catch any player, not only the host.

**Cutscenes and menus**
- When players are in the same cutscene, a skip by anyone skips it for everyone in it.
- The multiplayer menus are built from the game's own menu screens and work with a controller.

## Install

You need Hollow Knight: Silksong on Steam or the Xbox app (Game Pass) on Windows 10 or 11, or on Steam on Linux or
the Steam Deck. **Everyone who plays together needs the same version of Silkbound**, and the launcher keeps
you on the latest one.

### With the launcher on Windows (recommended)

1. Download `SilkboundLauncher.exe` from the [latest release](../../releases/latest) and run it. Windows may warn
   that it is from an unknown publisher: choose More info, then Run anyway.
2. The launcher finds your Steam or Game Pass copy of the game (or choose its folder with Browse Folder).
3. Press **Install**. When a new version comes out, the launcher offers the update: press it and you're current.
   The launcher keeps itself up to date too.
4. Press **Play** in the launcher to start Silksong with Silkbound. Starting the game from Steam or the Xbox app (or
   **Play Vanilla**) runs the normal game, untouched.

The launcher can also back up your saves, set your multiplayer name and dress colour, and open the latest log and
F9 bug marks for a report. It keeps your settings and marks across updates.

### By hand

1. Back up your saves: copy `%USERPROFILE%\AppData\LocalLow\Team Cherry\Hollow Knight Silksong` somewhere safe.
2. Download `SilksongCoop-<version>.zip` from the [latest release](../../releases/latest).
3. Close the game and unzip everything into the game folder, so that `winhttp.dll` sits next to
   `Hollow Knight Silksong.exe`.
   - Steam: right-click the game, then Manage, then Browse local files.
   - Game Pass: in the Xbox app, open the game's ... menu, then Manage, Files, Browse (usually
     `C:\XboxGames\Hollow Knight- Silksong\Content`).
4. Start the game. The main menu now shows **Start Multiplayer**. If it doesn't, your antivirus probably removed
   `winhttp.dll`: allow it, unzip again and restart. On Steam, keep the Steam overlay on.

The zip's `INSTALL.txt` has the full guide, with troubleshooting. To update by hand, unzip the new version the same
way.

### On Linux or the Steam Deck

Silkbound runs on the game's native Linux version (the one Steam installs there).

**With the launcher:** download `SilkboundLauncher-linux-x64` from the [latest release](../../releases/latest), make
it runnable (right-click it, Properties, Permissions, tick "Is executable", or `chmod +x SilkboundLauncher-linux-x64`)
and start it. It opens in your browser, as a window of its own when Chrome, Chromium, Brave or Edge is installed, and
then works as on Windows: it finds your Steam copy, installs and updates Silkbound, and **Play** starts the game with
it (Steam keeps running the normal game, so no launch options are needed). It adds itself to your app menu. Closing
its window closes it.

**By hand** (and on the Steam Deck if you play in Game Mode: this way Steam's own Play button starts Silkbound). On the
Steam Deck, do this in Desktop Mode; then play from Game Mode as usual.

1. Back up your saves: copy `~/.config/unity3d/Team Cherry/Hollow Knight Silksong` somewhere safe.
2. Download `SilksongCoop-<version>.zip` from the [latest release](../../releases/latest).
3. Close the game and unzip everything into the game folder (in Steam: right-click the game, then Manage, then Browse
   local files), so that `run_bepinex.sh` sits next to `Hollow Knight Silksong`.
4. In Steam, open the game's Properties and set its Launch Options to `./run_bepinex.sh %command%`.
5. Start the game from Steam. The main menu now shows **Start Multiplayer**.

Join Windows players with the invite code, as everyone does. Clearing the Launch Options runs the normal game.
`INSTALL.txt` has the details, and the launch option for players who run the game through Proton instead.

## Play

**Host:** Start Multiplayer, type your name, then Host a Game. Keep Connection on Invite code and Lobby on Private,
choose Host and pick a save slot (use an empty slot for a new co-op save). In the Waiting Room, press the Invite code
row to copy the code and send it to your friends. Press Start when everyone is listed.

To use Steam invites instead (0.3.50 and later), set Connection to Steam and press Invite friends in the Waiting Room or on the pause menu
(this needs the Steam overlay). Your friend's game must already be running with Silkbound when they accept.

**Join:** Start Multiplayer, type your name, then Join a Game. Enter the host's invite code and choose Join. You play
in the host's world; your own saves don't change. If the game says your versions differ, install the host's version.

### Host settings

The host can change these in chat (press Y, type the line, press Enter):

| Command | What it does |
|---|---|
| `/set bosshp 50` | Extra health of bosses and void enemies per extra player, in percent (0 = none) |
| `/set bosshpfixed 150` | Fixed boss health in percent, however many play (0 = off) |
| `/set bosswait off` | Start boss fights and wave arenas as soon as anyone walks in (`on` = wait for everyone) |
| `/set rebind off` | Turn off rescues: running out of masks is a normal death |
| `/set rebindtime 0` | Seconds a downed player waits to be freed (0 = no limit; hold Jump to let go) |
| `/set rebinds 1` | Rescues per player per boss fight, or per room visit outside one |

### Good to know

- The world keeps going while your inventory or pause menu is open, so find a safe spot first.
- A memory (for example after binding at a shrine) takes only the player who entered it. The others wait outside.
- In Act 3, each player wakes up on their own: press Bind when the game asks.
- If joining fails over a VPN, turn the VPN off and try again.
- Silkbound comes with its own copy of SSMP. Don't install the official SSMP (or mods that need it) in the same
  place: with both there, the official SSMP runs and Silkbound stays off.

## Report a problem

1. When it happens, press Y and type `/bug` and a few words (for example `/bug the boss froze`). That moment is marked
   in every player's log. F9 also saves a screenshot and a record of that moment.
2. Close the game and [open an issue](../../issues) saying what happened and roughly when. Attach
   `<game folder>\BepInEx\LogOutput.log` (the next start of the game replaces it), and, if you pressed F9, the
   `<game folder>\BepInEx\plugins\BossRule\marks` folder as a zip. The log shows your Steam name; replace it first
   if you'd rather not share it.

Please report Silkbound problems here, not to the authors of SSMP or Silksong Together.

## Uninstall

With the launcher: Versions, then Uninstall Silkbound. By hand: close the game. In the game folder, delete the `BepInEx` folder, `winhttp.dll`, `doorstop_config.ini` and
`.doorstop_version`. Then delete the `ssmp` folder in
`%USERPROFILE%\AppData\LocalLow\Team Cherry\Hollow Knight Silksong\<number>\`. The game's own files are never changed.

## Building from source

| Folder | What it is | License |
|---|---|---|
| `BossRule/` | The co-op add-on: boss fights, Rebind, the shared economy, cutscenes and skips | MIT (`LICENSE`) |
| `BossRule.Tests/` | Its unit tests | MIT (`LICENSE`) |
| `Launcher/`, `Launcher.Tests/` | The Windows launcher (WPF and WebView2) and its tests. It plays the game's own menu sounds from your install; no game files are in this repo. | MIT (`LICENSE`); fonts SIL OFL (`Launcher/wwwroot/fonts`) |
| `SSMP/` | A modified copy of [SSMP](https://github.com/Extremelyd1/SSMP), from its `world-sync` branch (commit `b62a2f4`). Every change is listed in `SSMP/CHANGES-COOP.md`. | LGPL-2.1 (`SSMP/LICENSE`) |

You need the .NET 9 SDK. The game's reference assemblies come from NuGet (`Silksong.GameLibs`).

```
dotnet build SSMP/SSMP.sln -c Release          # SSMP/bin/Release/netstandard2.1/SSMP.dll
dotnet build BossRule/BossRule.csproj -c Release
dotnet test SSMP/SSMP.Tests
dotnet test BossRule.Tests
dotnet test Launcher.Tests
powershell -File Launcher/publish.ps1          # Launcher/publish/SilkboundLauncher.exe (single file)
```

What changed in each version is in [CHANGELOG.md](CHANGELOG.md).

## Support

Silkbound is free and open-source. If you and your friends are enjoying co-op and want to support development, DLC updates, and matchmaking server hosting, tips are always appreciated on **[Ko-fi](https://ko-fi.com/dahshan228)**.

## Credits and licenses

- [Silksong Together](https://github.com/Ceplargo/SilksongTogether) by Ceplargo: the co-op mod Silkbound continues
  (MIT, `LICENSE`). Its original README is in `docs/SilksongTogether-README.md`.
- [SSMP](https://github.com/Extremelyd1/SSMP) by Extremelyd1 and its contributors: the multiplayer mod underneath,
  including its enemy and world sync (LGPL-2.1, `SSMP/LICENSE`; our changes are in `SSMP/CHANGES-COOP.md`).
- [BepInEx](https://github.com/BepInEx/BepInEx): the mod loader.
- Everything else the downloads include (HarmonyX, MonoMod, Mono.Cecil, Unity Doorstop, BouncyCastle, and the
  launcher's libraries and fonts), with each one's license, is listed in `THIRD-PARTY-NOTICES.txt`.

Silkbound is not made by or affiliated with Team Cherry, SSMP's authors or Silksong Together's author.
