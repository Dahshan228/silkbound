using System.Collections.Generic;
using System.Linq;

namespace BossRule;

/// <summary>(0.3.47) What a <see cref="LavaNews"/> says: its player is out, is out and ready for a restart, or the scene
/// host's lava is at a height.</summary>
internal enum LavaKind : byte { Out, Ready, Height }

/// <summary>(0.3.47) Who is still in a shared lava climb (<see cref="LavaClimb"/>). This game's player is <see cref="Self"/>.</summary>
internal sealed class LavaClimbRule {
    /// <summary>This game's player: no other player's id is that high (SSMP hands them out from 0).</summary>
    public const ushort Self = ushort.MaxValue;

    private readonly HashSet<ushort> _climbers;
    private readonly HashSet<ushort> _out = [];
    private readonly HashSet<ushort> _ready = [];

    /// <param name="others">The other players in the room as the lava starts: one who comes in later, by the door at the
    /// top, is no climber.</param>
    public LavaClimbRule(IEnumerable<ushort> others) => _climbers = [Self, .. others];

    public IEnumerable<ushort> Others => _climbers.Where(id => id != Self);
    public bool Shared => _climbers.Count > 1;
    public bool IsOut(ushort id) => _out.Contains(id);
    public bool AllOut => _climbers.All(_out.Contains);

    /// <summary>Everyone fell and is done falling: all start again at the bottom.</summary>
    public bool Restarts => _climbers.All(_ready.Contains);

    /// <summary>Whether another player is still climbing.</summary>
    public bool FriendClimbs => Others.Any(id => !_out.Contains(id));

    public void Out(ushort id) {
        if (_climbers.Contains(id)) _out.Add(id);
    }

    public void Ready(ushort id) {
        Out(id);
        if (_climbers.Contains(id)) _ready.Add(id);
    }

    public void Gone(ushort id) {
        _climbers.Remove(id);
        _out.Remove(id);
        _ready.Remove(id);
    }

    public void Restart() {
        _out.Clear();
        _ready.Clear();
    }

    /// <summary>How high the lowest player still climbing is, whom the lava is after (null: no one's left).</summary>
    public float? Lowest(IEnumerable<(ushort Id, float Y)> places) =>
        places.Where(p => _climbers.Contains(p.Id) && !_out.Contains(p.Id)).Select(p => (float?) p.Y).Min();
}
