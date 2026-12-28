using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using SSMP.Api.Client;
using UnityEngine;
using UnityEngine.UI;

namespace BossRule;

/// <summary>
/// (Silkbound) The player list (F4): a soft radial vignette over the screen and, centered slightly above the middle,
/// a column of rows, the local player's row carrying a feathered slate band and a small ivory dart arrow. Every row
/// shows the horned mask over the dress-coloured cloak, the player's name in SSMP's UI font (Perpetua, exact case), a
/// quiet "(Host)" tag after the host's name, four signal bars in one fixed column and the ping in milliseconds; there is
/// no vertical divider and no control hint. The overlay fades in and out as one (0.18 s open, 0.14 s close, unscaled
/// time) and nothing else moves. Shown only in live gameplay (not in menus, pauses, cutscenes, transitions or over the
/// chat) and never hidden for a downed hero; closed on disconnect. Its canvas is this mod's own ScreenSpaceOverlay,
/// scaled as SSMP's UI is (1920x1080, match height), with no ray caster so it never blocks a click. Main thread only:
/// it reads SSMP's client data in Tick.
/// </summary>
internal static class PlayerList {
    // The list's proportions, in the canvas's 1920x1080 units: a row is a little over 60 tall, the highlight band
    // spans its width, and the columns after the name are fixed so every row's bars and numbers line up.
    private const float RowWidth = 700f;
    private const float RowHeight = 62f;
    private const float RowGap = 8f;
    private const float ListLift = 90f;       // the list sits this far above the screen's middle
    private const float ArrowLeft = 8f;
    private const float ArrowSize = 28f;
    private const float PillHeight = 54f;     // the highlight band's height
    private const float FigureLeft = 44f;     // the icon sits just right of the arrow
    private const float FigureHeight = 52f;
    private const float FigureWidth = FigureHeight * 84f / 96f;   // the mask and dress art is 84x96
    private const float NameLeft = 100f;
    private const float PadRight = 14f;
    private const float PingBox = 70f;        // the ping text's column; left-aligned in it
    private const float BarsGap = 14f;        // between the bars' right edge and the ping's left edge
    private const float BarWidth = 6f;
    private const float BarGap = 5f;
    private const float BarsWidth = 4f * BarWidth + 3f * BarGap;
    private const float NameWidth = RowWidth - NameLeft - (BarsWidth + BarsGap + PingBox + PadRight);
    private const float HostGap = 8f;
    private const float HostWidth = 64f;      // room for "(Host)"
    private const float NameTextWidth = NameWidth - HostWidth - HostGap;   // the name wraps clear of the tag
    private const float SendEvery = 2f;       // seconds between this player's ping updates

    private static readonly float[] BarHeights = { 9f, 14f, 19f, 24f };

    private static readonly Color NameColor = Hex(0xDDD7CF);
    private static readonly Color NameHotColor = Hex(0xF4EFE8);
    private static readonly Color PingColor = Hex(0xCFC9C0);
    private static readonly Color PingHotColor = Hex(0xE6E0D8);
    private static readonly Color HostColor = Hex(0xE9C46A);   // warm gold
    private static readonly Color BarLitColor = Hex(0xE6E0D8);
    private static readonly Color BarDimColor = new(0x64 / 255f, 0x64 / 255f, 0x6C / 255f, 0.45f);
    private static readonly Color SlateColor = new(128f / 255f, 134f / 255f, 146f / 255f);
    private static readonly Color SlateRimColor = new(160f / 255f, 166f / 255f, 178f / 255f);

    /// <summary>One row's parts: its root, its art and texts, and whose it is.</summary>
    private sealed class Row {
        public bool Self;
        public ushort Id;
        public GameObject Root = null!;
        public RectTransform Rect = null!;
        public Image Dress = null!;
        public Text Name = null!;
        public Text Host = null!;
        public Text Ping = null!;
        public Image[] Bars = null!;
        public int BarsFilled = -1;
        public int PingValue = -1;
        public string NameText = "";
        public bool HostShown;
    }

    private static ConfigEntry<KeyboardShortcut>? _key;
    private static IClientApi? _api;
    private static IClientManager? _client;
    private static Func<bool>? _chatOpen;
    private static Action<PlayerPing>? _send;
    private static GameObject? _canvasObject;
    private static RectTransform? _canvas;
    private static GameObject? _panelObject;
    private static RectTransform? _panel;
    private static RectTransform? _list;
    private static CanvasGroup? _group;
    private static readonly List<Row> Rows = new();
    private static readonly Dictionary<ushort, (ushort Milliseconds, float At)> Pings = new();
    private static readonly Dictionary<ushort, byte> Needles = new();   // each player's needle upgrades (VoidHealth)
    private static readonly HashSet<ushort> Hosts = new();   // players whose fresh ping said Host
    private static readonly HashSet<ushort> Roster = new();  // the other players' ids as last rebuilt
    private static readonly HashSet<ushort> Seen = new();    // the players' ids this frame (reused)
    private static Sprite? _band;
    private static Sprite? _vignette;
    private static bool _open;
    private static float _shown;   // the overlay's fade value: 0 hidden, 1 shown
    private static float _nextSend;
    private static float _nextPrune;

    /// <summary>
    /// Whether this game runs the session's server (set by the server add-on): the local row carries the Host tag.
    /// The add-on is wired in every game, so this asks the running lobby server rather than trusting that it exists.
    /// </summary>
    public static Func<bool>? IsHosting;

    /// <summary>Binds the F4 key to the plugin's config.</summary>
    public static void Init(ConfigFile config) {
        _key = config.Bind("PlayerList", "Key", new KeyboardShortcut(KeyCode.F4),
            "Shows the player list: every player's name, dress colour and ping");
    }

    /// <summary>Connected: the list may show from now, and this player's ping goes out every 2 s.</summary>
    public static void Connect(IClientApi api, Action<PlayerPing> send) {
        Disconnect();
        _api = api;
        _client = api.ClientManager;
        _chatOpen = () => api.UiManager.ChatBox.IsOpen;
        _send = send;
        _nextSend = 0f;   // the first ping goes out at once, not up to 2 s late
        _nextPrune = 0f;
    }

    /// <summary>The connection ended: the list closes, its canvas goes, and the pings and host ids are forgotten.</summary>
    public static void Disconnect() {
        _api = null;
        _client = null;
        _chatOpen = null;
        _send = null;
        _open = false;
        Pings.Clear();
        Needles.Clear();
        Hosts.Clear();
        TearDown();
    }

    /// <summary>A player left the session: their ping and host id go at once (their row goes on the next rebuild).</summary>
    public static void Forget(ushort id) {
        Pings.Remove(id);
        Needles.Remove(id);
        Hosts.Remove(id);
    }

    /// <summary>Another player's ping, from the server: kept with the time it came and whether they host, for the list's rows.</summary>
    public static void Received(PlayerPing packet) {
        Pings[packet.Player] = (packet.Ping, Time.unscaledTime);
        Needles[packet.Player] = packet.Needle;
        PlayerListLayout.NoteHost(Hosts, packet.Player, packet.Host);
    }

    /// <summary>How often a player's needle was upgraded (0 to 4); null until their first ping.</summary>
    public static int? NeedleOf(ushort id) => Needles.TryGetValue(id, out var needle) ? needle : null;

    /// <summary>Once per frame while connected, from the plugin: the F4 toggle, the ping send and the list's rows and fade.</summary>
    public static void Tick() {
        // a press where the list cannot show (a menu, the chat, a pause) is not kept for later
        if (_key != null && ShortcutDown(_key.Value) && CanShow()) _open = !_open;
        SendOwn();
        Prune();
        if (!_open || !CanShow()) {
            Hide();
            return;
        }

        Show();
    }

    /// <summary>
    /// Whether the list's key was just pressed: a shortcut with no modifiers is its bare main key, whatever else is
    /// held (the user's report); one with modifiers must have them all down.
    /// </summary>
    private static bool ShortcutDown(KeyboardShortcut shortcut) =>
        shortcut.Modifiers != null && shortcut.Modifiers.Any() ? shortcut.IsDown() : Input.GetKeyDown(shortcut.MainKey);

    /// <summary>This game's own RTT to the server, every 2 s, for the other players' lists (with whether this game hosts).</summary>
    private static void SendOwn() {
        if (Time.unscaledTime < _nextSend) return;
        _nextSend = Time.unscaledTime + SendEvery;
        if (_send == null || _api?.NetClient is not SSMP.Networking.Client.NetClient net) return;
        var rtt = net.UpdateManager.AverageRtt;
        var hosting = IsHosting?.Invoke() ?? false;
        // a host sends even with a rounded 0: its Host flag is what the others' rows show (Host with "-")
        if (rtt > 0 || hosting) {
            _send(new PlayerPing { Ping = (ushort) Math.Min(Math.Max(rtt, 0), ushort.MaxValue), Host = hosting,
                Needle = (byte) Math.Min(Math.Max(PlayerData.instance?.nailUpgrades ?? 0, 0), 4) });
        }
    }

    /// <summary>Pings older than 6 s are dropped with their host ids: their rows read "-" with no bars. At most once a second.</summary>
    private static void Prune() {
        if (Pings.Count == 0) return;
        var now = Time.unscaledTime;
        if (now < _nextPrune) return;
        _nextPrune = now + 1f;
        foreach (var id in Pings.Where(p => PlayerListLayout.IsStale(now, p.Value.At)).Select(p => p.Key).ToList()) {
            Pings.Remove(id);
            Hosts.Remove(id);
        }
    }

    /// <summary>
    /// Whether the list may show: live gameplay only, never over a menu (the inventory's tabs or the map). A downed or
    /// dead hero still sees it (the list is no marker); before SSMP's UI font is loaded, names would draw invisible, so
    /// it waits.
    /// </summary>
    private static bool CanShow() {
        var gm = GameManager.SilentInstance;
        return gm != null && gm.GameState == GlobalEnums.GameState.PLAYING && !gm.IsInSceneTransition && !gm.isPaused &&
            !SSMP.Util.SceneUtil.IsNonGameplayScene(gm.sceneName) && !(_chatOpen?.Invoke() ?? false) &&
            !InventoryOpen(gm) && !TeammateMapIcons.MapShowing &&
            SSMP.Ui.Resources.FontManager.UIFontRegular != null;
    }

    /// <summary>
    /// The inventory is open, any tab (inventory, journal, tools, quests, map): exactly SSMP's own check
    /// (ChatBox.IsInventoryOpen).
    /// </summary>
    private static bool InventoryOpen(GameManager gm) {
        var fsm = gm.inventoryFSM;
        return fsm != null && fsm.Active && fsm.ActiveStateName != "Closed" && fsm.ActiveStateName != "Can Open Inventory?";
    }

    /// <summary>The rows, rebuilt when the players change, then painted from the freshest data each frame.</summary>
    private static void Show() {
        if (_client == null) return;
        if (_canvas == null && !MakeCanvas()) return;
        if (_panelObject == null) MakePanel();
        Animate(true);

        Seen.Clear();
        foreach (var player in _client.Players) Seen.Add(player.Id);
        if (Seen.Count + 1 != Rows.Count || RosterChanged()) Rebuild();

        foreach (var row in Rows) {
            if (row.Self) {
                Fill(row, _client.Username, OwnTint(), SelfPing(),
                    PlayerListLayout.ShowHost(true, IsHosting?.Invoke() ?? false, row.Id, Hosts));
                continue;
            }
            var player = _client.GetPlayer(row.Id);
            if (player == null) continue;
            Fill(row, player.Username, TeammateIndicatorArt.DressTint(player.SkinId), PingOf(player.Id),
                PlayerListLayout.ShowHost(false, IsHosting?.Invoke() ?? false, row.Id, Hosts));
        }
    }

    /// <summary>Whether the players differ from the last rebuild: another count, or an id that is new or gone.</summary>
    private static bool RosterChanged() {
        if (Seen.Count != Roster.Count) return true;
        foreach (var id in Seen) if (!Roster.Contains(id)) return true;
        return false;
    }

    /// <summary>One row per player, the local one first, each at its place down the centered column.</summary>
    private static void Rebuild() {
        Roster.Clear();
        foreach (var id in Seen) Roster.Add(id);

        var order = PlayerListLayout.Rows(Seen);
        foreach (var row in Rows) {
            if (row.Root == null) continue;
            row.Root.SetActive(false);
            UnityEngine.Object.Destroy(row.Root);
        }

        Rows.Clear();
        for (var i = 0; i < order.Length; i++) {
            var row = MakeRow(order[i].Self);
            row.Id = order[i].Id;
            row.Rect.anchoredPosition = new Vector2(0f, -i * (RowHeight + RowGap));
            Rows.Add(row);
        }

        _list!.sizeDelta = new Vector2(RowWidth, order.Length * (RowHeight + RowGap) - RowGap);
    }

    /// <summary>A row's name, dress colour, signal bars, ping text and host tag.</summary>
    private static void Fill(Row row, string name, Color tint, int? ping, bool host) {
        if (row.NameText != name) {
            row.NameText = name;
            row.Name.text = name;   // exact case: never ToUpper
            PlaceHost(row);
        }

        row.Dress.color = tint;
        var milliseconds = ping ?? 0;
        var filled = PlayerListLayout.Bars(milliseconds);
        if (filled != row.BarsFilled) {
            row.BarsFilled = filled;
            for (var i = 0; i < row.Bars.Length; i++) row.Bars[i].color = i < filled ? BarLitColor : BarDimColor;
        }

        if (row.PingValue != milliseconds) {
            row.PingValue = milliseconds;
            row.Ping.text = PlayerListLayout.Text(milliseconds);   // lower-case ms, as the mock has it
        }

        if (row.HostShown == host) return;
        row.HostShown = host;
        row.Host.gameObject.SetActive(host);
    }

    /// <summary>The Host tag just after the name's drawn width, inside the name's column and clear of its wrap.</summary>
    private static void PlaceHost(Row row) {
        var width = Mathf.Clamp(row.Name.preferredWidth, 0f, NameTextWidth);
        row.Host.rectTransform.anchoredPosition = new Vector2(NameLeft + width + HostGap, 0f);
    }

    /// <summary>This player's live round-trip time (0 before the first measurement: no bars, "-").</summary>
    private static int SelfPing() =>
        _api?.NetClient is SSMP.Networking.Client.NetClient net ? net.UpdateManager.AverageRtt : 0;

    /// <summary>This player's dress colour, from SSMP's own setting (the launcher's swatch for it).</summary>
    private static Color OwnTint() {
        var dress = _client?.ModSettings is SSMP.Game.Settings.ModSettings settings ? settings.DressColor : 0;
        return TeammateIndicatorArt.DressTint(SSMP.Game.Client.Skin.DressColors.SkinId(dress));
    }

    /// <summary>Another player's ping, or null while it is unknown or stale.</summary>
    private static int? PingOf(ushort id) => PlayerListLayout.Fresh(id, Pings, Time.unscaledTime);

    /// <summary>A canvas of this mod's own, as SSMP's UI is scaled, with no ray caster (it never takes a click).</summary>
    private static bool MakeCanvas() {
        _canvasObject = new GameObject("BossRule_PlayerList", typeof(RectTransform));
        var canvas = _canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = _canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        UnityEngine.Object.DontDestroyOnLoad(_canvasObject);
        _canvas = (RectTransform) _canvasObject.transform;
        return true;
    }

    /// <summary>
    /// The overlay: a full-screen vignette, then the centered list of rows, all faded as one by the panel's canvas
    /// group.
    /// </summary>
    private static void MakePanel() {
        _panelObject = new GameObject("Panel", typeof(RectTransform));
        _panelObject.transform.SetParent(_canvas, false);
        _panel = (RectTransform) _panelObject.transform;
        Stretch(_panel);
        _group = _panelObject.AddComponent<CanvasGroup>();
        _group.interactable = false;
        _group.blocksRaycasts = false;
        _group.alpha = 0f;
        _shown = 0f;

        var vignette = AddRect(_panel, "Vignette");
        vignette.sprite = VignetteSprite();
        vignette.color = Color.white;
        Stretch(vignette.rectTransform);

        var listObject = new GameObject("List", typeof(RectTransform));
        listObject.transform.SetParent(_panel, false);
        var list = (RectTransform) listObject.transform;
        _list = list;
        list.anchorMin = list.anchorMax = list.pivot = new Vector2(0.5f, 0.5f);
        list.anchoredPosition = new Vector2(0f, ListLift);
        list.sizeDelta = new Vector2(RowWidth, RowHeight);
    }

    /// <summary>
    /// A row: the feathered highlight band and dart arrow for the local player, then the mask over the tinted dress,
    /// the name, the Host tag, the bars and the ping. No vertical divider, no control hint.
    /// </summary>
    private static Row MakeRow(bool self) {
        var row = new Row { Self = self };
        row.Root = new GameObject(self ? "BossRule PlayerList Self" : "BossRule PlayerList Row", typeof(RectTransform));
        row.Root.transform.SetParent(_list, false);
        row.Rect = (RectTransform) row.Root.transform;
        row.Rect.anchorMin = row.Rect.anchorMax = new Vector2(0.5f, 1f);
        row.Rect.pivot = new Vector2(0.5f, 1f);
        row.Rect.sizeDelta = new Vector2(RowWidth, RowHeight);

        if (self) {
            var band = AddRect(row.Rect, "Highlight");
            band.sprite = BandSprite();
            band.color = Color.white;
            Place(band.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(RowWidth, PillHeight));
            var arrow = TeammateIndicatorArt.AddImage(row.Rect, "Arrow", TeammateIndicatorArt.Arrow);
            arrow.color = Color.white;   // the art itself is warm ivory
            Place(arrow.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(ArrowLeft, 0f), new Vector2(ArrowSize, ArrowSize));
            var arrowShadow = arrow.gameObject.AddComponent<Shadow>();
            arrowShadow.effectColor = new Color(0f, 0f, 0f, 0.5f);
            arrowShadow.effectDistance = new Vector2(1.5f, -1.5f);
        }

        // dress under mask: their frames are the same 84x96, so the overlay lines up
        row.Dress = TeammateIndicatorArt.AddImage(row.Rect, "Dress", TeammateIndicatorArt.Dress);
        Place(row.Dress.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(FigureLeft, 0f), new Vector2(FigureWidth, FigureHeight));
        var mask = TeammateIndicatorArt.AddImage(row.Rect, "Mask", TeammateIndicatorArt.Mask);
        Place(mask.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(FigureLeft, 0f), new Vector2(FigureWidth, FigureHeight));

        row.Name = AddText(row.Rect, "Name", 28, TextAnchor.MiddleLeft);
        row.Name.color = self ? NameHotColor : NameColor;
        Place(row.Name.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(NameLeft, 0f), new Vector2(NameTextWidth, 36f));
        var shadow = row.Name.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.5f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);

        row.Host = AddText(row.Rect, "Host", 21, TextAnchor.MiddleLeft);
        row.Host.color = HostColor;
        row.Host.text = "(Host)";
        Place(row.Host.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(NameLeft, 0f), new Vector2(HostWidth, 30f));
        var hostShadow = row.Host.gameObject.AddComponent<Shadow>();
        hostShadow.effectColor = new Color(0f, 0f, 0f, 0.5f);
        hostShadow.effectDistance = new Vector2(1.5f, -1.5f);
        row.Host.gameObject.SetActive(false);

        var barsObject = new GameObject("Bars", typeof(RectTransform));
        barsObject.transform.SetParent(row.Rect, false);
        var barsRect = (RectTransform) barsObject.transform;
        Place(barsRect, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-(PadRight + PingBox + BarsGap), 0f), new Vector2(BarsWidth, BarHeights[^1]));
        row.Bars = new Image[BarHeights.Length];
        for (var i = 0; i < BarHeights.Length; i++) {
            var bar = AddRect(barsRect, "Bar " + (i + 1));
            var barRect = bar.rectTransform;
            barRect.anchorMin = barRect.anchorMax = new Vector2(0f, 0f);
            barRect.pivot = new Vector2(0f, 0f);
            barRect.anchoredPosition = new Vector2(i * (BarWidth + BarGap), 0f);
            barRect.sizeDelta = new Vector2(BarWidth, BarHeights[i]);
            bar.color = BarDimColor;
            row.Bars[i] = bar;
        }

        row.Ping = AddText(row.Rect, "Ping", 26, TextAnchor.MiddleLeft);
        row.Ping.color = self ? PingHotColor : PingColor;
        Place(row.Ping.rectTransform, new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(-(PadRight + PingBox), 0f), new Vector2(PingBox, 36f));

        return row;
    }

    /// <summary>A plain image (a bar, the highlight band or the vignette) under <paramref name="parent"/>, never clickable.</summary>
    private static Image AddRect(Transform parent, string name) {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    /// <summary>A legacy Unity UI text in SSMP's UI font (Perpetua), never clickable, clipped to its rect.</summary>
    private static Text AddText(Transform parent, string name, int size, TextAnchor alignment) {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<Text>();
        text.font = SSMP.Ui.Resources.FontManager.UIFontRegular;
        text.fontSize = size;
        text.alignment = alignment;
        text.color = TeammateIndicatorArt.NameColor;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.raycastTarget = false;
        return text;
    }

    /// <summary>Anchors a rect at one point of its parent, with its own pivot, offset and size.</summary>
    private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 at, Vector2 size) {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = at;
        rect.sizeDelta = size;
    }

    /// <summary>A rect filling its parent.</summary>
    private static void Stretch(RectTransform rect) {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;
    }

    /// <summary>
    /// Moves the overlay's one fade one frame: toward 1 while it opens, toward 0 while it closes, in unscaled time
    /// (so it runs at the same pace while the game is paused or slowed), and off at the closed end. Everything fades
    /// together through the panel's canvas group; a toggle mid-fade carries on from the current value, never snapping.
    /// </summary>
    private static void Animate(bool open) {
        if (_panelObject == null || _group == null) return;
        _shown = PlayerListLayout.Animate(_shown, open, Time.unscaledDeltaTime);
        _group.alpha = PlayerListLayout.Ease(_shown);
        if (open) {
            if (!_panelObject.activeSelf) _panelObject.SetActive(true);
        } else if (_shown <= 0f) {
            _panelObject.SetActive(false);
        }
    }

    /// <summary>The list closing: its rows stay for the next show, and it is off once its fade ends.</summary>
    private static void Hide() {
        Animate(false);
    }

    /// <summary>The canvas and every row go: a reconnect starts clean instead of doubling them.</summary>
    private static void TearDown() {
        Rows.Clear();
        Roster.Clear();
        Seen.Clear();
        _panel = null;
        _panelObject = null;
        _group = null;
        _list = null;
        _shown = 0f;
        if (_canvasObject != null) UnityEngine.Object.Destroy(_canvasObject);
        _canvasObject = null;
        _canvas = null;
    }

    /// <summary>
    /// The backdrop: a soft radial vignette, darkest at the middle (rgba(4,5,9,0.65)) and feathering by a smoothstep to
    /// fully transparent near the screen's edges, so the scene stays visible around and beneath the list. No border,
    /// no card. Drawn once and cached.
    /// </summary>
    private static Sprite VignetteSprite() {
        if (_vignette != null) return _vignette;
        const int width = 128;
        const int height = 72;
        const float centerAlpha = 0.65f;
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) {
            wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
        };
        var pixels = new Color32[width * height];
        for (var y = 0; y < height; y++) {
            for (var x = 0; x < width; x++) {
                var u = (x + 0.5f) / width - 0.5f;
                var v = (y + 0.5f) / height - 0.5f;
                var distance = 2f * Mathf.Sqrt(u * u + v * v);   // 1 at the edge midpoints, ~1.41 at the corners
                var alpha = centerAlpha * (1f - Smoothstep(0.2f, 0.95f, distance));
                pixels[y * width + x] = new Color32(4, 5, 9, (byte) (Mathf.Clamp01(alpha) * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        _vignette = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
        return _vignette;
    }

    /// <summary>
    /// The highlight band: a smoky slate (rgba(128,134,146,0.24)) across the whole row, its top and bottom edges
    /// softly rounded by a smoothstep into a soft rim, and its left and right ends fading smoothly to nothing
    /// (70 px each). No cap, no outline. Drawn once and cached.
    /// </summary>
    private static Sprite BandSprite() {
        if (_band != null) return _band;
        var width = (int) RowWidth;
        var height = (int) PillHeight;
        const float fade = 70f;
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) {
            wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
        };
        var pixels = new Color32[width * height];
        for (var y = 0; y < height; y++) {
            for (var x = 0; x < width; x++) {
                var px = x + 0.5f;
                var py = y + 0.5f;
                var edge = Mathf.Abs(py / height - 0.5f) * 2f;   // 0 at the middle, 1 at the top and bottom
                var shape = 1f - Smoothstep(0.55f, 1f, edge);
                var feather = Smoothstep(0f, fade, px) * (1f - Smoothstep(width - fade, width, px));
                var rim = Smoothstep(0.62f, 1f, edge);
                var color = Color.Lerp(SlateColor, SlateRimColor, rim * 0.6f);
                var alpha = 0.24f * (0.9f + 0.35f * rim) * shape * feather;
                pixels[y * width + x] = new Color32((byte) (color.r * 255f), (byte) (color.g * 255f),
                    (byte) (color.b * 255f), (byte) (Mathf.Clamp01(alpha) * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        _band = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
        return _band;
    }

    /// <summary>The smoothstep of <paramref name="x"/> between two edges (0 below, 1 above, cubic between).</summary>
    private static float Smoothstep(float edge0, float edge1, float x) {
        var t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    private static Color Hex(uint rgb) =>
        new(((rgb >> 16) & 0xff) / 255f, ((rgb >> 8) & 0xff) / 255f, (rgb & 0xff) / 255f, 1f);
}
