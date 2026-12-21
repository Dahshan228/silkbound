using BepInEx.Configuration;
using HarmonyLib;
using SSMP.Ui.GameMenu;

namespace BossRule;

/// <summary>Which teammate indicators show: neither, the off-screen markers, the in-map pins, or both.</summary>
internal enum IndicatorMode {
    Off,
    InGame,
    Map,
    Both
}

/// <summary>
/// (Silkbound) The "Indicators" row on Silkbound's multiplayer menu: Off / In-Game / Map / Both, whether the off-screen
/// teammate markers and the in-map teammate pins show. It is kept in BepInEx's config, so it survives a restart, and it
/// is added through the game screen's own AddChoice right below the "Dress" row, so it is native in every way (font,
/// spacing, navigation, sound).
/// </summary>
internal static class IndicatorMenu {
    private const string Label = "Indicators";
    private const string Dress = "Dress";
    private const string Multiplayer = "Multiplayer";

    private static ConfigEntry<IndicatorMode>? _mode;

    /// <summary>The chosen mode (Both before the config is read).</summary>
    public static IndicatorMode Mode {
        get => _mode?.Value ?? IndicatorMode.Both;
        set {
            if (_mode != null) _mode.Value = value;   // BepInEx saves the config on a set
        }
    }

    /// <summary>Whether the off-screen teammate markers show.</summary>
    public static bool InGameEnabled => Mode is IndicatorMode.InGame or IndicatorMode.Both;

    /// <summary>Whether our in-map teammate pins replace SSMP's native compass icons.</summary>
    public static bool MapEnabled => Mode is IndicatorMode.Map or IndicatorMode.Both;

    /// <summary>Binds the setting to the plugin's config (the row itself is added by <see cref="ChoiceAdded"/>).</summary>
    public static void Init(ConfigFile config) {
        // the old Boolean "Enabled" key is no longer read: Mode covers it, and Both is its old default On
        _mode = config.Bind("Indicators", "Mode", IndicatorMode.Both,
            "Which teammate indicators show: Off, In-Game (off-screen markers), Map (in-map pins) or Both.");
    }

    /// <summary>The Harmony hook: after each choice row is added to a game-style screen.</summary>
    public static void Apply(Harmony harmony) {
        harmony.Patch(AccessTools.Method(typeof(GameScreen), nameof(GameScreen.AddChoice)),
            postfix: new HarmonyMethod(typeof(IndicatorMenu), nameof(ChoiceAdded)));
    }

    /// <summary>
    /// The "Indicators" row goes right below the multiplayer menu's "Dress" row, through the game screen's own
    /// AddChoice, so it is a native row in every way. Any other screen or row is left alone (and the row this adds is
    /// not "Dress", so it never recurses).
    /// </summary>
    public static void ChoiceAdded(GameScreen __instance, string label) {
        if (label != Dress || __instance.Title != Multiplayer) return;
        __instance.AddChoice(Label, ["Off", "In-Game", "Map", "Both"], (int) Mode, i => {
            Mode = (IndicatorMode) i;
            TeammateMapIcons.ModeChanged();   // native map icons restored (or hidden again) at once
        });
    }
}
