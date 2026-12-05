using BepInEx;
using SSMP.Hooks;
using SSMP.Logging;
using SSMP.Util;

namespace SSMP;

/// <summary>
/// BepInEx Plugin class for SSMP.
/// </summary>
/// (Silkbound) Its own id: sharing the official SSMP's "ssmp", BepInEx loaded only one of the two when both were
/// installed, and SSMP addons loaded against this copy. With the official SSMP installed, this copy stays off.
[BepInAutoPlugin(id: "silkbound.ssmp")]
[BepInIncompatibility("ssmp")]
public partial class SSMPPlugin : BaseUnityPlugin {
    /// <summary>
    /// The game manager instance for the mod.
    /// </summary>
    private Game.GameManager? _gameManager;

    /// <summary>
    /// Plugin constructor that initializes the static classes with hooks.
    /// </summary>
    public SSMPPlugin() {
        Logging.Logger.AddLogger(new BepInExLogger());

        EventHooks.Initialize();
        CustomHooks.Initialize();
    }

    private void Awake() {
        Logging.Logger.Info($"Plugin {Name} ({Id}) has loaded!");

        // Register the event to initialize SSMP once we enter the main menu.
        EventHooks.UIManagerUIGoToMainMenu += Initialize;
    }

    /// <summary>
    /// Initializes the mod by initializing the <see cref="GameManager"/>.
    /// </summary>
    private void Initialize() {
        Logging.Logger.Info("Initializing SSMP");

        EventHooks.UIManagerUIGoToMainMenu -= Initialize;

        // Add the MonoBehaviourUtil to the game object associated with this plugin
        gameObject.AddComponent<MonoBehaviourUtil>();

        _gameManager = new Game.GameManager();
        _gameManager.Initialize();
    }

    private void OnApplicationQuit() {
        _gameManager?.Shutdown();
    }
}
