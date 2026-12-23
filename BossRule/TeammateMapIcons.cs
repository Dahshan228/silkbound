using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using GlobalSettings;
using HarmonyLib;
using SSMP.Api.Client;
using SSMP.Game.Client;
using TMProOld;
using UnityEngine;

namespace BossRule;

/// <summary>
/// (Silkbound) Friends on Silksong's own map: while the map is open and the viewer has the Compass equipped, every other
/// connected player is a pin - their dress colour under the bright mask, their name in its exact case above it - at
/// their place on the unified map, parented under the map itself so it pans and zooms with it (the full world map and
/// the quick map alike). The viewer's own Compass is the only gate, as the game's rule is: with it every teammate
/// shows, without it no one does, and while our pins replace them SSMP's cloned compass heads stay hidden too. When the
/// Indicators mode shows no map pins, SSMP's native icons are left exactly as they are. The local player keeps the
/// game's own compass head, untouched. Pins come and go with the map; a player who disconnects loses theirs.
/// </summary>
internal static class TeammateMapIcons {
    /// <summary>The mask sprite's size at scale 1: 192 px at 100 pixels per unit.</summary>
    private const float MaskHeight = 1.92f;

    /// <summary>
    /// The map art's opaque ink, measured from map_mask.png + map_dress.png (168x192 at 100 px/unit): the horns
    /// touch the sprite's top edge, the dress hem reaches down into its lower half, the dress is the widest ink.
    /// </summary>
    private const float InkTop = 0.96f;
    private const float InkBottom = -0.89f;
    private const float InkHeight = InkTop - InkBottom;
    private const float InkWidth = 1.26f;

    /// <summary>The pin figure's visible ink height over the compass head's height: clearly under the native head.</summary>
    private const float CompassRatio = 0.85f;

    /// <summary>The name's rendered glyph height over the figure's height: readable beside the pin, never half a zone wide.</summary>
    private const float NameCapRatio = 0.20f;

    /// <summary>The gap between the mask's horns and the name, over the figure's height.</summary>
    private const float NameGapRatio = 0.025f;

    /// <summary>The name's box width in pin units: the alignment centers it and Overflow never clips it.</summary>
    private const float NameWidth = 8f;

    /// <summary>Cluster reach over the ink width, at pin scale: players this close share one stacked pin group.</summary>
    private const float ClusterReach = 1.45f;

    /// <summary>The horizontal step between stacked pins over the ink width: a group spans under two pins.</summary>
    private const float StackStep = 0.30f;

    /// <summary>The vertical step between name rows over the rendered text height: no ascender or descender touches.</summary>
    private const float RowStep = 1.25f;

    /// <summary>The dress dot's diameter over the rendered text height.</summary>
    private const float DotSize = 0.70f;

    /// <summary>The clear space between a row's dot and its name, over the rendered text height.</summary>
    private const float DotGap = 0.30f;

    /// <summary>The map label's bright ivory white, at full alpha.</summary>
    private static readonly Color NameColor = new Color32(0xF5, 0xF1, 0xEC, 0xFF);

    /// <summary>One teammate's pin: its root under the map, its parts, and the map point it shows.</summary>
    private sealed class Pin {
        public ushort Id;
        public GameObject Root = null!;
        public Transform Transform = null!;
        public SpriteRenderer Dress = null!;
        public SpriteRenderer Mask = null!;
        public TextMeshPro Name = null!;
        public SpriteRenderer Dot = null!;
        public string NameText = "";
        public Vector2 At;
        public bool Wanted;
        public bool Clustered;
        public int Mark;   // clustering scratch: which group walk last saw it
        public float NameY = InkTop + NameGapRatio * MaskHeight;   // the solo name's height over the horns
        public float LabelWidth = InkWidth;                        // the name's rendered width at pin scale
    }

    private static readonly Dictionary<ushort, Pin> Pins = new();
    private static readonly List<Pin> Row = new();
    private static readonly List<Pin> Group = new();
    private static Sprite? _dot;
    private static int _mark;
    private static IClientManager? _client;
    private static bool _quickMapOpen;
    private static bool _worldMapOpen;
    private static bool _worldMapZoomed;
    private static GameMap? _measured;
    private static float _scale = 0.15f;
    private static float _z;
    private static int _layer;
    private static int _sortingLayer;
    private static int _sortingOrder;
    private static float _compassHeight;
    private static float _minYOffset;
    private static float _centerYOffset;
    private static float _pinOffsetY;
    private static bool? _compass;
    private static bool? _pinsShown;
    private static bool _faceFlipped;
    private static bool _logged;
    private static Material? _nameMaterial;
    private static FieldInfo? _entries;
    private static PropertyInfo? _icon;
    private static MethodInfo? _updateIcons;

    private static bool IsMapOpen => TeammateIndicatorLayout.IsSceneMapOpen(_quickMapOpen, _worldMapOpen, _worldMapZoomed);

    /// <summary>The map is showing (the quick map or the world map): the player list hides under it.</summary>
    internal static bool MapShowing => _quickMapOpen || _worldMapOpen;

    /// <summary>Connected: the pins may show on the map from now.</summary>
    public static void Connect(IClientManager client) {
        Disconnect();
        _client = client;
    }

    /// <summary>The connection ended: every pin goes.</summary>
    public static void Disconnect() {
        _client = null;
        _quickMapOpen = false;
        _worldMapOpen = false;
        _worldMapZoomed = false;
        _measured = null;
        _compass = null;
        _pinsShown = null;
        DestroyPins();
        Row.Clear();
        Group.Clear();
        if (_dot != null) {
            if (_dot.texture != null) Object.Destroy(_dot.texture);
            Object.Destroy(_dot);
            _dot = null;
        }

        if (_nameMaterial != null) Object.Destroy(_nameMaterial);
        _nameMaterial = null;
    }

    /// <summary>A player left the session: their pin goes at once.</summary>
    public static void Forget(ushort id) {
        if (!Pins.Remove(id, out var pin)) return;
        if (pin.Root != null) Object.Destroy(pin.Root);
    }

    /// <summary>Once per frame while connected: the pins follow the open map.</summary>
    public static void Tick() {
        if (!IsMapOpen) {
            Hide();
            return;
        }

        var compass = HasCompass();
        CompassChanged(compass);
        var settings = _client?.ServerSettings;
        var showPins = TeammateIndicatorLayout.ShouldShowMapPins(
            IndicatorMenu.MapEnabled,
            settings?.AlwaysShowMapIcons ?? false,
            settings?.OnlyBroadcastMapIconWithCompass ?? true,
            compass);
        if (_pinsShown != showPins) {
            var first = _pinsShown == null;
            _pinsShown = showPins;
            if (!first && _client != null) RefreshNative();
        }
        if (!showPins) {
            Hide();
            return;
        }

        var gameMap = GameManager.SilentInstance is { } gm ? gm.gameMap : null;
        var font = SSMP.Ui.Resources.FontManager.InGameNameFont;
        if (_client == null || gameMap == null || gameMap.compassIcon == null ||
            !gameMap.gameObject.activeInHierarchy || font == null) {
            Hide();
            return;
        }

        Measure(gameMap);
        foreach (var pin in Pins.Values) pin.Wanted = false;
        var hero = HeroController.SilentInstance;
        foreach (var player in _client.Players) {
            // the local player has the game's own compass head: never a pin
            if (player.PlayerObject != null && hero != null && player.PlayerObject == hero.gameObject) continue;
            if (!TryPosition(player, gameMap, out var at)) continue;
            var pin = PinFor(player.Id, gameMap, font);
            pin.Wanted = true;
            pin.At = at;
            Shown(pin, player);
        }

        Cluster();
        foreach (var pin in Pins.Values) {
            if (pin.Wanted || pin.Root == null || !pin.Root.activeSelf) continue;
            pin.Root.SetActive(false);
        }
    }

    /// <summary>
    /// The full world map opened (GameMap.WorldMap / PositionCompassAndCorpse): active only while zoomed in to the
    /// scene map, not on the zoomed-out wide map or during death positioning.
    /// </summary>
    public static void Opened(GameMap __instance) {
        if (__instance != null && __instance.gameObject.activeInHierarchy) _worldMapOpen = true;
    }

    /// <summary>Zoomed into a scene map or back out to the wide map (GameMap.SetIsZoomed's postfix).</summary>
    public static void ZoomedChanged(bool isZoomed) {
        _worldMapZoomed = isZoomed;
        if (!IsMapOpen) Hide();
    }

    /// <summary>The quick map really opened: GameMap.TryOpenQuickMap's postfix (only when it returned true).</summary>
    public static void QuickMapOpened(bool opened) {
        if (opened) _quickMapOpen = true;
    }

    /// <summary>The map closed: GameMap.CloseQuickMap's postfix.</summary>
    public static void Closed() {
        _quickMapOpen = false;
        _worldMapOpen = false;
        _worldMapZoomed = false;
        _compass = null;   // the next open reads the Compass afresh, without a stale change log
        _pinsShown = null;
        Hide();
    }

    /// <summary>The map object went away: so did the map (GameMap.OnDisable's prefix).</summary>
    public static void Disabled() {
        _quickMapOpen = false;
        _worldMapOpen = false;
        _worldMapZoomed = false;
        _compass = null;
        _pinsShown = null;
        Hide();
    }

    /// <summary>
    /// The Indicators mode changed: SSMP's own icon visibility is reapplied at once (its cloned compass heads come
    /// back when the Map side is off, and are hidden again when it is on), and our pins follow in the same frame.
    /// </summary>
    public static void ModeChanged() {
        RefreshNative();
        if (!IndicatorMenu.MapEnabled) Hide();
    }

    /// <summary>The local viewer's Compass, exactly as SSMP's MapManager checks it (MapManager.cs:103-105).</summary>
    private static bool HasCompass() => Gameplay.CompassTool && Gameplay.CompassTool.IsEquipped;

    /// <summary>
    /// The Compass was equipped or unequipped while the map is open: SSMP's native icon visibility is reapplied (our
    /// postfix hides its clones again while our pins replace them), and the change is logged once for diagnosis.
    /// </summary>
    private static void CompassChanged(bool compass) {
        if (_compass == compass) return;
        var first = _compass == null;
        _compass = compass;
        if (first) return;
        if (_client != null) RefreshNative();
        LogPin("compass");
    }

    /// <summary>
    /// Runs SSMP's own UpdateMapIconsActive: each native icon shows exactly when SSMP would show it (the map is open),
    /// and our postfix on that method hides them again while our pins replace them. Reflection because it is private.
    /// </summary>
    private static void RefreshNative() {
        var manager = _client?.MapManager;
        if (manager == null) return;
        _updateIcons ??= AccessTools.Method(manager.GetType(), "UpdateMapIconsActive");
        _updateIcons?.Invoke(manager, null);
    }

    /// <summary>
    /// The map hooks, applied by the plugin: both ways the map opens (the full world map positions its compass, the quick
    /// map's own open), both ways it goes (its close, its object disabled), and SSMP's compass clones' two activations.
    /// </summary>
    public static void Apply(Harmony harmony) {
        harmony.Patch(AccessTools.Method(typeof(GameMap), nameof(GameMap.PositionCompassAndCorpse)),
            postfix: new HarmonyMethod(typeof(TeammateMapIcons), nameof(Opened)));
        harmony.Patch(AccessTools.Method(typeof(GameMap), nameof(GameMap.SetIsZoomed)),
            postfix: new HarmonyMethod(typeof(TeammateMapIcons), nameof(ZoomedChanged)));
        harmony.Patch(AccessTools.Method(typeof(GameMap), nameof(GameMap.TryOpenQuickMap)),
            postfix: new HarmonyMethod(typeof(TeammateMapIcons), nameof(QuickMapPostfix)));
        harmony.Patch(AccessTools.Method(typeof(GameMap), nameof(GameMap.CloseQuickMap)),
            postfix: new HarmonyMethod(typeof(TeammateMapIcons), nameof(Closed)));
        harmony.Patch(AccessTools.Method(typeof(GameMap), "OnDisable"),
            prefix: new HarmonyMethod(typeof(TeammateMapIcons), nameof(Disabled)));
        harmony.Patch(AccessTools.Method(typeof(MapManager), "UpdateMapIconsActive"),
            postfix: new HarmonyMethod(typeof(TeammateMapIcons), nameof(HideSsmpIconsPostfix)));
        harmony.Patch(AccessTools.Method(typeof(MapManager), "CreatePlayerIcon"),
            postfix: new HarmonyMethod(typeof(TeammateMapIcons), nameof(CreatedIconPostfix)));
    }

    /// <summary>GameMap.TryOpenQuickMap's postfix: its result by another name for <see cref="QuickMapOpened"/>.</summary>
    public static void QuickMapPostfix(bool __result) => QuickMapOpened(__result);

    /// <summary>
    /// SSMP activated its cloned compass icons (the map opened or closed): hidden again while our pins replace them.
    /// With the Map side off they are left exactly as SSMP shows them (unmodified behaviour). The map entries
    /// themselves are left alone: their positions keep being updated, and nothing is destroyed.
    /// </summary>
    public static void HideSsmpIconsPostfix(MapManager __instance) {
        if (!IndicatorMenu.MapEnabled) return;
        if (Entries?.GetValue(__instance) is not IDictionary entries) return;
        foreach (DictionaryEntry entry in entries) HideEntry(entry.Value);
    }

    /// <summary>SSMP made a new compass clone for a player: hidden at once while our pins replace it.</summary>
    public static void CreatedIconPostfix(MapManager __instance, ushort id) {
        if (!IndicatorMenu.MapEnabled) return;
        if (Entries?.GetValue(__instance) is not IDictionary entries || !entries.Contains(id)) return;
        HideEntry(entries[id]);
    }

    /// <summary>The SSMP map entries by player id (private, so read through reflection; never changed).</summary>
    private static FieldInfo? Entries => _entries ??= AccessTools.Field(typeof(MapManager), "_mapEntries");

    /// <summary>Hides one SSMP map entry's compass clone, if it has one and it is showing.</summary>
    private static void HideEntry(object entry) {
        _icon ??= AccessTools.Property(entry.GetType(), "GameObject");
        if (_icon?.GetValue(entry) is not GameObject icon || !icon) return;
        if (icon.activeSelf) icon.SetActive(false);
    }

    private static void DestroyPins() {
        _logged = false;
        foreach (var pin in Pins.Values) {
            if (pin.Root != null) Object.Destroy(pin.Root);
        }

        Pins.Clear();
    }

    /// <summary>
    /// Reads the game's compass head once per map object: its size, its ink's offset from the anchor the game places
    /// it at, layer, sorting and z, so the pins match it (the visible figure clearly smaller, its hem on the head's
    /// bottom, sorting just above it) and the map camera draws them over the rooms and fog.
    /// </summary>
    private static void Measure(GameMap gameMap) {
        if (_measured == gameMap) return;
        var icon = gameMap.compassIcon;
        var renderer = icon != null ? icon.GetComponentInChildren<Renderer>(true) : null;
        var lossy = Mathf.Abs(gameMap.transform.lossyScale.y);
        var height = renderer != null && lossy > 1e-4f ? renderer.bounds.size.y / lossy : 0f;
        if (height > 0f) {
            _measured = gameMap;   // wait for active compass bounds (unmapped interiors start with 0)
            // Drop any fallback pins built before compass bounds existed so they rebuild at the measured scale/sorting.
            if (Pins.Count > 0) DestroyPins();
        }
        _compassHeight = height;
        // the head's sprite offset from its anchor: its bottom is the line a pin's dress hem sits on
        _minYOffset = renderer != null && icon != null && lossy > 1e-4f
            ? (renderer.bounds.min.y - icon.transform.position.y) / lossy
            : 0f;
        _centerYOffset = renderer != null && icon != null && lossy > 1e-4f
            ? (renderer.bounds.center.y - icon.transform.position.y) / lossy
            : 0f;
        // the visible ink at 0.85x the head's height, lifted so the hem meets the head's bottom
        _scale = height > 0f ? Mathf.Clamp(height * CompassRatio / InkHeight, 0.01f, 2f) : 0.15f;
        _pinOffsetY = _minYOffset - InkBottom * _scale;
        _layer = icon != null ? icon.layer : gameMap.gameObject.layer;
        _sortingLayer = renderer != null ? renderer.sortingLayerID : 0;
        _sortingOrder = renderer != null ? renderer.sortingOrder : 0;
        _z = icon != null ? icon.transform.localPosition.z : 0f;
    }

    /// <summary>Their pin, made if they have none yet (or the map object was made again and took it).</summary>
    private static Pin PinFor(ushort id, GameMap gameMap, TMP_FontAsset font) {
        if (Pins.TryGetValue(id, out var pin)) {
            if (pin.Root != null) return pin;
            Pins.Remove(id);
        }

        return Add(id, gameMap, font);
    }

    /// <summary>A pin: the dress under the mask, the name above the horns, all on the map's layer and sorting.</summary>
    private static Pin Add(ushort id, GameMap gameMap, TMP_FontAsset font) {
        var pin = new Pin { Id = id };
        pin.Root = new GameObject($"BossRule Map Pin {id}") { layer = _layer };
        pin.Transform = pin.Root.transform;
        pin.Transform.SetParent(gameMap.transform, false);
        pin.Transform.localScale = Vector3.one * _scale;

        pin.Dress = Sprite(pin.Transform, "Dress", TeammateIndicatorArt.MapDress, _sortingOrder + 1);
        pin.Mask = Sprite(pin.Transform, "Mask", TeammateIndicatorArt.MapMask, _sortingOrder + 2);

        var nameObject = new GameObject("Name") { layer = _layer };
        nameObject.transform.SetParent(pin.Transform, false);
        pin.Name = nameObject.AddComponent<TextMeshPro>();
        pin.Name.font = font;
        pin.Name.fontSharedMaterial = NameMaterial(font);
        pin.Name.fontSize = font.fontInfo.PointSize > 0f ? font.fontInfo.PointSize : 36f;
        pin.Name.alignment = TextAlignmentOptions.Center;
        pin.Name.color = NameColor;
        pin.Name.alpha = 1f;
        pin.Name.enableWordWrapping = false;
        pin.Name.enableAutoSizing = false;
        pin.Name.OverflowMode = TextOverflowModes.Overflow;
        pin.Name.margin = Vector4.zero;
        var nameRect = pin.Name.rectTransform;
        nameRect.pivot = new Vector2(0.5f, 0f);
        nameRect.sizeDelta = new Vector2(NameWidth, 0f);
        nameRect.localPosition = new Vector3(0f, pin.NameY, 0f);

        pin.Dot = Sprite(pin.Transform, "Dot", DotSprite(), _sortingOrder + 3);
        pin.Dot.gameObject.SetActive(false);

        pin.Root.SetActive(false);
        Pins[id] = pin;
        return pin;
    }

    /// <summary>
    /// One material copy for every pin's name, with the black outline: the game's own font material
    /// (FontManager.InGameNameFont, shared with labels like Ruined Chapel and Moss Grotto) is never mutated.
    /// </summary>
    private static Material NameMaterial(TMP_FontAsset font) {
        if (_nameMaterial != null) return _nameMaterial;
        _nameMaterial = new Material(font.material) { name = "BossRule MapPin Name" };
        _nameMaterial.EnableKeyword(ShaderUtilities.Keyword_Outline);
        _nameMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.22f);
        _nameMaterial.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(0, 0, 0, 255));
        return _nameMaterial;
    }

    /// <summary>
    /// Sizes, places and sorts the name from what TMP actually rendered: after ForceMeshUpdate, the scale that makes
    /// the glyph block exactly NameCapRatio of the figure's height (TMP's fontSize is not in font-metric units, so no
    /// metric ratio is trusted), the ink's bottom edge exactly over the horns, and the sorting on both the component
    /// and its renderer (in TMProOld it does not stick before the mesh exists).
    /// </summary>
    private static void Fit(Pin pin) {
        pin.Name.ForceMeshUpdate(true);
        var bounds = pin.Name.textBounds;
        var height = bounds.size.y > 1e-5f ? bounds.size.y : pin.Name.GetRenderedValues().y;
        var nameRect = pin.Name.rectTransform;
        var scale = height > 1e-5f ? NameCapRatio * MaskHeight / height : 1f;
        nameRect.localScale = Vector3.one * scale;
        // the rect's origin is its pivot: lift the ink (not the line box) to NameGapRatio above the horns
        pin.NameY = InkTop + NameGapRatio * MaskHeight - bounds.min.y * scale;
        pin.LabelWidth = Mathf.Max(1e-4f, bounds.size.x * scale);
        nameRect.localPosition = new Vector3(0f, pin.NameY, 0f);

        pin.Name.sortingLayerID = _sortingLayer;
        pin.Name.sortingOrder = _sortingOrder + 3;
        if (pin.Name.renderer != null) {
            pin.Name.renderer.sortingLayerID = _sortingLayer;
            pin.Name.renderer.sortingOrder = _sortingOrder + 3;
        }

        FaceCamera(nameRect);
        if (_logged) return;
        _logged = true;
        LogPin("first pin", pin);
    }

    /// <summary>
    /// Turns the name to be read from the side the map camera looks from (a text is read when the camera looks along
    /// its forward, as UI text is): the map camera's own direction tells the side, whatever its position.
    /// </summary>
    private static void FaceCamera(Transform name) {
        var gameMap = GameManager.SilentInstance?.gameMap;
        var camera = gameMap?.mapManager?.mapCamera;
        if (camera == null) camera = GameCameras.SilentInstance != null ? GameCameras.SilentInstance.mainCamera : null;
        _faceFlipped = camera != null && Vector3.Dot(camera.transform.forward, name.parent.forward) < 0f;
        name.localRotation = _faceFlipped ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
    }

    /// <summary>The required fields of the one-shot <c>[BossRule] MapPin</c> line: never per frame.</summary>
    private static void LogPin(string reason, Pin? pin = null) {
        var name = pin?.Name;
        var bounds = name != null ? name.textBounds.size : Vector3.zero;
        Debug.Log($"[BossRule] MapPin {reason}: localCompass={_compass} compassHeight={_compassHeight:F3} " +
            $"minYOffset={_minYOffset:F3} centerYOffset={_centerYOffset:F3} pinOffsetY={_pinOffsetY:F3} " +
            $"visibleHeight={InkHeight * _scale:F3} pinScale={_scale:F4} nameRatio={NameCapRatio:F2} " +
            $"nameScale={(name != null ? name.rectTransform.localScale.x : 0f):F5} " +
            $"nameBounds=({bounds.x:F3},{bounds.y:F3}) nameColor={(name != null ? name.color : Color.clear)} " +
            $"layer={_layer} sortingLayer={_sortingLayer} sortingOrder={_sortingOrder} faceFlipped={_faceFlipped} " +
            $"fontName={(name != null && name.font != null ? name.font.name : "none")}");
    }

    /// <summary>One sprite of a pin, on the map's layer and sorting, with this order.</summary>
    private static SpriteRenderer Sprite(Transform parent, string name, Sprite? sprite, int order) {
        var go = new GameObject(name) { layer = _layer };
        go.transform.SetParent(parent, false);
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingLayerID = _sortingLayer;
        renderer.sortingOrder = order;
        return renderer;
    }

    /// <summary>Their name in its exact case, and their dress colour from their skin id.</summary>
    private static void Shown(Pin pin, IClientPlayer player) {
        if (pin.NameText != player.Username) {
            pin.NameText = player.Username;
            pin.Name.text = player.Username;   // exact case: never ToUpper
            Fit(pin);   // sizes itself from the glyphs TMP actually rendered for this name
        }

        pin.Dress.color = TeammateIndicatorArt.DressTint(player.SkinId);
        pin.Dot.color = pin.Dress.color;
    }

    /// <summary>
    /// A teammate's place on the map, whatever their own Compass: the viewer's Compass already decided that they show.
    /// Same-scene live object first (the shared map-space path), then SSMP's live icon, then their synced live map
    /// place, their room's centre when mapped, and their anchor (an unmapped hut/Bellway keeps the doorway they used).
    /// No finite position known yet: no pin (never at (0,0)).
    /// </summary>
    private static bool TryPosition(IClientPlayer player, GameMap gameMap, out Vector2 at) {
        at = default;
        if (player.IsInLocalScene && player.PlayerObject != null &&
            TeammateIndicators.TryMapPoint(player.PlayerObject.transform.position, gameMap, out at)) return true;
        if (_client != null && _client.MapManager.TryGetEntry(player.Id, out var entry) && entry != null &&
            entry.HasMapIcon && float.IsFinite(entry.Position.X) && float.IsFinite(entry.Position.Y)) {
            at = new Vector2(entry.Position.X, entry.Position.Y);
            return true;
        }

        var known = TeammateIndicators.KnownScene(player.Id);
        if (known != null && known.HasMapPos && float.IsFinite(known.MapX) && float.IsFinite(known.MapY)) {
            at = new Vector2(known.MapX, known.MapY);
            return true;
        }

        if (known != null && TeammateIndicators.RoomCenter(known, gameMap, out at)) return true;
        if (known != null && known.HasAnchor && float.IsFinite(known.AnchorX) && float.IsFinite(known.AnchorY)) {
            at = new Vector2(known.AnchorX, known.AnchorY);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Groups wanted pins standing within a pin's reach of each other (connected components, each group in
    /// player-id order), then lays each group out: a lone pin as it always was; two or more as one tight
    /// overlapped pin stack with their names in a single left-aligned column of rows (dress dot + name)
    /// centered above the highest horns.
    /// </summary>
    private static void Cluster() {
        Row.Clear();
        foreach (var pin in Pins.Values) {
            if (pin.Wanted) Row.Add(pin);
        }

        Row.Sort((a, b) => a.Id.CompareTo(b.Id));
        var reach = ClusterReach * InkWidth * _scale;
        var mark = ++_mark;
        for (var start = 0; start < Row.Count; start++) {
            if (Row[start].Mark == mark) continue;
            Group.Clear();
            Row[start].Mark = mark;
            Group.Add(Row[start]);
            for (var i = 0; i < Group.Count; i++) {
                var near = Group[i].At;
                foreach (var other in Row) {
                    if (other.Mark == mark || (other.At - near).sqrMagnitude > reach * reach) continue;
                    other.Mark = mark;
                    Group.Add(other);
                }
            }

            Group.Sort((a, b) => a.Id.CompareTo(b.Id));
            if (Group.Count == 1) Solo(Group[0]);
            else Stacked();
        }
    }

    /// <summary>
    /// One pin alone: centered name over its horns, no dot, the solo sorting. After a cluster it restores all of
    /// them at once, so nothing of the stack lingers.
    /// </summary>
    private static void Solo(Pin pin) {
        Place(pin, 0f);
        if (!pin.Clustered) return;
        pin.Clustered = false;
        var nameRect = pin.Name.rectTransform;
        pin.Name.alignment = TextAlignmentOptions.Center;
        nameRect.pivot = new Vector2(0.5f, 0f);
        nameRect.localPosition = new Vector3(0f, pin.NameY, 0f);
        pin.Dress.sortingOrder = _sortingOrder + 1;
        pin.Mask.sortingOrder = _sortingOrder + 2;
        pin.Name.sortingOrder = _sortingOrder + 3;
        if (pin.Name.renderer != null) pin.Name.renderer.sortingOrder = _sortingOrder + 3;
        if (pin.Dot.gameObject.activeSelf) pin.Dot.gameObject.SetActive(false);
        FaceCamera(nameRect);
    }

    /// <summary>
    /// Two or more pins at one shared anchor: the silhouettes overlapped tightly around the mean point (their
    /// sorting interleaved so no front figure clips under a rear one), and above the horns one column of rows -
    /// each row its dress dot and its name, left-aligned so the dots line up in one column, the whole block
    /// centered over the anchor.
    /// </summary>
    private static void Stacked() {
        var count = Group.Count;
        var mean = Vector2.zero;
        foreach (var pin in Group) mean += pin.At;
        mean /= count;

        var capHeight = NameCapRatio * MaskHeight;
        var rowStep = RowStep * capHeight;
        var dotSize = DotSize * capHeight;
        var gap = DotGap * capHeight;
        var block = 0f;
        foreach (var pin in Group) block = Mathf.Max(block, dotSize + gap + pin.LabelWidth);
        var left = block * -0.5f;
        var step = StackStep * InkWidth * _scale;
        for (var k = 0; k < count; k++) {
            var pin = Group[k];
            var offset = (k - (count - 1) * 0.5f) * step;
            pin.Transform.localPosition = new Vector3(mean.x + offset, mean.y + _pinOffsetY, _z);
            if (!pin.Root.activeSelf) pin.Root.SetActive(true);
            pin.Clustered = true;

            var nameRect = pin.Name.rectTransform;
            var bounds = pin.Name.textBounds;
            var scale = nameRect.localScale.x;
            var rowBase = InkTop + NameGapRatio * MaskHeight + (count - 1 - k) * rowStep;
            var x = left - offset / _scale;   // the stack offset is in map units, the row is in pin units

            pin.Name.alignment = TextAlignmentOptions.Left;
            nameRect.pivot = new Vector2(0f, 0f);
            nameRect.localPosition = new Vector3(x + dotSize + gap, rowBase - bounds.min.y * scale, 0f);

            var dot = pin.Dot.transform;
            dot.localPosition = new Vector3(x + dotSize * 0.5f, nameRect.localPosition.y + bounds.center.y * scale, 0f);
            dot.localScale = Vector3.one * dotSize;
            if (!pin.Dot.gameObject.activeSelf) pin.Dot.gameObject.SetActive(true);

            pin.Dress.sortingOrder = _sortingOrder + 1 + k * 2;
            pin.Mask.sortingOrder = _sortingOrder + 2 + k * 2;
            pin.Dot.sortingLayerID = _sortingLayer;
            pin.Dot.sortingOrder = _sortingOrder + 1 + count * 2;
            pin.Name.sortingLayerID = _sortingLayer;
            pin.Name.sortingOrder = _sortingOrder + 2 + count * 2;
            if (pin.Name.renderer != null) {
                pin.Name.renderer.sortingLayerID = _sortingLayer;
                pin.Name.renderer.sortingOrder = _sortingOrder + 2 + count * 2;
            }

            FaceCamera(nameRect);
        }
    }

    /// <summary>
    /// The rows' dress dot, made once: a small white disc with a thin dark ink rim, anti-aliased at the edge and
    /// one world unit wide so a row scales it to its own size. Cached, never allocated per frame.
    /// </summary>
    private static Sprite DotSprite() {
        if (_dot != null) return _dot;
        const int size = 20;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) {
            name = "BossRule MapPin Dot",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave,
        };
        var center = new Vector2(size * 0.5f, size * 0.5f);
        var radius = size * 0.5f - 0.5f;
        var ink = new Color32(0x05, 0x05, 0x05, 0xFF);
        var pixels = new Color32[size * size];
        for (var y = 0; y < size; y++) {
            for (var x = 0; x < size; x++) {
                var distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                var disc = Mathf.Clamp01(radius - distance + 0.5f);            // the rim's antialiased edge
                var fill = Mathf.Clamp01(radius - 1.2f - distance + 0.5f);    // the white inside the rim
                var color = Color.Lerp(ink, Color.white, fill);
                color.a = disc;
                pixels[y * size + x] = color;
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        _dot = UnityEngine.Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        _dot.name = "BossRule MapPin Dot";
        return _dot;
    }

    /// <summary>Places a pin at its map point (spread by the offset, its hem on the compass head's bottom) and shows it.</summary>
    private static void Place(Pin pin, float offset) {
        pin.Transform.localPosition = new Vector3(pin.At.x + offset, pin.At.y + _pinOffsetY, _z);
        if (!pin.Root.activeSelf) pin.Root.SetActive(true);
    }

    /// <summary>Every pin hidden at once (the map is not open).</summary>
    private static void Hide() {
        foreach (var pin in Pins.Values) {
            if (pin.Root != null && pin.Root.activeSelf) pin.Root.SetActive(false);
        }
    }
}
