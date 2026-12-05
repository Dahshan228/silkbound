# Silkbound

**Silkbound: complete co-op experience.** A co-op mod for Hollow Knight: Silksong, for playing the whole game
together, from the opening to the credits. In development (private for now).

Silkbound continues from [Silksong Together](https://github.com/Ceplargo/SilksongTogether) 0.3.23 by Ceplargo, which
builds on [SSMP](https://github.com/Extremelyd1/SSMP), the multiplayer mod for Silksong. Its original README is kept
in `docs/SilksongTogether-README.md`.

## What Silkbound adds so far

- **Waiting room.** The host picks the save and waits on the multiplayer menu, with everyone who has joined listed,
  until they press Start. Then every player's game starts at the same moment. Someone who joins later, or reconnects
  after a drop, goes straight in.
- **A new game together.** Starting a new save from the waiting room plays the opening for everyone, together.
- **Shared cutscenes.** When you are in the same cutscene, a skip by anyone skips it for everyone in it. A cutscene in
  several parts, like the opening, skips one part per press, as in the game alone.
- **Safer saves.** A player dropped while waiting is never sent through the game's save-on-quit, and a friend's game
  never deletes the backups of its own save slots.
- **A shared economy** (0.3.24). One wallet for rosaries and shell shards. An enemy's drop shows the same coins on
  every screen, and a coin one player picks up disappears for everyone and pays once. Quest money is paid once, shops
  and items are shared, and each player keeps their own crest and equipped tools. A money tool (the thief's charm, the
  bone necklace) counts for whoever lands the kill. A death puts the wallet into a cocoon every player sees and anyone
  can break; a second death before it is broken keeps the first's money in it.
- **Playtest fixes** (0.3.25). A hidden area a friend walks into no longer blacks out your screen; a friend's
  weaver shrine no longer leaves you unable to move; a spool piece, a placed item or a silk heart two players take at
  once counts once; the inventory no longer pauses the world; enemies no longer turn invisible (still hitting) when
  one of you leaves the room mid-fight.
- **See each other** (0.3.25). A friend who takes a hit flashes red, and each player can pick a dress colour (the
  Dress button on the multiplayer screen) that everyone sees.
- **Boss fixes** (0.3.26). The Coral Drillers: a friend's hits on either driller count, a friend can land the
  finishing hits, the arena opens for everyone after the win, and their faster second phase comes at the right point
  for two players. An enemy taken over when the host leaves the room keeps every part you saw (a Dock Worker no
  longer goes quiet). A friend sees a boss's real health from the start (the Cogwork Dancers showed a friend 110
  more than the host all fight).
- **Act 3 together** (0.3.26). Loading into Act 3 no longer drops both players a few seconds after the opening. Each
  player wakes with their own bind (Cast), as in the game. The First Weaver waits for both of you and is scaled for
  two; Act 3's bosses were fought in co-op on a test save (Lost Lace, Grand Mother Silk, Pinstress, Bell Eater, Abyss
  Mass, the Song Knight's second room).
- **Coins from the world for everyone** (0.3.27). Rosaries and shell shards from a cache, a deposit or a pot one of
  you breaks now fly out on every screen in the room, and whoever touches one first gets it (once).
- **Enemies that come back** (0.3.27). An enemy the game brings back after it falls (the husks in the Conductor's
  arena) now comes back for every player; before, it returned for the host only, invisible to the others. An enemy a
  friend has worn down keeps that damage when the host leaves the room (it healed back to full for the friend).
- **The same world for everyone** (0.3.27). The desert's dust storms and other world rumbles (their screen shake, the
  heavy wind) come at the same moment for every player; a friend in the wind looks windblown on your screen; an
  enemy's "Speak" prompt goes away for everyone when its fight starts (Seth); Tormented Trobbio's death (his
  explosions, his fall and sinking away) plays for every player; Trobbio's stage flares burst in the same places for
  everyone, and a boss's trail (Tormented Trobbio's tornado pops) comes once, not twice, after it turns at a wall; Lost Lace's arena intro (its silk, her emerge, the title) plays for every player; the Blue Assistant's
  lifeblood shots and more of the bosses' moving parts show for every player.
- **Grand Mother Silk together** (0.3.27). Whoever takes her challenge, her intro plays on both screens and the fight
  starts for both (a friend's challenge used to start nothing for the host). Her needles, spike floors, rubble,
  silk strands, long hair and background break are the same on every screen, and her spikes hurt every player. Her
  death plays for both of you, and either player's bind carries it on in both games (the same for the Widow's final
  bind and the Phantom's parry).
- **Act 3's last bosses wait for you and are scaled for two** (0.3.27). Lost Lace, Grand Mother Silk, Abyss Mass and
  the Bell Eater now wait until both of you are in, get the health (and phase points) for two players, and a player
  who goes down watches until the boss is beaten, as every other boss does. None of them saves a "beaten" flag, so
  each fight ends at the boss's own end (Lost Lace's last death, Grand Mother Silk's final hit).
- **Black-threaded enemies the same for everyone** (0.3.27). Which of Act 3's enemies are black-threaded is now
  the same on every screen (each game picked its own at random, so a friend could face an ordinary enemy that was
  threaded, with double health, for the host), and one turns when any of you comes near. Their void attacks (Garmond's
  machine gun among them) show and hit on every screen at the same moment and aim at whoever is nearest; before, a
  friend never saw the host's enemies use them, and saw attacks of their own that the host never did.
- **A multiplayer menu in the game's own style** (0.3.28). Everything after Start Multiplayer is built from the
  game's own menu screens (its title, ornaments, rows, cursors, sounds and fades, and a controller works as in the
  game's Options): Multiplayer (your name and dress), Host a Game, Join a Game, Public Games, Join by IP and the
  Waiting Room, which shows the invite code to read out or copy. The old panel is kept, laid out right at every
  screen size, in case a game update moves the pieces the menu is made of.
- **Hosting with a controller** (0.3.29). After Host, a controller or the keyboard picks a save slot (before, only a
  mouse click did) and Back on the slots returns to Host a Game. Backing out of the slots also closes the lobby that
  Host made, so Host works again instead of saying "Failed to create lobby".
- **Rebind: free a downed friend with your Bind** (0.3.30). A player who runs out of masks with a friend up in
  the same room is not dead yet: they are bound in their cocoon where they fell (on safe ground after spikes or a pit),
  and the friend frees them by Binding at it before it fades (12 seconds); a soft ring around the cocoon shows how
  close to stand, brightening once you are in reach. That Bind costs the friend its silk and time
  as always, but its healing goes to the downed friend (at least one mask). Once per player per boss fight, or per room
  visit outside one. No rescue (the window ends, the friend leaves or goes down too) is the death as before: the
  boss-fight watch, or waking at the bench. The host can turn it off or change the window and the rescues per fight.
- **The invite code kept private** (0.3.30). The Waiting Room hides the code until Show code is on, and pressing it
  copies it, so it never shows on a stream; the host's pause menu has it too, for anyone who joins later. It is no
  longer posted in the chat.
- **Refights wait for everyone** (0.3.30). A boss someone woke and then left (Grey Warrior, the Coral Drillers, the
  Skull King) starts its refight as a co-op fight again: it waits for everyone, is scaled for two, and a player who
  goes down watches.
- **Grab enemies catch your friend too** (0.3.31). Enemies that grab (Gloomsacs' flies, Aqueduct barnacles, Rosary
  thieves and the rest) only ever caught the host: their grab asks the game's own hero. Now one goes to the player it
  picks, so it grabs, holds and chews whoever it went for, and comes back once it picks someone else. Everyone sees
  the grab. Kills, coins and the room's save count once.
- **More enemies shared** (0.3.31). Gloomflies from their cocoons and the Maestro's Tinies are the same enemies on
  every screen (each game made its own before), and more enemies move, face and aim at the player they picked.
- **Enemies look and sound the same for your friend** (0.3.31). A friend's copy of an enemy now shows its flashes,
  colours, lighting, fades, particles and draw order, and plays its sounds and songs (some were only seen or heard
  in the host's game).

## Play

Everyone who plays together installs the same release zip (its `INSTALL.txt` has the steps) and checks that the first
line of `VERSION.txt` in the game folder matches. There is no public release yet.

## For developers

| Folder | What it is | License |
|---|---|---|
| `BossRule/` | The add-on: boss fights, spectating, shared cutscenes and skips | MIT (`LICENSE`) |
| `BossRule.Tests/` | Its unit tests | MIT (`LICENSE`) |
| `SSMP/` | A modified copy of [SSMP](https://github.com/Extremelyd1/SSMP), based on its `world-sync` branch (commit `b62a2f4`). Every change is listed in `SSMP/CHANGES-COOP.md`. | LGPL-2.1 (`SSMP/LICENSE`) |

The `dev` branch holds the test harness: a helper plugin (CoopProbe) and scripts that run two copies of the game on
one PC, one hosting and one joining through a simulated long-distance connection, and check boss fights, the waiting
room and the shared cutscenes, plus the design notes and findings.

To build you need the .NET 9 SDK. The game's reference assemblies come from NuGet (`Silksong.GameLibs`).

1. Build SSMP: `dotnet build SSMP/SSMP.sln -c Release`. It writes `SSMP/bin/Release/netstandard2.1/SSMP.dll`.
2. Build the add-on: `dotnet build BossRule/BossRule.csproj -c Release`.
3. Tests: `dotnet test SSMP/SSMP.Tests` and `dotnet test BossRule.Tests`.

## Credits and licenses

- [Silksong Together](https://github.com/Ceplargo/SilksongTogether) by Ceplargo: the co-op mod Silkbound continues
  from (MIT, `LICENSE`).
- [SSMP](https://github.com/Extremelyd1/SSMP) by Extremelyd1 and its contributors: the multiplayer mod underneath,
  including its enemy and world sync (LGPL-2.1, `SSMP/LICENSE`; our changes are in `SSMP/CHANGES-COOP.md`).
- [BepInEx](https://github.com/BepInEx/BepInEx): the mod loader.
- Written with [Claude](https://claude.ai), Anthropic's AI, co-author of the commits here.

Silkbound is not made by, or affiliated with, Team Cherry, SSMP's authors or Silksong Together's author.
