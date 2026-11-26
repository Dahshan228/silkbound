using System.Collections.Generic;
using System.Linq;

namespace BossRule;

/// <summary>
/// (Silkbound 0.3.27) A cutscene's step that waits for a player's bind, parry or Needolin (Grand Mother Silk's Ready 1-4,
/// the Widow's final bind, the Phantom's parry) is taken by whichever player presses: the game whose FSM left that state
/// on its player's press tells the others the step (from, to), and a game whose FSM is in that same state takes it too.
/// Before, only the run's leader could press on (a follower's press moved its own game alone), and a step the run had
/// passed once (her binds' Ready 2 again after Bind Burst 2) was never followed a second time. A release or a timer
/// (the Needolin's let go: isNotPressed CANCEL) is no press, so a player who does nothing never ends another's.
/// </summary>
internal static class CutscenePress {
    /// <summary>The listeners whose press is a bind, a parry or the Needolin.</summary>
    public static readonly IReadOnlyCollection<string> ListenerTypes = new[] {
        "ListenForCast", "ListenForQuickCast", "ListenForQuickCastV2", "ListenForDreamNail"
    };

    /// <summary>The listeners' events that are a press (not a release or a not-pressed).</summary>
    public static readonly IReadOnlyCollection<string> PressFields = new[] { "wasPressed", "isPressed" };

    private const char Separator = '\n';

    /// <summary>A step as a cutscene state packet's state (sequence 0 marks it a press).</summary>
    public static string Encode(string from, string to) => from + Separator + to;

    /// <summary>A press packet's step, or null for one that is not.</summary>
    public static (string From, string To)? Decode(string state) {
        var cut = state.IndexOf(Separator);
        return cut <= 0 || cut == state.Length - 1 ? null : (state.Substring(0, cut), state.Substring(cut + 1));
    }

    /// <summary>Whether the event that left a state is one of its listeners' press events.</summary>
    public static bool IsPress(string? eventName, IEnumerable<string> pressEvents) =>
        !string.IsNullOrEmpty(eventName) && pressEvents.Contains(eventName);

    /// <summary>Whether another game's step moves this game's FSM, now in <paramref name="current"/>.</summary>
    public static bool Moves((string From, string To) step, string current) => current == step.From && step.To != current;
}
