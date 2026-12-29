using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// Enum for data types.
/// </summary>
[JsonConverter(typeof(StringEnumConverter))]
internal enum EntityComponentType : ushort {
    Fsm = 0,
    Death,
    Invincibility,
    Rotation,
    Collider,
    DamageHero,
    MeshRenderer,
    Velocity,
    GravityScale,
    ZPosition,
    Climber,
    EnemySpawner,
    ChildrenActivation,
    SpriteRenderer,
    ChallengePrompt,
    Music,
    DreamPlatform,
    HazardRespawn,
    Health,
    Thrown,
    AudioLoop,
    /// <summary>(coop) An enemy's layer, kept for a take-over (<see cref="LayerComponent"/>).</summary>
    Layer,
    Flock,
    ChildAnimation,
    /// <summary>(coop) An enemy's children's places within it (<see cref="ChildPlacesComponent"/>).</summary>
    ChildPlaces,
    /// <summary>(coop) An enemy's body box (<see cref="BodyBoxComponent"/>).</summary>
    BodyBox,
    /// <summary>(coop) A walking enemy's alert just played in the scene host's game (<see cref="StartleSound"/>).</summary>
    Startle,
    /// <summary>(coop) A walking enemy's walker fired OnWalking or OnRunning in the scene host's game
    /// (<see cref="WalkEvents"/>).</summary>
    WalkEvent,
    /// <summary>(coop) A bone segment an enemy began or stopped touching in the scene host's game (CopyPresses).</summary>
    BonePress,
    /// <summary>(coop) The scene host's enemy showed its block of a world object's hit (<see cref="BlockedHits"/>).</summary>
    BlockedHit,
    /// <summary>(Silkbound 0.3.27) An enemy's interaction prompts on or off (<see cref="InteractablesComponent"/>).</summary>
    Interactables,
    /// <summary>(Silkbound 0.3.27) A black-threaded enemy's attack or its cancel (<see cref="BlackThreadAttackComponent"/>).</summary>
    BlackThreadAttack,
    /// <summary>
    /// (Silkbound) Who runs the entity: a runner's request to the server (ushort: the player, or
    /// <see cref="SSMP.Game.Server.EntityRunners.SceneHost"/>), and the server's answer to each game (byte kind, ushort
    /// runner, uint epoch).
    /// </summary>
    Runner,
    /// <summary>(Silkbound) Whether the hero of the game that runs a grab enemy is held (bool; GrabHandover.StartsOver).</summary>
    RunnerHeld,
    WhalePose,
    CrewCombat,
    /// <summary>(Silkbound) The colour an enemy's sprite has settled on (<see cref="TintComponent"/>).</summary>
    Tint,
    /// <summary>(0.3.52) Which of an enemy's looping particle effects are on (<see cref="LoopingEffectsComponent"/>).</summary>
    LoopingEffects
}
