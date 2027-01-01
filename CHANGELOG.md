# Changelog

What changed in each Silkbound release, newest first. Silkbound continues
[Silksong Together](https://github.com/Ceplargo/SilksongTogether) 0.3.23.

## 0.3.55

- **Your hits give you silk again, whatever crest your friend wears.** When a friend struck a boss with the Beast crest, the
  boss could stop giving you silk for the rest of the fight. It happened to the player whose game wasn't running the room,
  and it looked random, because it was the friend's crest that mattered (thank you BNkirito98 and IcarusXT).
- **Bosses and enemies fight on when the host leaves mid-fight.** If the player whose game ran a fight left or died out of
  the room at the wrong moment, a boss could stand still for good, hang in the air, or fall through the floor in the game
  of the one who stayed. It happened most on bad connections, and the Bone Hunter Trapper showed it best. Now your games
  always agree on a boss's latest move, and it goes on from there.
- **You no longer fall back into the submarine at the Armada.** When you climbed out of it together, the host often dropped
  straight back through the hatch.

Everyone needs the same version to play together.

## 0.3.54

- **The final boss can be fought together, however you arrive.** Lost Lace's intro waits until everyone has landed in her
  arena. A friend who dived in later than you got an intro of their own and stood frozen in it while she already fought.
  Someone who comes back in the middle of the fight can move at once, too (thank you flicker1986).
- **Her cross slash lets a caught friend go.** Only the host's Hornet came back from it: a friend it caught stayed invisible
  and could not move until they closed the game. Now it plays out on whoever she caught, and she comes out over them.
- **Who comes into a running boss fight is in it.** They now go down and watch, or can be freed, as everyone else in the
  fight. Before, they died alone, as if there were no fight.
- **The Blue Whale waits for everyone.** Her fight could start while a friend was still on the way: anywhere in the room
  counted as in her water.
- **A boss no longer stops in the middle of a move.** When the mod failed to read one of a boss's actions for the other
  players, the rest of that move was lost in the host's game as well.
- **A boss has the same health for one who comes back.** When two players hit it in the same moment, only one of the hits was
  remembered for whoever came into the room later.

Everyone needs the same version to play together.

## 0.3.53

- **Both of you can hand in your catch at the Salt Manor at once.** When two players talked to Scratch together and one
  handed the fish in first, the other was stuck there for good, without a map or a menu, and had to close the game (thank
  you flicker1986).
- **A friend's Vesticrest tools are kept.** The tools in its extra slots were gone each time a friend joined again; only
  those in the crest itself came back.
- **Everyone gets the achievements.** The game gives one only to the player who does the deed, so the others missed those of
  the masks, spools, quests and maps you finish together. Each one now goes to every player who is connected at that
  moment, on their own Steam or Xbox account.
- **The sea's salt no longer stops the game.** A player the salt had killed, and whom a friend could still free, was killed
  again every frame while they waited in their cocoon. Each time counted as a new death and was sent to the friend, whose
  game soon stood still. Now they wait in peace, and come back with the salt washed off.
- **The shrine lake in Verdania opens for both of you.** When one player stepped on the three shrines' plates, the other
  still saw only the stone, not the altar that rises there, and the memory's orbs came out for the one who played at the
  altar only. Nobody can leave that room, so you could both be stuck there (thank you flicker1986). A floor plate a friend
  steps on, anywhere, now goes down in your game as if you had, and opens its gate the same way.
- **Three fights wait for everyone.** The Court of Craws, the Bell Eater and the kelp pirate crew could start while a friend
  was still on the way: anywhere in the room counted as in the arena. The court's trial now begins once everyone is
  down there.
- **Dead craws leave no feathers behind.** Wherever a craw had died, feathers went on falling for good in the game of the
  player who had joined. The same goes for every enemy that leaves such an effect behind.

Everyone needs the same version to play together.

## 0.3.52

- **No more stutter once a second.** In every room, for everyone connected and a little even alone, the game hung for a
  moment about every second while the frame rate looked fine: a dozen of the mod's features searched the whole room on a
  timer. They no longer do (issue #21, thank you Nyquel).
- **Fewer pauses in a long fight.** The mod filled the game's memory so fast that the game stopped for a moment to clean it
  up about every 80 seconds in one room. It fills it half as fast for the host and a third as fast for a friend now, and
  the cleaning is done early, while you sit on a bench, pause or watch a cutscene.
- **The Putrified Ducts' map can be reached again.** The barnacle over the shaft below it is the way up, and it caught
  nobody. While a room loaded in co-op, every barnacle measured its tendril wrong and caught along the first 9 units only;
  this one's hangs down 24. All of them catch along their whole length again.
- **A barnacle catches whoever touches its tendril.** It went by who stood nearest to its body, so once one player was up at
  the map, the other could jump into the tendril and nothing happened.
- **The High Halls' great arena can be won together.** The Song Handmaiden of its fourth wave was not there for the player who
  had joined, so the arena could wait for her death for good. Everyone sees and hits her now.
- **The pirate captain can be beaten by either player.** He refuses his first death, and after that only the hosting player's
  hits could end him: at the Town Assault a friend's went on for nothing. The same goes for every enemy that does so.
- **The Watcher at the Edge is no longer hidden by sand.** For the player who had joined he fought behind the dust he sleeps
  in, blowing over him all fight: he had shaken it off before that player was in the room. Which of an enemy's lasting
  dust, mist and sparks are on is now shared for every enemy, also with someone who comes in later.
- **The Moorwing's charge raises dust in both games.** The player who had joined never saw it. Dust, feathers and trails an
  enemy leaves as it moves go by its speed for everyone now, and not by its jumps from place to place.
- **Nothing important is lost for good on a bad connection.** When a packet that sent lost data again was lost as well, that
  data was taken for received and never came: a player could stand in a boss's arena without the boss, and an enemy's death
  or a change to the save could be missed the same way. Big packets also get through a bad line sooner.
- **Act 3 enemies that a fight wakes turn to void for everyone.** Those lying dead in the void until their arena started
  rose in their ordinary looks for the player who had joined, with no void around them and no warning before its attack.
- **Enemies keep moving when the player whose game ran the room leaves.** Everything that walks or crawls by itself stood still
  for good in the game that went on with it: crawlers, spiders, goombas, crabs, pilgrims, dock workers. They go on now.
  Flyers patrol between the same points as before; theirs had moved along with them, into the ceiling.
- **Enemies of a sleeping arena still come after a takeover.** Those in a group that was not awake yet were switched off one
  by one when the room changed hands, and enemies that had come later could not be woken by their room.
- **Enemies taken over still know their home, their nest and who they are after.** Hundreds of these links were lost
  when a room changed hands. A cocoon that hatched afterwards let nothing out.
- **Enemies start the way they do when you play alone.** As a room loaded in co-op each enemy started twice, and
  the second time it no longer found parts of itself: thieves, circlers, thumpers and administrators among them.
- **Grand Mother Silk's hands are where they belong.** In co-op they took their places from the wrong spot, both to her
  right, 11 units off.

Everyone needs the same version to play together.

## 0.3.51

- **Hosting no longer costs you your frame rate.** Whoever ran a room searched all of it for wave arenas every frame, since
  0.3.45: hosting alone in the Abyss went from about 135 to 450 frames a second on the PC it was measured on (issue #21).
- **Bosses keep the health of each new phase.** When your friend's hit brought on the next phase, the health it adds was
  lost, so Grand Mother Silk could be over in seconds. This goes for every enemy whose own script heals it at a hit.
- **Skarrsinger Karmelita is seen by everyone.** Every player but one had her 76 units away, out of sight, all fight. The same
  held other enemies in the wrong place, the Coral Tower's brawlers among them.
- **A boss fights on when the player whose game ran it leaves or dies.** The Coral King jumped off the screen and never came
  down, unbeatable: what holds an enemy to the ground did not go along to the next player's game. Now every enemy's does.
  One taken over in the middle of a move goes on with it, where it could stand still for good (Lace, in her combo).
- **The broken Second Sentinel can be repaired.** Once you had left the room after breaking its glass, nobody could give it
  its heart any more. Saves stuck there work again. The Sentinel resting in the Citadel can be talked to by everyone.
- **Either player can challenge Karmelita.** A challenge by the one who joined did nothing.
- **Act 3's void enemies grow with your group.** With friends in the room they get more health, and more the further your
  needles are upgraded: twice as much for two players with fully upgraded needles. Alone, nothing changes. `/set bosshp`
  sets it along with the bosses'.
- **The screen stops shaking when the enemy dies.** One killed in the middle of a move, as the big skull crabs of the first
  areas in their charge, shook the other players' screens on for up to a minute. Its sounds and effects end with it too.
- **Void enemies have their black particles in every game.** Those that wait switched off, as the Roachkeeper Chef does, had
  none for the player who ran the room.

Everyone needs the same version to play together.

## 0.3.50

- **Your own save is safe when you join a friend from inside it.** Accepting a Steam invite while playing a save of your own,
  then quitting, wrote the host's world over that save. Now it keeps your own game, saved right before you join; if the game
  can't save at that moment you don't join, and it says why. Thanks to Ceplargo (PRs #19 and #20).
- **Joining a friend while you host works.** Your game went on as a host: you stayed in your own world, connected to theirs,
  with your server still running. Now your game is saved, your server closes, and you are in the friend's world.
- **Steam hosts get an Invite friends button,** in the waiting room and on the pause menu. Typing /invite in the chat was the
  only way. With the Steam overlay off, it says so.
- **Charged hits give silk on moving platforms and lifts too.**
- **A money pot smashed by a rock or an enemy pays once.** Each game dropped rosaries of its own, and the shared wallet got
  both.
- **The climb out of the rising lava is won once.** With the friend first at the top, the other game started and ended the
  shared climb over and over until its own lava stopped.

Everyone needs the same version to play together.

## 0.3.49

- **You see every attack of a boss your friend's game runs.** An attack's animation was sent only once: with that bit of data
  lost on the way, the boss kept its last pose and hit you out of nowhere (first Lace, seen by the host). That goes for
  every enemy.
- **No more hits from attacks that are over.** Lost data that came again late could switch an attack back on half a second
  after it had ended, or leave an enemy unseen or not to be hit until it next changed.
- **Lost data is made good almost at once, and in order.** What gets lost on a bad connection now comes with the very next
  bit of data instead of up to half a second later: effects, saves and arenas no longer lag behind or happen the wrong way
  round.
- **An arena that waits for a friend can't be walked through.** Its gates ahead of you are shut while it waits; the way you
  came in stays open.
- **A Bell Beast station or a tube one of you pays for opens for both,** with its bells, floor and map. It stayed shut for
  the other until they came back into the room.
- **A Gloomfly you struggle out of is dead for everyone.** It stayed behind in the other player's game, and could come back
  as a fly that hung still.
- The log now says how good the connection is (ping and lost data), so a report of a fight gone wrong shows it.

Everyone needs the same version to play together.

## 0.3.48

- **A friend far away no longer times out.** With a ping over about 200 ms the host kept sending everything again, more each
  time, until the connection was full: a fight could end it within a minute (issue #18). Matchmaking and Direct IP games.
- **An enemy that is dead stays gone for everyone.** Going back into a room, a bit of data lost on the way could leave enemies
  that were dead for whoever came in first standing on the other player's screen, not to be killed (may be issue #15).
- **The Conductor is stunned when he should be again.** With friends in the fight his health went up but the points where he
  is stunned did not, since the game's 16 December update.
- **The launcher can play an older version.** With one installed, its only button was Update; now there is a Play button next
  to it (issue #18).
- Works on Silksong 1.1.33502 (the 22 December update).

Everyone needs the same version to play together.

## 0.3.47

- **Who is playing, and how good is their connection?** Press F4 for a list of everyone in the game with their ping.
  Thanks to Maronus (PR #16).
- **Joining no longer loses anything.** What the host's game sent while a friend was still loading in could be thrown
  away: the friend stayed off the host's list, or was not shown in the room they were in. That goes for coming back too.
  Thanks to GustavoHenriqueRS (PR #17).
- **An enemy a friend kills stays dead for you,** also when the thing that struck it isn't in your room. Thanks to
  GustavoHenriqueRS (PR #17).
- **Nothing gets mixed up on a bad connection.** When a bit of data was lost on the way, two changes to the shared save
  could arrive the wrong way round: a berry you both took counted twice for one of you, or a change was undone.
- **Joining again after going back to the title** with the multiplayer menu open no longer hangs.
- **More of the Sea of Sorrow is shared.** Levers, breakable walls, pickups, arenas and enemies in many of its rooms were
  saved for one player only: the fort's crane came down for whoever struck its lever, and stayed up for the other.
- **The climb out of the rising lava is one climb.** The lava chases whoever is lowest. Fall in and you are out, watching
  a friend; when one of you makes it to the top, everyone who fell is brought up next to them, with one mask left if the
  fall would have killed them. If you all fall, you all start again at the bottom.
- **One sea for everyone.** The bay's swell and waves, the submersible's sway and the Armada's ships, rings and passing
  fleet are at the same place on every screen, so a friend stands on the deck and not above it.
- **The Blue Angel's grab** no longer leaves her stuck when it kills one of you, and the cocoon can be reached.
- **The boatbug's fishing game** pays each player for their own catch, whoever gets home first.
- **The Pirate Captain's crest** no longer holds whoever closes its message last, and the dead captain is gone for everyone.
- **Void enemies in Act 3 look and fight the same for everyone.** Some ordinary ones were black on a friend's screen.
- **A door behind a waiting boss stays shut** until the fight starts, as the other ways out do.
- **Dying or resting brings back everything it should.** An enemy that came out at that very moment could stop it halfway.
- **Balloons wobble for everyone,** and a friend's swings are as quick as their own while they are on Flea Brew.
- **Chat lines stand above a minigame's counter** instead of on it.

Everyone needs the same version to play together.

## 0.3.46

- **Arenas run on the same waves for everyone.** Each wave starts in every player's game, with the same enemies, and
  the arena opens for all when it is won. That includes boss rooms, a friend who joins or comes back mid-fight, and a
  fight the host leaves. Enemies a friend couldn't see, enemies that wandered off before their wave and arenas that
  never ended are fixed.
- **Nobody gets locked out of a fight.** Wave arenas now wait for every player, as bosses do: the gates stay open and
  the chat tells everyone who is missing. With the host's wait setting off the fight starts at once, and your gates stay
  open until you are in. Any player can set an arena off, not only the host. Come back in the middle of a fight and the
  way in is open.
- **Nobody gets locked in after one, either.** Some ways out open only after a last talk (the Song Knight's, the one in
  the Bay's fort). They now open for everyone when one player has heard it, and Trobbio's stage ends for everyone too.
  The Song Knight's second fight now counts as a boss: it waits for everyone and his health grows with the group.
- **A wiped room starts over.** When nobody is left alive in a room, the next player in gets it fresh. While someone is
  still fighting, a friend who comes back joins that fight. Thanks to Jacobious52 (PR #13).
- **Sea of Sorrow fights hold together.** The kelp crew's fight waits for everyone, starts for everyone and goes on if
  the host leaves. Thanks to Jacobious52 (PR #14).
- **Enemies look the same on both screens.** Enemies taken by the void are black for everyone, and so is what they throw.
  Tinted enemies keep their colour, and those that come in dark brighten together. The void cores that hold enemies
  are shared.
- **The Mist is one maze.** Every player gets the same doors, platforms and traps, so you can walk it together.
- **Lifts, doors and music boxes are shared.** Lifts, steam doors, music boxes and the carriage move for everyone when one
  player sets them off.
- **Traps and crumbling ground go off for everyone.** Crumbling and sinking platforms, trip wires, spike plates, mite
  traps, cages, ambushes and the bank's chests now do the same in every game.
- **Act 3 bosses keep the void's health.** A boss taken by the void has twice the health, but starting the fight with
  friends reset it, so two players met a weaker Last Judge, Skull King, Savage Beastfly, Vampire Gnat or Roachkeeper Chef
  than one player does. The group's extra health now comes on top.
- **Respawning in the room you died in keeps everything shared.** Its traps, crumbling platforms, bench bells, cutscenes
  and vehicles were no longer passed on to friends after such a reload.
- **Nine more boss rooms wait at the arena, not at the room's door:** the Bell Beast, Lace (both fights), the Widow, the
  Phantom, the Clover Dancers, the First Weaver, the Coral King and the Hunter's March trapper started as soon as everyone
  was in the room, and shut their gates on a friend still walking up. Whoever is in first sees who the fight waits for and can move about
  meanwhile, and a friend who touches the shrine, cuts the silk or walks into the trap first starts the fight for everyone.
  A friend still watching the lift come up to Lace is waited for too.
- **The floor over the lava challenge** breaks for everyone.
- **The Steel Servant's rite waits for everyone and is heard once.** It began while a friend was still at the far door,
  behind the rocks its fight brings down, and left whoever heard it out frozen until the host had heard it too.
- **A burning needle shows on its hero.** While a friend's needle burns or is poisoned, you now see the glow, the light and
  the embers around them, not only the colour of each slash.
- **Nobody is left frozen at the pirate captain's crest.** When the host closed the crest's message first, a friend still
  reading it could never move again.
- **Friends aren't torn to pieces on the boat.** Another player's hero was drawn in shreds while riding the Sea of Sorrow's
  boat, and in any other move your game had not shown yet.
- **Fixed:** an error when a lift was unlocked in a friend's game, and enemies mixed up with one another in some rooms.

## 0.3.45

- **See where your friends are.** When another player is off screen or in another room, a small marker at the edge
  of your screen points their way, with their name, in their dress colour. On the map (the quick map and the full
  map) each player has a pin where they really are. The new "Indicators" row on the Multiplayer screen picks Off,
  In-Game, Map or Both (Both by default). Thanks to Maronus for this one (PR #12).
- **Rebind works after earlier rescues.** If you left a room while a friend was still down or watching a fight,
  your game kept thinking they were down. Your next death then skipped the Rebind and sent you straight to a bench.
  Leaving a room now clears it.
- **Gauntlets finish when the host goes to a bench.** If the player running the room died and respawned at a bench
  mid-gauntlet, the other player could kill every enemy and the gauntlet still never ended. Now the waves carry on
  and the arena opens.

## 0.3.44

- **Nexus and Thunderstore downloads.** Nothing changes in the game: 0.3.44 plays like 0.3.43. Nexus now carries
  Silkbound's plugins on their own (install BepInEx 5 from Nexus first, or use the launcher), as other Silksong mods
  ship there, so its download is no longer held back by Nexus's safety checks. The Thunderstore package no longer has
  a zip inside it: the modified SSMP's source code is linked on GitHub instead.

## 0.3.43

- **Linux and the Steam Deck.** Silkbound runs on the game's own Linux version, the one Steam installs on Linux and
  the Steam Deck, and Linux players play with Windows players (Steam or Game Pass) as everyone does, with the invite
  code. The zip carries the Linux loader: unzip it into the game folder and set the game's launch option to
  `./run_bepinex.sh %command%` (INSTALL.txt has the steps, the Steam Deck's too).
- **The launcher on Linux.** `SilkboundLauncher-linux-x64` does what the Windows launcher does: it finds your Steam
  copy, installs and updates Silkbound, and starts the game with it while Steam keeps starting the normal game. It
  opens in your browser, as a window of its own when Chrome, Chromium, Brave or Edge is installed.
- **A hidden Hornet's name tag hides with her.** When the game hides your Hornet (tied up in the Sea of Sorrow's
  opening, at a crest shrine, arriving by boat), her name no longer hangs over the stand-in.

## 0.3.42

- **The Sea of Sorrow's opening plays for everyone.** When one player binds at the chapel shrine in the Bay, the
  pirates' harpoons take every player in the room, and you all wake up together. Before, only the player who bound
  was taken; the other stayed behind.
- **Sea of Sorrow trips take the whole room.** When one player buys a trip from the boatbug on the dock, rows back from
  an island, sets off in the submersible or goes out to the boatbug's fishing game, everyone there goes along and
  arrives together (on the fishing boat you stand side by side).
- **Fishing shows for your friend.** When you cast the Linecaster, the other players see you cast, your lure fly out
  and sit in the water, the line between you, and the reel-in, with its splash, nibbles, bite and the catch on the
  line. Your friend's lure sounds play quieter than your own, and only your own lure shakes your screen, so a bite is
  never mistaken for yours. Your friend also sees the Blue Angel's intro where you hooked it, not at the far edge of
  the room.
- **Your friend sees your needle's element.** Flintslate's fire and Pollip's poison (with the Sea of Sorrow's salt
  too) tint your slashes and burst from them in your friend's game, as in yours; before, they saw a plain needle.
- **A salt death looks like one for your friend**, the Hornet crusted in salt, not an ordinary death.
- **Your dress colour stays on through every crest's moves.** With any crest but the Hunter's, your slashes and the
  crest's own moves flashed Hornet's red and back, on your own screen and your friend's, and so did your own Hornet
  while fishing. A friend who had just come in could also show in your colour instead of theirs until they moved.
- **A hidden Hornet stays hidden for your friend.** When the game swaps your Hornet for a stand-in (a crest shrine,
  the tied-up Hornet, arriving by boat), your friend no longer sees a second Hornet standing next to it.
- **Name tags stack** when players stand close, instead of running into one unreadable word.
- **Tools that change your pose show it.** Tools that play their own pose on Hornet (the Linecaster among them) left
  you standing still in your friend's game.
- **The flea caravan's ride shows in Greymoor and at the Judge's arena too**, not only the first time.
- **A boss's corpse stays for your friend.** After a boss fight the room could reload in the friend's game the moment
  the boss died, taking its corpse with it (the Grey Warrior's, for one).
- **Things that appear mid-room and change at once are shared**, such as an enemy brought out and killed straight
  away; before, that change could stay in one game.

## 0.3.41

- **The Seafarer crest in co-op** ([#11](https://github.com/Dahshan228/silkbound/issues/11)). Your friend now sees
  your Seafarer attacks: slashes, hooks, tears and the heavy tear's rend, the downstab, the dash, Needle Art and the
  alternating bind. Before, wearing it stopped your attacks from reaching the other game and left your old crest's
  look on you there.
- **Every move of your hero shows for your friend.** Animations the mod didn't know by name were never sent (128 of
  them, from sitting and looking around to the Sea of Sorrow's ship escape); they all play in the other game now.
- **Older crests' special moves show too:** the Wanderer's recoil stab and the Architect's charged down slash and
  charged dash.
- **A crest change can't get lost.** On a bad connection the other player could keep seeing your old crest until you
  changed again; it now corrects itself within two seconds.
- **The Pirate Captain's last words on Treasure Island play in both games**, and the Seafarer crest shrine appears for
  both players.
- **The Blue Whale stays in one piece** for the friend: its head stays on its shell, it can be hit where you see it,
  and its face is no longer hidden behind the shell after a dive (thanks Jacobious52).
- Fixes a rare error when grass was brushed by a friend's slash.
- Works on Silksong 1.1.33404 (the 16 December update).

## 0.3.40

- **The Town Assault ends for both players.** Talking to the beaten Pirate Captain now plays his last words in both
  games: the subs leave, the after-battle light comes up and the town calms down on both screens. Before, the town
  stayed under attack in the other game, and a friend who talked to him first was frozen for good.
- **The same background for both.** Random scenery, like the cannon barrage over the town during the assault, is
  rolled by the host and shown the same in every game.
- **More of the Sea of Sorrow's enemies move and look the same on both screens** (their parts' moves, turns and
  effects, water splashes and sounds).
- **No more stuck deaths at zero masks.** A deadly hazard hit could leave a downed friend walking around at zero masks
  on Silksong 1.1 (thanks Jacobious52).
- **Joining a wave arena late** catches you up to the host's wave once, instead of waves piling up or never starting
  (thanks Jacobious52).
- **Your tools stay yours after a rejoin**, empty slots included (thanks Jacobious52).
- **Sea of Sorrow fixes:** the clams open for each player, the Bay Island lab door stays unlocked for both, the DLC's
  music plays in both games, and one player's death no longer silences the other's boss music (thanks Jacobious52).
- **F9 reports** keep working when part of a capture fails, and say more about your hero (thanks Jacobious52).

## 0.3.39

- **The Sea of Sorrow's bosses in co-op.** Blue Angel and the Kelp Pirate Crew (first fight and rematch), the Blue
  Whale, the Town Assault, the Pirate Boss's last fight and the Giant Gull (at the Tavern and at its nest) start
  together, take their extra health for two and end in both games. The Giant Gull also wakes to either player's
  Needolin.
- **Enemies a boss calls in appear for everyone.** The Giant Gull's summoned gulls and the Kelp Pirate Hulk's jellies
  used to show only in the host's game.
- **Enemies keep their posts.** In the host's game, Sea of Sorrow pirates, prawns, gulls and clams kept their start
  points and patrol ranges stuck to themselves, so they could wander off their posts and not find their way back.
- **The Seafarer crest shrines** play in both games, and the crest is unlocked for both.
- **The DLC enemies' new roars, sounds and effects** are shared like the old ones.
- **What belongs to one player stays theirs:** map markers, the lure on your line and where your Boatbug or
  Submersible ride takes you.

## 0.3.38

- **Silksong 1.1 and the Sea of Sorrow DLC.** Silkbound runs on the new game version, and the DLC's areas are shared
  like the rest of the world: their enemies, their saved objects (173 new progress values and 392 levers, breakables
  and pickups) and their battles, pirate ambushes included. The new areas are new to co-op too: if something differs
  between your screens, press F9 there.
- **Crests and crest slots are shared.** A crest one player finds, and a slot either player buys with a Memory Locket,
  is unlocked for both at once; the locket comes out of the shared balance, like every item. A friend who rejoins keeps
  the crests and slots they had (thanks Jacobious52).
- **F9 collects a report from every player's game** at the same moment, so a softlock can be compared side by side
  (thanks Jacobious52).
- **Fixes from a two-player playthrough** (thanks Jacobious52): a wave arena no longer stalls when an enemy flies off
  out of the room; Sister Splinter's entrance spikes no longer block the way in; the Savage Beastfly's entrance stays
  open while everyone gathers; the Skull Tyrant no longer waits in the roof with both players in the room; scenery
  broken in one game no longer blocks the other; benches and the inventory no longer lose their controls; hidden chat
  lets go of the keys.
- **The name above a player reads the right way round** when they face right.
- **Players on different game updates can't join each other.** On an update day one game may update before the
  other; the join screen now says which version the host has, instead of letting two different games share a world. A
  small hotfix that leaves the save the same (Steam and Game Pass can get different ones) still joins.
- **Support on Ko-fi:** a button under Quit Game in the main menu and in the launcher, which now wears the Sea of
  Sorrow's colours.
- **The join screen says why a host refused you** (another game or Silkbound version) instead of "LAN failed,
  retrying Public..." and "Invalid addons".
- **New enemies are shared from the start.** An enemy Silkbound doesn't know yet (a new one from a game update) is
  shared with the same rules as the rest instead of each player's game running its own.
- **A cocoon with no time limit holds still.** It shook the whole time, as if its last seconds had come.
- **A shut exit is a wall.** Walking into an arena exit that waits for your friends turned you back only in name: you
  could keep walking past the room's edge, out of view.
- **A boss beaten in another game while your room was still loading** now reloads as won too (the reload could be lost).

## 0.3.37

- **Rebind has no time limit any more.** A downed player stays in their cocoon until a friend frees them, or until they
  hold Jump to let go (the cocoon says so). Hosts can still set a limit (Rebind Window); a saved 12 seconds, the old
  default, becomes no limit.
- **A boss beaten while you were away stays beaten.** A player who respawned at a bench during a fight and walked back
  after their friend won (the Bell Beast, whose win counts only after its memory) found the boss there and fought it
  again; the room now loads as won.
- **A new game in a slot you played co-op in before starts fresh for everyone.** The old game's co-op data was kept
  when it was short, so a friend who joined from the waiting room continued their old character there and missed the
  opening the host saw.
- **A moss berry knocked down in co-op is one berry.** It dropped in both games and both players could take it.
- **No more walking past a waiting boss.** While a fight waits for everyone to arrive, its arena's other exits stay
  shut for the players already in (the way back stays open), so nobody can slip past the Moss Mother or any other
  boss and skip the fight.

## 0.3.36

- **Invite codes work behind VPNs and mobile or apartment internet.** Joining could be refused when a player's
  connection hid their real address (a VPN, carrier-grade NAT); the matchmaking server now connects you through the
  address your game actually comes from.
- **A friend who arrives late no longer misses a boss start or gets locked out of a wave arena** (thanks
  Jacobious52).
- **19 more things in the world stay the same for everyone:** shortcut walls and gates, grave markers, caravans and
  Arborium's cocoons opened or broken by one player are opened or broken for all.
- **The Scrollkeeper's Lightbearer is the same enemy for both players.** Each game used to make its own, so a
  friend fought a light the host never saw.
- **Clover's lilypad traps are in the same place for everyone and snap in every game.** Each game picked its own
  layout, so the trap lilypad sat somewhere else for each player, and a trap that bit one player only showed in their
  own game.
- **Black-threaded enemies warn everyone before they attack.** In Act 3 they fade to black before their void attack;
  only the host saw it, so a friend got hit with no warning.
- Enemies look the same on both screens when hit or killed: the right hit sparks and death effects (the Coral
  enemies change theirs mid-fight), no extra corpse where the host's game left none, and sprite colours, stopped
  animations and particles as the host's game shows them.
- **Enemies' moving parts move the same for everyone:** barnacle tendrils, swaying cocoons and parts that turn or
  flip now match the host's game, and enemies drawn by a separate sprite (Clover's large dragonflies) play the same
  animation, turning and flying instead of hovering in one pose.
- **The Clover Dancers and the Cogwork Dancers dance the same routine for everyone.** Each game picked their next
  moves on its own, so a friend saw the dancers dive while their own game fired no blades, or blades came out of
  nowhere. The host's game now picks and every game follows, and the fight goes on the same way if the host leaves.
- **The Wisp Pyre Effigy's brazier arms and the Bell Eater's phases play the same for everyone.** In the other
  players' games the effigy's arms stayed dark and never broke, and the Bell Eater's fight stayed in its first phase
  with no ending (the Bell Beast never jumped in).
- **Enemies stand at the same depth for everyone.** Only their place across the screen was shared, so an enemy that
  steps back into the scenery and forward again stayed where the other players' game first had it: the Cogwork
  Dancers fought from far in the background, blurred and dark, on everyone's screen but the host's.
- **What an enemy's move switches on only for the move now switches off for everyone when it ends.** In the other
  players' games a boss's slash hitbox stayed on after its attack (Lace, Lost Lace, Seth, the Splinter Queen), so an
  unseen blade could still hit them, the Cogwork Dancers' second roar left its white rays on for the rest of the
  fight, and a rumble that ends with its move (the Watcher at the Edge digging into the sand) kept shaking their
  screens for good.
- **Rebind with three or more players:** a player who walks into a room after a friend went down there now sees
  their cocoon (and how much time is left) and can free them. A Bind that ends just as a friend's time runs out, or
  after another player already freed them, gives you back your heal instead of wasting it.
- Everyone in a game needs this version.

## 0.3.35

- **Invite codes use Silkbound's own matchmaking server.** Until now they went through the official SSMP's server,
  which its author asked Silkbound to stop using. Nothing changes for you: hosting and joining with a code work as
  before, with no router settings. Everyone in a game needs 0.3.35 for codes to work.
- When the host presses Start, the menu no longer flashes "Disconnected from the host" on Host a Game and Join a
  Game for the few seconds the game takes to load. Nobody was ever disconnected; the menu misread the waiting room
  closing.

## 0.3.34

- **The game's log starts fresh each time you play.** It used to keep every session, so it grew by megabytes each
  time and soon got too big to attach to a bug report. Updating with the launcher fixes it on existing installs too.
- The launcher no longer copies old log folders while installing, which could hold it at 75% for minutes.
- The launcher and the GitHub page use the Silkbound crest as their icon.

## 0.3.33

- **Enemies a friend kills die on your screen too.** A resting Mossgrub killed by the room's host (the player who
  got there first) could stay alive on the other player's screen, and touching it hurt. Its first hit, replayed
  there, stopped the hits after it.
- **A Mossberry can only be taken once.** When one player took a berry, it stayed on the vine for the other, who
  could take it again. Now it's gone for everyone, and so is anything else that only checks whether it's been taken
  when the room loads.
- The launcher shows each release's patch notes in full (wrapped lines were cut off), and only the releases on
  GitHub. With the Game Pass copy picked, it says Xbox launches stay vanilla, not Steam ones.

## 0.3.32

- **The launcher updates itself.** When a release brings a new launcher, it downloads it, checks it, and restarts
  as the new one. Mod updates still take one press of Update.
- **Silkbound's SSMP has its own plugin id.** It no longer mixes with the official SSMP: with both installed, the
  official one runs and Silkbound stays off (the BepInEx log says why). SSMP addons from Thunderstore no longer load
  against Silkbound's copy.
- The release zip's paths use `/`, so mod managers and other unzip tools read its folders.

## 0.3.31

- **Grab enemies catch your friend too.** Enemies that grab (Gloomsacs' flies, Aqueduct barnacles, Rosary
  thieves and the rest) only ever caught the host: their grab asks the game's own hero. Now one goes to the player it
  picks, so it grabs, holds and chews whoever it went for, and comes back once it picks someone else. Everyone sees
  the grab. Kills, coins and the room's save count once.
- **More enemies shared.** Gloomflies from their cocoons and the Maestro's Tinies are the same enemies on
  every screen (each game made its own before), and more enemies move, face and aim at the player they picked.
- **Enemies look and sound the same for your friend.** A friend's copy of an enemy now shows its flashes,
  colours, lighting, fades, particles and draw order, and plays its sounds and songs (some were only seen or heard
  in the host's game).

## 0.3.30

- **Rebind: free a downed friend with your Bind.** A player who runs out of masks with a friend up in
  the same room is not dead yet: they are bound in their cocoon where they fell (on safe ground after spikes or a pit),
  and the friend frees them by Binding at it before it fades (12 seconds); a soft ring around the cocoon shows how
  close to stand, brightening once you are in reach. That Bind costs the friend its silk and time
  as always, but its healing goes to the downed friend (at least one mask). Once per player per boss fight, or per room
  visit outside one. No rescue (the window ends, the friend leaves or goes down too) is the death as before: the
  boss-fight watch, or waking at the bench. The host can turn it off or change the window and the rescues per fight.
- **The invite code kept private.** The Waiting Room hides the code until Show code is on, and pressing it
  copies it, so it never shows on a stream; the host's pause menu has it too, for anyone who joins later. It is no
  longer posted in the chat.
- **Refights wait for everyone.** A boss someone woke and then left (Grey Warrior, the Coral Drillers, the
  Skull King) starts its refight as a co-op fight again: it waits for everyone, is scaled for two, and a player who
  goes down watches.

## 0.3.29

- **Hosting with a controller.** After Host, a controller or the keyboard picks a save slot (before, only a
  mouse click did) and Back on the slots returns to Host a Game. Backing out of the slots also closes the lobby that
  Host made, so Host works again instead of saying "Failed to create lobby".

## 0.3.28

- **A multiplayer menu in the game's own style.** Everything after Start Multiplayer is built from the
  game's own menu screens (its title, ornaments, rows, cursors, sounds and fades, and a controller works as in the
  game's Options): Multiplayer (your name and dress), Host a Game, Join a Game, Public Games, Join by IP and the
  Waiting Room, which shows the invite code to read out or copy. The old panel is kept, laid out right at every
  screen size, in case a game update moves the pieces the menu is made of.

## 0.3.27

- **Coins from the world for everyone.** Rosaries and shell shards from a cache, a deposit or a pot one of
  you breaks now fly out on every screen in the room, and whoever touches one first gets it (once).
- **Enemies that come back.** An enemy the game brings back after it falls (the husks in the Conductor's
  arena) now comes back for every player; before, it returned for the host only, invisible to the others. An enemy a
  friend has worn down keeps that damage when the host leaves the room (it healed back to full for the friend).
- **The same world for everyone.** The desert's dust storms and other world rumbles (their screen shake, the
  heavy wind) come at the same moment for every player; a friend in the wind looks windblown on your screen; an
  enemy's "Speak" prompt goes away for everyone when its fight starts (Seth); Tormented Trobbio's death (his
  explosions, his fall and sinking away) plays for every player; Trobbio's stage flares burst in the same places for
  everyone, and a boss's trail (Tormented Trobbio's tornado pops) comes once, not twice, after it turns at a wall; Lost Lace's arena intro (its silk, her emerge, the title) plays for every player; the Blue Assistant's
  lifeblood shots and more of the bosses' moving parts show for every player.
- **Grand Mother Silk together.** Whoever takes her challenge, her intro plays on both screens and the fight
  starts for both (a friend's challenge used to start nothing for the host). Her needles, spike floors, rubble,
  silk strands, long hair and background break are the same on every screen, and her spikes hurt every player. Her
  death plays for both of you, and either player's bind carries it on in both games (the same for the Widow's final
  bind and the Phantom's parry).
- **Act 3's last bosses wait for you and are scaled for two.** Lost Lace, Grand Mother Silk, Abyss Mass and
  the Bell Eater now wait until both of you are in, get the health (and phase points) for two players, and a player
  who goes down watches until the boss is beaten, as every other boss does. None of them saves a "beaten" flag, so
  each fight ends at the boss's own end (Lost Lace's last death, Grand Mother Silk's final hit).
- **Black-threaded enemies the same for everyone.** Which of Act 3's enemies are black-threaded is now
  the same on every screen (each game picked its own at random, so a friend could face an ordinary enemy that was
  threaded, with double health, for the host), and one turns when any of you comes near. Their void attacks (Garmond's
  machine gun among them) show and hit on every screen at the same moment and aim at whoever is nearest; before, a
  friend never saw the host's enemies use them, and saw attacks of their own that the host never did.

## 0.3.26

- **Boss fixes.** The Coral Drillers: a friend's hits on either driller count, a friend can land the
  finishing hits, the arena opens for everyone after the win, and their faster second phase comes at the right point
  for two players. An enemy taken over when the host leaves the room keeps every part you saw (a Dock Worker no
  longer goes quiet). A friend sees a boss's real health from the start (the Cogwork Dancers showed a friend 110
  more than the host all fight).
- **Act 3 together.** Loading into Act 3 no longer drops both players a few seconds after the opening. Each
  player wakes with their own bind (Cast), as in the game. The First Weaver waits for both of you and is scaled for
  two; Act 3's bosses were fought in co-op on a test save (Lost Lace, Grand Mother Silk, Pinstress, Bell Eater, Abyss
  Mass, the Song Knight's second room).

## 0.3.25

- **Playtest fixes.** A hidden area a friend walks into no longer blacks out your screen; a friend's
  weaver shrine no longer leaves you unable to move; a spool piece, a placed item or a silk heart two players take at
  once counts once; the inventory no longer pauses the world; enemies no longer turn invisible (still hitting) when
  one of you leaves the room mid-fight.
- **See each other.** A friend who takes a hit flashes red, and each player can pick a dress colour (the
  Dress button on the multiplayer screen) that everyone sees.

## 0.3.24

- **A shared economy.** One wallet for rosaries and shell shards. An enemy's drop shows the same coins on
  every screen, and a coin one player picks up disappears for everyone and pays once. Quest money is paid once, shops
  and items are shared, and each player keeps their own crest and equipped tools. A money tool (the thief's charm, the
  bone necklace) counts for whoever lands the kill. A death puts the wallet into a cocoon every player sees and anyone
  can break; a second death before it is broken keeps the first's money in it.

## 0.3.23.x (the first changes after Silksong Together 0.3.23)

- **Waiting room.** The host picks the save and waits on the multiplayer menu, with everyone who has joined listed,
  until they press Start. Then every player's game starts at the same moment. Someone who joins later, or reconnects
  after a drop, goes straight in.
- **A new game together.** Starting a new save from the waiting room plays the opening for everyone, together.
- **Shared cutscenes.** When you are in the same cutscene, a skip by anyone skips it for everyone in it. A cutscene in
  several parts, like the opening, skips one part per press, as in the game alone.
- **Safer saves.** A player dropped while waiting is never sent through the game's save-on-quit, and a friend's game
  never deletes the backups of its own save slots.
