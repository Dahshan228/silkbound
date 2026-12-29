namespace SSMP.Game.Client.Entity;

/// <summary>
/// (0.3.52) How fast an enemy's copy moves, for its effects that come by the distance flown (Entity.MoveEffects). The
/// original's go by its body's speed, which a jump to another place does not change. The copy's went by its change of
/// place, so each jump (a connection catching up, an enemy that comes back elsewhere) drew a whole line of them: the
/// Moorwing shed many more feathers in the friend's game. Unity-free, so it is tested without the game.
/// </summary>
internal static class CopyEffectSpeed {
    /// <summary>The square of a step that is a jump: PredictiveInterpolation snaps from here on.</summary>
    private const float JumpSquared = 16f;

    /// <summary>The speed a step in one frame makes; none for a jump, or while no time passes.</summary>
    public static (float X, float Y) Of(float stepX, float stepY, float deltaTime) =>
        deltaTime <= 0f || !(stepX * stepX + stepY * stepY < JumpSquared) ? (0f, 0f) : (stepX / deltaTime, stepY / deltaTime);
}
