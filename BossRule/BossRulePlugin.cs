using System.IO;
using BepInEx;
using HarmonyLib;
using HutongGames.PlayMaker;
using SSMP.Api.Client;
using SSMP.Api.Server;

namespace BossRule;

/// <summary>
/// Bosses wait until every player is in the arena; a player who dies in a boss fight watches until it is won or
/// everyone is down. Registers BossRule's SSMP client and server add-ons, which every player must have.
/// </summary>
[BepInPlugin("bossrule", "BossRule", BossRulePlugin.Version)]
[BepInDependency(SSMP.SSMPPlugin.Id)]
public class BossRulePlugin : BaseUnityPlugin {
    /// <summary>
    /// The co-op zip's version (make_release.py builds no other), sent as BossRule's add-on version at login: SSMP's
    /// server refuses a friend whose version differs, since synced values travel as positions in a list built into
    /// the mod.
    /// </summary>
    internal const string Version = "0.3.54";

    private BossRuleClientAddon? _client;

    private void Awake() {
        var folder = Path.GetDirectoryName(Info.Location)!;
        var catalog = Path.Combine(folder, "bosses.json");
        var bosses = File.Exists(catalog) ? BossCatalog.Load(File.ReadAllText(catalog)) : [];
        var cutsceneCatalog = Path.Combine(folder, "cutscenes.json");
        var cutscenes = File.Exists(cutsceneCatalog) ? CutsceneCatalog.Load(File.ReadAllText(cutsceneCatalog)) : [];
        _client = new BossRuleClientAddon(bosses, cutscenes);
        ClientAddon.RegisterAddon(_client);
        ServerAddon.RegisterAddon(new BossRuleServerAddon());
        ClientAddon.RegisterAddon(new GameVersionClientAddon());
        ServerAddon.RegisterAddon(new GameVersionServerAddon());
        Marks.Init(Config, Logger, folder);
        IndicatorMenu.Init(Config);
        PlayerList.Init(Config);

        var harmony = new Harmony("bossrule");
        IndicatorMenu.Apply(harmony);
        TeammateMapIcons.Apply(harmony);
        if (AccessTools.TypeByName("TagDamager") is { } tag &&
            AccessTools.Method(tag, "OnTriggerEnter2D") is { } enter)
            harmony.Patch(enter, prefix: new HarmonyMethod(typeof(ArenaWaves), nameof(ArenaWaves.AllowCrewTag)));
        harmony.Patch(AccessTools.Method(typeof(GameManager), nameof(GameManager.SkipCutscene)),
            prefix: new HarmonyMethod(typeof(SharedSkips), nameof(SharedSkips.SkipPrefix)));
        harmony.Patch(AccessTools.Method(typeof(Fsm), nameof(Fsm.ProcessEvent), [typeof(FsmEvent), typeof(FsmEventData)]),
            prefix: new HarmonyMethod(typeof(StartGate), nameof(StartGate.ProcessEventPrefix)));
        harmony.Patch(AccessTools.Method(typeof(Fsm), nameof(Fsm.ProcessEvent), [typeof(FsmEvent), typeof(FsmEventData)]),
            prefix: new HarmonyMethod(typeof(ArenaHold), nameof(ArenaHold.ProcessEventPrefix)));
        harmony.Patch(AccessTools.Method(typeof(BattleScene), "Awake"),
            postfix: new HarmonyMethod(typeof(ArenaWaves), nameof(ArenaWaves.RememberSpawns)));
        harmony.Patch(AccessTools.Method(typeof(BattleScene), nameof(BattleScene.StartBattle)),
            prefix: new HarmonyMethod(typeof(StartGate), nameof(StartGate.StartBattlePrefix)));
        harmony.Patch(AccessTools.Method(typeof(HutongGames.PlayMaker.Actions.Tk2dPlayAnimationWait), "OnEnter"),
            postfix: new HarmonyMethod(typeof(CutsceneFollower), nameof(CutsceneFollower.CopyClipWaitPostfix)));
        harmony.Patch(AccessTools.PropertyGetter(typeof(HutongGames.PlayMaker.Actions.GetIsCrestUnlocked), "IsTrue"),
            postfix: new HarmonyMethod(typeof(CutsceneFollower), nameof(CutsceneFollower.CrestUnlockedPostfix)));
        harmony.Patch(AccessTools.Method(typeof(BattleScene), nameof(BattleScene.DoEndBattle)),
            prefix: new HarmonyMethod(typeof(ArenaWins), nameof(ArenaWins.EndPrefix)));
        harmony.Patch(AccessTools.Method(typeof(BattleScene), nameof(BattleScene.StartBattle)),
            prefix: new HarmonyMethod(typeof(ArenaWaves), nameof(ArenaWaves.StartBattlePrefix)),
            postfix: new HarmonyMethod(typeof(ArenaWaves), nameof(ArenaWaves.StartBattlePostfix)));
        harmony.Patch(AccessTools.Method(typeof(BattleScene), nameof(BattleScene.LockInBattle)),
            prefix: new HarmonyMethod(typeof(ArenaWaves), nameof(ArenaWaves.LockInPrefix)));
        harmony.Patch(AccessTools.Method(typeof(BattleScene), "StartWave"),
            prefix: new HarmonyMethod(typeof(ArenaWaves), nameof(ArenaWaves.StartWavePrefix)));
        harmony.Patch(AccessTools.Method(typeof(BattleWave), nameof(BattleWave.WaveStarted)),
            postfix: new HarmonyMethod(typeof(ArenaWaves), nameof(ArenaWaves.WaveStartedPostfix)));
        harmony.Patch(AccessTools.Method(typeof(BattleScene), nameof(BattleScene.WaveEnd)),
            prefix: new HarmonyMethod(typeof(ArenaWaves), nameof(ArenaWaves.WaveEndPrefix)));
        harmony.Patch(AccessTools.Method(typeof(HutongGames.PlayMaker.Actions.Trigger2dEvent),
                nameof(HutongGames.PlayMaker.Actions.Trigger2dEvent.DoTriggerStay2D)),
            prefix: new HarmonyMethod(typeof(GroundBells), nameof(GroundBells.TriggerStayPrefix)));
        harmony.Patch(AccessTools.Method(typeof(HutongGames.PlayMaker.Actions.SendEventByName),
                nameof(HutongGames.PlayMaker.Actions.SendEventByName.OnEnter)),
            postfix: new HarmonyMethod(typeof(MultiHits), nameof(MultiHits.SentPostfix)));
        harmony.Patch(AccessTools.Method(typeof(PlayMakerFSM), "OnEnable"),
            postfix: new HarmonyMethod(typeof(TrapFollow), nameof(TrapFollow.EnabledPostfix)));
        harmony.Patch(AccessTools.Method(typeof(PlayMakerFSM), "OnDisable"),
            prefix: new HarmonyMethod(typeof(TrapFollow), nameof(TrapFollow.DisablePrefix)));
        harmony.Patch(AccessTools.Method(typeof(HutongGames.PlayMaker.Actions.Wait), "OnUpdate"),
            prefix: new HarmonyMethod(typeof(TrapFollow), nameof(TrapFollow.WaitPrefix)));
        harmony.Patch(AccessTools.Method(typeof(ActivateChildrenOnContact), "OnTriggerEnter2D"),
            postfix: new HarmonyMethod(typeof(ContactFollow), nameof(ContactFollow.EnterPostfix)));
        harmony.Patch(AccessTools.Method(typeof(BellShrineGateLock), nameof(BellShrineGateLock.StartedPlaying)),
            postfix: new HarmonyMethod(typeof(DoorBells), nameof(DoorBells.StartedPostfix)));
        harmony.Patch(AccessTools.Method(typeof(BellShrineGateLock), nameof(BellShrineGateLock.StoppedPlaying)),
            postfix: new HarmonyMethod(typeof(DoorBells), nameof(DoorBells.StoppedPostfix)));
        harmony.Patch(AccessTools.Method(typeof(HeroController), "Die"),
            prefix: new HarmonyMethod(typeof(Spectate), nameof(Spectate.DiePrefix)));
        harmony.Patch(AccessTools.Method(typeof(HeroController), "DoSpecialDamage"),
            prefix: new HarmonyMethod(typeof(Spectate), nameof(Spectate.SpecialDamagePrefix)));
        harmony.Patch(AccessTools.Method(typeof(HeroController), "DieFromHazard"),
            prefix: new HarmonyMethod(typeof(LavaClimb), nameof(LavaClimb.HazardPrefix)));
        // (Rebind) a hazard's down sits on safe ground; a Bind at a downed friend's cocoon heals them, not the binder
        harmony.Patch(AccessTools.Method(typeof(HeroController), nameof(HeroController.TakeDamage)),
            prefix: new HarmonyMethod(typeof(Rebind), nameof(Rebind.TakeDamagePrefix)));
        harmony.Patch(AccessTools.Method(typeof(HeroController), nameof(HeroController.WillDamageCauseDeath)),
            postfix: new HarmonyMethod(typeof(Rebind), nameof(Rebind.WillDamageCauseDeathPostfix)));
        harmony.Patch(AccessTools.Method(typeof(HeroController), nameof(HeroController.AddHealth)),
            prefix: new HarmonyMethod(typeof(Rebind), nameof(Rebind.AddHealthPrefix)));
        harmony.Patch(AccessTools.Method(typeof(HeroController), nameof(HeroController.BindCompleted)),
            postfix: new HarmonyMethod(typeof(Rebind), nameof(Rebind.BindCompletedPostfix)));
        // The game heads for the main menu (the player's quit, or SSMP after a lost connection): a watcher does not die
        harmony.Patch(AccessTools.Method(typeof(UIManager), nameof(UIManager.ReturnToMainMenu)),
            prefix: new HarmonyMethod(typeof(Spectate), nameof(Spectate.LeavingPrefix)));
        harmony.Patch(AccessTools.Method(typeof(GameManager), nameof(GameManager.ReturnToMainMenu)),
            prefix: new HarmonyMethod(typeof(Spectate), nameof(Spectate.LeavingPrefix)));
        harmony.Patch(AccessTools.Method(typeof(HutongGames.PlayMaker.Actions.RespondToCurrencyCounterEvents), "OnEnter"),
            postfix: new HarmonyMethod(typeof(NothingPaid), nameof(NothingPaid.WaitPostfix)));
        foreach (var award in new[] { nameof(AchievementHandler.AwardAchievementToPlayer), nameof(AchievementHandler.QueueAchievement) })
            harmony.Patch(AccessTools.Method(typeof(AchievementHandler), award),
                prefix: new HarmonyMethod(typeof(SharedAchievements), nameof(SharedAchievements.AwardPrefix)));
        harmony.Patch(AccessTools.Method(typeof(AchievementHandler), nameof(AchievementHandler.QueueAchievementProgress)),
            prefix: new HarmonyMethod(typeof(SharedAchievements), nameof(SharedAchievements.ProgressPrefix)));
        harmony.Patch(AccessTools.Method(typeof(CollectableItemPickup), nameof(CollectableItemPickup.SetItem)),
            postfix: new HarmonyMethod(typeof(DropShare), nameof(DropShare.SetItemPostfix)));
        harmony.Patch(AccessTools.Method(typeof(PersistentEnemyItemDrop), "DropItem"),
            postfix: new HarmonyMethod(typeof(DropShare), nameof(DropShare.DropItemPostfix)));
        RoomSwitches.Patch(harmony);
        SharedRooms.Patch(harmony);
        SharedSea.Patch(harmony);
        SharedShips.Patch(harmony);
        harmony.Patch(AccessTools.Method(typeof(PlayAudioEventBase), nameof(PlayAudioEventBase.OnEnter)),
            postfix: new HarmonyMethod(typeof(TollFollow), nameof(TollFollow.AudioPostfix)));
        harmony.Patch(AccessTools.Method(typeof(FsmState), nameof(FsmState.OnEnter)),
            prefix: new HarmonyMethod(typeof(GreetingFollow), nameof(GreetingFollow.EnterPrefix)));
        harmony.Patch(AccessTools.Method(typeof(FsmState), nameof(FsmState.OnEnter)),
            prefix: new HarmonyMethod(typeof(FightFollow), nameof(FightFollow.EnterPrefix)));
        harmony.Patch(AccessTools.Method(typeof(FsmState), nameof(FsmState.OnEnter)),
            prefix: new HarmonyMethod(typeof(Spectate), nameof(Spectate.EnterPrefix)));
        harmony.Patch(AccessTools.Method(typeof(FsmState), nameof(FsmState.OnEnter)),
            prefix: new HarmonyMethod(typeof(Conductors), nameof(Conductors.EnterPrefix)),
            postfix: new HarmonyMethod(typeof(Conductors), nameof(Conductors.EnterPostfix)));
        harmony.Patch(AccessTools.Method(typeof(TransitionPoint), "TryDoTransition"),
            prefix: new HarmonyMethod(typeof(StartGate), nameof(StartGate.TryDoTransitionPrefix)));
        harmony.Patch(AccessTools.Method(typeof(TransitionPoint), nameof(TransitionPoint.Interact)),
            prefix: new HarmonyMethod(typeof(StartGate), nameof(StartGate.InteractPrefix)));
        harmony.Patch(AccessTools.Method(typeof(Fsm), "DoTransition"),
            prefix: new HarmonyMethod(typeof(Conductors), nameof(Conductors.TransitionPrefix)));
        harmony.Patch(AccessTools.Method(typeof(Fsm), nameof(Fsm.SwitchState)),
            prefix: new HarmonyMethod(typeof(Conductors), nameof(Conductors.SwitchPrefix)));
        foreach (var onEnter in FightFollow.Watched()) {
            harmony.Patch(onEnter, prefix: new HarmonyMethod(typeof(FightFollow), nameof(FightFollow.ActionPrefix)));
        }
        harmony.Patch(AccessTools.Method(typeof(ObjectPool), nameof(ObjectPool.Spawn),
                [typeof(UnityEngine.GameObject), typeof(UnityEngine.Transform), typeof(UnityEngine.Vector3), typeof(UnityEngine.Quaternion), typeof(bool)]),
            postfix: new HarmonyMethod(typeof(FightFollow), nameof(FightFollow.SpawnPostfix)));
        harmony.Patch(AccessTools.Method(typeof(HutongGames.PlayMaker.Actions.AudioPlayRandomVoiceFromTableV2), "OnEnter"),
            prefix: new HarmonyMethod(typeof(FightFollow), nameof(FightFollow.VoicePrefix)),
            postfix: new HarmonyMethod(typeof(FightFollow), nameof(FightFollow.VoicePostfix)));
        harmony.Patch(AccessTools.Method(typeof(NPCSpeakingAudio), "PlayVoice",
                [typeof(RandomAudioClipTable), typeof(UnityEngine.Vector3), typeof(UnityEngine.AudioSource), typeof(NPCSpeakingAudio)]),
            prefix: new HarmonyMethod(typeof(GreetingFollow), nameof(GreetingFollow.VoicePrefix)));
        harmony.Patch(AccessTools.Method(typeof(Remasker), "OnAlphaChanged"),
            postfix: new HarmonyMethod(typeof(HiddenAreas), nameof(HiddenAreas.AlphaChangedPostfix)));
        DialogueHooks.Apply(harmony);
        SharedCoins.Apply(harmony);
        WorldRumbles.Apply(harmony);
        harmony.Patch(AccessTools.Method(typeof(ActivateRandomChildrenTimer), "Routine"),
            prefix: new HarmonyMethod(typeof(RandomChildren), nameof(RandomChildren.RoutinePrefix)));
        // (0.3.41) a copied slash is gone after its swing; grass it touched in its last frame reacts a frame later
        // (GrassWind.DelayReact) to the gone collider, which threw: no reaction then (the game's slashes are never gone)
        harmony.Patch(AccessTools.Method(typeof(GrassBehaviour), nameof(GrassBehaviour.WindReact)),
            prefix: new HarmonyMethod(typeof(BossRulePlugin), nameof(GoneColliderPrefix)));
        SharedCocoon.Apply(harmony);
        DialogueOverlay.Make();
        // SSMP's two copy dispatchers: a mark's record has the last 10 s of copied actions
        var ssmp = typeof(ClientAddon).Assembly;
        var dispatchers = ssmp.GetType("SSMP.Game.Client.Entity.Action.EntityFsmActions", true);
        var data = ssmp.GetType("SSMP.Networking.Packet.Data.EntityNetworkData", true);
        harmony.Patch(AccessTools.Method(dispatchers, "GetNetworkDataFromAction", [data, typeof(FsmStateAction)]),
            postfix: new HarmonyMethod(typeof(Marks), nameof(Marks.SentPostfix)));
        harmony.Patch(AccessTools.Method(dispatchers, "ApplyNetworkDataFromAction", [data, typeof(FsmStateAction)]),
            prefix: new HarmonyMethod(typeof(Marks), nameof(Marks.AppliedPrefix)));

        Logger.LogInfo($"BossRule loaded, {bosses.Count} bosses and {cutscenes.Count} cutscenes in the catalogs");
        // last: patching a method compiles it anew, and a small one it calls goes into it for good if that is not patched
        // yet. ActivateRandomChildrenTimer.OnEnable had its Routine so: RandomChildren's prefix never ran, and the friend's
        // timer started over every second, its impacts off again before they shook
        foreach (var (kind, comesOut) in new[] {
                     (typeof(BattleScene), "Awake"), (typeof(Remasker), "Awake"), (typeof(Unmasker), "OnEnable"),
                     (typeof(ActivateRandomChildrenTimer), "OnEnable")
                 }) {
            harmony.Patch(AccessTools.Method(kind, comesOut),
                postfix: new HarmonyMethod(typeof(RoomObjects), nameof(RoomObjects.Came)));
        }

        harmony.Patch(AccessTools.Method(typeof(PlayMakerFSM), "Awake"),
            postfix: new HarmonyMethod(typeof(RoomObjects), nameof(RoomObjects.FsmCame)));
    }

    private void Update() {
        MultiHits.Frames.Add(UnityEngine.Time.unscaledTime, UnityEngine.Time.unscaledDeltaTime); // (coop, 0.3.23) a catch's freeze
        _client?.Tick();
        if (_client?.Connected == true) CaravanRespawn.Tick();
        if (_client?.Connected == true) SharedReports.Tick();
        Marks.Tick(_client?.Connected == true);
        if (_client?.Connected == true) SharedSkips.Tick();
        QuestRewards.Tick();
        SharedCocoon.Tick(_client?.Connected == true);
        GreetingFollow.Tick();
        FightFollow.Tick();
    }

    private static bool GoneColliderPrefix(UnityEngine.Collider2D collision) => collision;
}
