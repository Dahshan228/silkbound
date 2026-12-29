using System;
using System.Collections.Generic;
using SSMP.Api.Client;
using TMProOld;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Edge = BossRule.TeammateIndicatorLayout.Edge;
using Want = BossRule.TeammateIndicatorLayout.Want;

namespace BossRule;

/// <summary>
/// (Silkbound) A small marker at the screen's edge toward each teammate who is off screen in this room: an arrow
/// pointing their way, the horned mask with their dress colour beneath it, and their name in its exact case. One
/// marker per teammate (never merged), stacked along an edge without overlap, fading in and out over 0.15 s; hidden
/// in menus, pauses, cutscenes, transitions, while the chat is open or the hero is down, and gone at once on a scene
/// change or a disconnect. A teammate in another room gets the same marker, aimed by the game's own map: their map
/// icon when they have one, their live map place (PlayerScene), otherwise their room's centre, against this hero's
/// map position (or the last place this hero stood on the map, inside an unmapped interior). A teammate inside an
/// unmapped interior (a hut, a Bellway) is aimed at the doorway they went through when it is in this room, or at the
/// last mapped place they stood (their anchor). Its canvas is this mod's own ScreenSpaceOverlay, scaled as SSMP's UI
/// is (1920x1080, match height), with no ray caster so it never blocks a click. Main thread only: it reads SSMP's
/// client data in Tick.
/// </summary>
internal static class TeammateIndicators {
    private const float ArrowSize = 18f;
    private const float FigureWidth = 35f;    // the 84x96 art at 40 high, mask and dress overlaid
    private const float FigureHeight = 40f;
    private const float NameHeight = 24f;
    private const float NameMaxWidth = 200f;
    private const float NameMinWidth = 40f;
    private const float Gap = 6f;             // between a marker's parts
    private const float EdgeGap = 8f;         // between two markers on one edge
    private const float AcrossInset = ArrowSize * 0.5f + 2f;   // the arrow's center: half the arrow plus a margin
    private const float Smooth = 18f;         // position and angle approach rate, per second
    private const float DoorLift = 90f;        // a door marker's arrow sits this far above the doorway (canvas units)
    private const float DoorBand = 0.05f;      // it enters the door mode inside this band, leaves only off screen

    /// <summary>One teammate's marker: its root on the canvas, its parts, and its smoothed state.</summary>
    private sealed class Marker {
        public ushort Id;
        public GameObject Root = null!;
        public RectTransform Rect = null!;
        public Image Arrow = null!;
        public Image Mask = null!;
        public Image Dress = null!;
        public TextMeshProUGUI Name = null!;
        public string NameText = "";
        public TMP_FontAsset? MeasuredFont;
        public float NameWidth;
        public Color Tint = Color.white;
        public Vector3 View;
        public Vector2 At;
        public float Angle;
        public float Alpha;
        public Edge Edge;
        public Edge? Arranged;
        public float Across;
        public bool Shown;
        public bool Wanted;
        public bool Placed;
        public bool DoorShown;   // showing over an on-screen doorway (with its own hysteresis)
        public string DoorScene = "";   // the interior that hysteresis belongs to
        public Vector2 DoorAt;   // that doorway's viewport point, for the rows gathered in Tick
        public bool Cross;   // last aimed by the map (a teammate in another room) instead of their object here
        public bool MapAim;   // the arrow follows Aim (the map's true direction), not View minus the marker's place
        public Vector2 Aim;
    }

    private static readonly Dictionary<ushort, Marker> Markers = new();
    private static readonly Dictionary<ushort, PlayerScene> _playerScenes = new();
    private static readonly Dictionary<ushort, (string Local, string Remote, string Source)> _aimLog = new();
    // each room's doorways by the scene they lead to, built once per room (re-scanned at most every 2 s on a miss)
    private static readonly Dictionary<string, DoorCache> _doors = new();
    private static readonly List<Want> _vertical = new();
    private static readonly List<Want> _horizontal = new();
    private static readonly List<Marker> _verticalMarkers = new();
    private static readonly List<Marker> _horizontalMarkers = new();
    private static readonly List<Marker> _doorMarkers = new();
    private static readonly List<Want> _doorWants = new();
    private static IClientManager? _client;
    private static IMapManager? _map;
    private static Func<bool>? _chatOpen;
    private static GameObject? _canvasObject;
    private static RectTransform? _canvas;
    private static string? _scene;
    private static int _sceneHandle;
    private static string? _sentScene;
    private static string? _sentMapScene;
    private static int _sentZone = -1;
    private static bool _sent;
    private static bool _sentHasMap;
    private static Vector2 _sentMapPos;
    private static float _nextLiveSend;
    private static Vector2? _lastMappedPos;   // the last place this hero stood on the map (its anchor)
    private static string _lastMappedScene = "";

    /// <summary>This game's scene, zone, live map place and anchor go out when they change (null while not connected).</summary>
    public static Action<PlayerScene>? SendScene;

    /// <summary>Connected: markers may show from now (the canvas comes up on the first Tick in a room).</summary>
    public static void Connect(IClientManager client, Func<bool> chatOpen) {
        TearDown();
        _client = client;
        _map = client.MapManager;
        _chatOpen = chatOpen;
        _scene = SceneManager.GetActiveScene().name;
        _sentScene = null;
        _sentMapScene = null;
        _sent = false;
        _sentHasMap = false;
        _lastMappedPos = null;
        _lastMappedScene = "";
    }

    /// <summary>The connection ended: the canvas and every marker go.</summary>
    public static void Disconnect() {
        _client = null;
        _map = null;
        _chatOpen = null;
        _scene = null;
        _sentScene = null;
        _sentMapScene = null;
        _sentZone = -1;
        _sent = false;
        _sentHasMap = false;
        _lastMappedPos = null;
        _lastMappedScene = "";
        SendScene = null;
        _playerScenes.Clear();
        _aimLog.Clear();
        TearDown();
    }

    /// <summary>The canvas and every marker go: a reconnect starts clean instead of doubling them.</summary>
    private static void TearDown() {
        Markers.Clear();
        if (_canvasObject != null) UnityEngine.Object.Destroy(_canvasObject);
        _canvasObject = null;
        _canvas = null;
    }

    /// <summary>A player left this room or the session: their marker goes at once.</summary>
    public static void Forget(ushort id) {
        _playerScenes.Remove(id);
        _aimLog.Remove(id);
        if (!Markers.Remove(id, out var marker)) return;
        if (marker.Root != null) UnityEngine.Object.Destroy(marker.Root);
    }

    /// <summary>
    /// The scene changed: every marker is hidden at once and placed afresh (a teammate in another room keeps their
    /// known scene, so they come back in the right direction as soon as the transition ends).
    /// </summary>
    public static void Clear() {
        _scene = SceneManager.GetActiveScene().name;
        _doors.Clear();   // the next room's doorways are looked up afresh
        // force a fresh PlayerScene send once the next room enters gameplay (covers same-scene reloads too)
        _sent = false;
        _sentHasMap = false;
        _sentScene = null;
        _sentMapScene = null;
        foreach (var marker in Markers.Values) {
            marker.Wanted = false;
            marker.Placed = false;
            ResetDoor(marker);
            marker.Alpha = 0f;
            if (marker.Root.activeSelf) marker.Root.SetActive(false);
        }
    }

    /// <summary>Their game's scene, zone, live map place and anchor, for the cross-scene aim (empty scene: they left it).</summary>
    public static void ReceivedScene(PlayerScene packet) {
        if (packet.Scene.Length == 0) _playerScenes.Remove(packet.Player);
        else _playerScenes[packet.Player] = packet;
    }

    /// <summary>Once per frame while connected.</summary>
    public static void Tick() {
        if (_client == null) return;
        var dt = Time.unscaledDeltaTime;
        foreach (var marker in Markers.Values) marker.Wanted = false;

        // (0.3.52) its name only once the room changed: a new string each frame otherwise
        var active = SceneManager.GetActiveScene();
        if (_scene == null || active.handle != _sceneHandle) {
            _sceneHandle = active.handle;
            if (_scene != null && _scene != active.name) Clear();
            _scene = active.name;
        }

        var scene = _scene;

        var gm = GameManager.SilentInstance;
        var camera = GameCameras.SilentInstance != null ? GameCameras.SilentInstance.mainCamera : null;
        var hero = HeroController.SilentInstance;
        var gameMap = gm != null ? gm.gameMap : null;
        SendOwn(gm, gameMap, hero);
        // the multiplayer menu's Indicators row hides the in-game markers: they fade out, while the tracking above
        // goes on (the scene cache stays fresh), so switching back resumes at once
        if (!IndicatorMenu.InGameEnabled) {
            Fade(dt);
            return;
        }
        // nothing shows in a menu, a pause, a cutscene or a transition, over the chat, while the hero is down, or
        // before the game's name font is loaded
        if (gm == null || camera == null || hero == null || TeammateIndicatorArt.NameFont == null ||
            gm.GameState != GlobalEnums.GameState.PLAYING || gm.IsInSceneTransition || gm.isPaused ||
            SSMP.Util.SceneUtil.IsNonGameplayScene(gm.sceneName) || (_chatOpen?.Invoke() ?? false) ||
            hero.cState.dead) {
            Fade(dt);
            return;
        }

        if (_canvas == null && !MakeCanvas()) return;
        var size = _canvas!.rect.size;
        if (size.x <= 0f || size.y <= 0f) {
            Fade(dt);
            return;
        }

        // markers along a vertical edge stack in y, along a horizontal one in x: two lists, each in its own pixels
        _vertical.Clear();
        _horizontal.Clear();
        _verticalMarkers.Clear();
        _horizontalMarkers.Clear();
        _doorMarkers.Clear();   // on-screen doorway markers: one row per interior, placed after
        var hasLocalMap = TryLocalMap(hero, gameMap, out var localMap);
        // inside an unmapped interior this hero still aims from the last place it stood on the map
        var localAim = hasLocalMap ? localMap : _lastMappedPos ?? default;
        var hasLocalAim = hasLocalMap || _lastMappedPos.HasValue;
        var mapScene = MapSceneName(gm, gameMap);
        var aspect = size.x / size.y;

        foreach (var player in _client.Players) {
            if (player.PlayerObject != null && player.PlayerObject == hero.gameObject) continue;
            // a teammate in another room is aimed by the map; one here, by their object
            var cross = !player.IsInLocalScene || player.PlayerObject == null;
            // a hero its own game hides (a stand-in plays its part or a boss watcher hides) gets no marker, unless
            // they are Rebind-downed in this room and waiting for rescue at their cocoon
            if (!cross && !SpriteShows(player.PlayerObject!) && !Rebind.IsDowned(player.Id)) {
                if (Markers.TryGetValue(player.Id, out var hidden)) ResetDoor(hidden);
                continue;
            }

            if (!Markers.TryGetValue(player.Id, out var marker)) marker = Add(player.Id);
            Look(marker, player);
            marker.MapAim = false;

            Vector3 view = default;   // every path that uses it assigns it first (the compiler cannot see that)
            if (cross) {
                _playerScenes.TryGetValue(player.Id, out var known);
                // a room transition briefly reports them in this room before their object arrives: skip, never
                // draw a fake room-centre arrow pointing left or right
                if (known != null && known.Scene == scene && !player.IsInLocalScene) {
                    ResetDoor(marker);
                    continue;
                }

                var resolved = false;
                // Priority 1: a doorway in this room that leads straight to their room (or to the room an
                // interior of theirs is anchored in), ahead of the icon, live place and room centre: a direct
                // connection's own door is the exact answer, the map's coarse offset is not
                var doorInfo = default(Door);
                if (known != null) {
                    var doorFound = !string.IsNullOrEmpty(known.Scene) && known.Scene != scene &&
                        TryDoor(scene, known.Scene, out doorInfo);
                    if (!doorFound && known.HasAnchor && known.AnchorScene != scene)
                        doorFound = TryDoor(scene, known.AnchorScene, out doorInfo);
                    if (doorFound) {
                        var v = camera.WorldToViewportPoint(doorInfo.Position);
                        // a point behind the camera projects mirrored: turn it back to its true side
                        if (v.z < 0f) v = new Vector3(1f - v.x, 1f - v.y, v.z);
                        if (float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z)) {
                            if (doorInfo.IsDoor) {
                                // an interior's ENTER doorway: just above it (a down arrow) while it is on
                                // screen, with its own band hysteresis; otherwise an edge arrow toward it
                                if (marker.DoorScene != known.Scene) {
                                    marker.DoorScene = known.Scene;   // a new interior: its band starts fresh
                                    marker.DoorShown = false;
                                }
                                var inside = v.z > 0f && v.x >= DoorBand && v.x <= 1f - DoorBand &&
                                    v.y >= DoorBand && v.y <= 1f - DoorBand;
                                var outside = v.z <= 0f || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f;
                                marker.DoorShown = marker.DoorShown ? !outside : inside;
                                if (marker.DoorShown) {
                                    // the door is on screen: gathered for its interior's row just above it
                                    marker.Wanted = true;
                                    marker.Shown = true;
                                    marker.Edge = Edge.Bottom;
                                    marker.DoorAt = new Vector2(v.x, v.y);
                                    _doorMarkers.Add(marker);
                                    LogAim(player.Id, mapScene, localAim, known.Scene, "door",
                                        new Vector2(v.x, v.y), v.x - 0.5f, v.y - 0.5f, Edge.Bottom, true);
                                    continue;
                                }
                                view = v;
                                LogAim(player.Id, mapScene, localAim, known.Scene, "door", new Vector2(v.x, v.y),
                                    v.x - 0.5f, v.y - 0.5f, TeammateIndicatorLayout.DominantEdge(v.x, v.y), true);
                            } else {
                                // a corridor exit: pinned to its gate's own edge at the doorway's coordinate
                                // while the archway is on screen (the arrow points straight out through it,
                                // never backwards up close), else an arrow toward the doorway
                                ResetDoor(marker);
                                var onScreen = TeammateIndicatorLayout.InView(v.x, v.y, v.z);
                                var gate = GateEdge(doorInfo.Gate, v.x, v.y);
                                var dx = v.x - 0.5f;
                                var dy = v.y - 0.5f;
                                if (onScreen) {
                                    var (px, py) = TeammateIndicatorLayout.Pinned(gate, v.x, v.y);
                                    view = new Vector3(px, py, 1f);
                                    // the arrow points straight out of that edge, whatever the stack does to
                                    // the marker's place along it
                                    var outward = TeammateIndicatorLayout.OutwardAngle(gate);
                                    marker.MapAim = true;
                                    marker.Aim = new Vector2(MathF.Cos(outward), MathF.Sin(outward));
                                    dx = marker.Aim.x;
                                    dy = marker.Aim.y;
                                } else {
                                    view = v;
                                }
                                LogAim(player.Id, mapScene, localAim, known.Scene, "exit", new Vector2(v.x, v.y),
                                    dx, dy, onScreen ? gate : TeammateIndicatorLayout.DominantEdge(v.x, v.y), false);
                            }
                            resolved = true;
                        }
                    }
                }

                if (!resolved) {
                    ResetDoor(marker);
                    if (!hasLocalAim) continue;

                    var target = default(Vector2);
                    var targetScene = known != null ? known.Scene : "";
                    var source = "";
                    if (_map != null && _map.TryGetEntry(player.Id, out var entry) && entry is { HasMapIcon: true } &&
                        float.IsFinite(entry.Position.X) && float.IsFinite(entry.Position.Y)) {
                        target = new Vector2(entry.Position.X, entry.Position.Y);   // the exact live icon
                        source = "icon";
                    } else if (known != null && known.HasMapPos && float.IsFinite(known.MapX) && float.IsFinite(known.MapY)) {
                        target = new Vector2(known.MapX, known.MapY);   // their exact live map place
                        source = "live";
                    } else if (known != null && RoomCenter(known, gameMap, out target)) {
                        source = "room";   // only their room is known: its centre is the honest point
                    } else if (known != null && known.HasAnchor) {
                        target = new Vector2(known.AnchorX, known.AnchorY);   // their last mapped place
                        targetScene = known.AnchorScene;
                        source = "anchor";
                    } else continue;

                    var dx = target.x - localAim.x;
                    var dy = target.y - localAim.y;
                    var (x, y, z) = TeammateIndicatorLayout.MapDirectionToViewport(dx, dy, 0f, 0f, aspect);
                    if (!float.IsFinite(x) || !float.IsFinite(y)) continue;
                    view = new Vector3(x, y, z);
                    // the arrow keeps the map's true direction, whatever the clamped or stacked place along
                    // the edge does to the angle read from it
                    marker.MapAim = true;
                    marker.Aim = new Vector2(x - 0.5f, y - 0.5f);
                    LogAim(player.Id, mapScene, localAim, targetScene, source, target, dx, dy,
                        TeammateIndicatorLayout.DominantEdge(x, y));
                }
            } else {
                ResetDoor(marker);
                view = camera.WorldToViewportPoint(player.PlayerObject!.transform.position);
                if (!float.IsFinite(view.x) || !float.IsFinite(view.y) || !float.IsFinite(view.z)) continue;
            }

            if (marker.Cross != cross) {   // same room <-> another room: place afresh instead of sliding across
                marker.Cross = cross;
                marker.Placed = false;
            }
            if (!float.IsFinite(marker.At.x) || !float.IsFinite(marker.At.y)) marker.Placed = false;
            marker.Shown = cross || TeammateIndicatorLayout.ShouldShow(marker.Shown, view.x, view.y, view.z);
            if (!marker.Shown) continue;

            marker.Wanted = true;
            marker.View = view;
            marker.Edge = TeammateIndicatorLayout.DominantEdge(view.x, view.y);
            var row = marker.Edge is Edge.Left or Edge.Right;
            var halfExtent = (row ? FigureHeight : ColumnWidth(marker)) / 2f;
            var marginX = row ? AcrossInset / size.x : TeammateIndicatorLayout.Margin(halfExtent, size.x);
            var marginY = row ? TeammateIndicatorLayout.Margin(halfExtent, size.y) : AcrossInset / size.y;
            var (along, across) = TeammateIndicatorLayout.Anchor(marker.Edge, view.x, view.y, marginX, marginY);
            marker.Across = across;
            if (row) {
                _vertical.Add(new Want(marker.Edge, along * size.y, player.Id, FigureHeight));
                _verticalMarkers.Add(marker);
            } else {
                _horizontal.Add(new Want(marker.Edge, along * size.x, player.Id, ColumnWidth(marker)));
                _horizontalMarkers.Add(marker);
            }
        }

        var stackedY = TeammateIndicatorLayout.Stack(_vertical, EdgeGap, 0f, size.y);
        var stackedX = TeammateIndicatorLayout.Stack(_horizontal, EdgeGap, 0f, size.x);
        for (var i = 0; i < _verticalMarkers.Count; i++) Place(_verticalMarkers[i], stackedY[i] / size.y, dt);
        for (var i = 0; i < _horizontalMarkers.Count; i++) Place(_horizontalMarkers[i], stackedX[i] / size.x, dt);
        PlaceDoors(_doorMarkers, size, dt);

        Fade(dt);
    }

    private static void ResetDoor(Marker marker) {
        marker.DoorShown = false;
        marker.DoorScene = "";
    }

    /// <summary>A canvas of this mod's own, as SSMP's UI is scaled, with no ray caster (it never takes a click).</summary>
    private static bool MakeCanvas() {
        _canvasObject = new GameObject("BossRule_Indicators", typeof(RectTransform));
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

    /// <summary>A marker for a player: its arrow, mask, dress and name, all off until first placed.</summary>
    private static Marker Add(ushort id) {
        var marker = new Marker { Id = id };
        marker.Root = new GameObject($"BossRule Teammate {id}", typeof(RectTransform));
        marker.Root.transform.SetParent(_canvas, false);
        marker.Rect = (RectTransform) marker.Root.transform;
        marker.Rect.anchorMin = marker.Rect.anchorMax = marker.Rect.pivot = new Vector2(0.5f, 0.5f);
        marker.Rect.sizeDelta = Vector2.zero;

        // dress under mask: their frames are the same 84x96, so the overlay lines up
        marker.Dress = TeammateIndicatorArt.AddImage(marker.Rect, "Dress", TeammateIndicatorArt.Dress);
        marker.Dress.rectTransform.sizeDelta = new Vector2(FigureWidth, FigureHeight);
        marker.Mask = TeammateIndicatorArt.AddImage(marker.Rect, "Mask", TeammateIndicatorArt.Mask);
        marker.Mask.rectTransform.sizeDelta = new Vector2(FigureWidth, FigureHeight);
        marker.Arrow = TeammateIndicatorArt.AddImage(marker.Rect, "Arrow", TeammateIndicatorArt.Arrow);
        marker.Arrow.rectTransform.sizeDelta = new Vector2(ArrowSize, ArrowSize);

        var nameObject = new GameObject("Name", typeof(RectTransform));
        nameObject.transform.SetParent(marker.Rect, false);
        marker.Name = nameObject.AddComponent<TextMeshProUGUI>();
        TeammateIndicatorArt.StyleName(marker.Name);
        marker.Name.rectTransform.sizeDelta = new Vector2(NameMaxWidth, NameHeight);

        marker.Root.SetActive(false);
        Markers[id] = marker;
        return marker;
    }

    /// <summary>Their name in its exact case, and their dress colour from their skin id.</summary>
    private static void Look(Marker marker, IClientPlayer player) {
        var font = TeammateIndicatorArt.NameFont;
        var changed = marker.NameText != player.Username;
        if (changed) {
            marker.NameText = player.Username;
            marker.Name.text = player.Username;   // exact case: never ToUpper
        }

        if (changed || marker.MeasuredFont != font) {
            marker.MeasuredFont = font;
            marker.NameWidth = Mathf.Clamp(marker.Name.preferredWidth, NameMinWidth, NameMaxWidth);
        }
        marker.Tint = TeammateIndicatorArt.DressTint(player.SkinId);
    }

    /// <summary>The stack's width, the wider of the figure and the name, on a top or bottom edge.</summary>
    private static float ColumnWidth(Marker marker) => Mathf.Max(FigureWidth, marker.NameWidth);

    /// <summary>Places and paints a wanted marker: its smoothed place and arrow angle, its parts arranged by edge.</summary>
    private static void Place(Marker marker, float along, float dt) {
        var (x, y) = TeammateIndicatorLayout.Point(marker.Edge, along, marker.Across);
        var angle = marker.MapAim
            ? TeammateIndicatorLayout.ArrowAngle(marker.Aim.x, marker.Aim.y, Screen.width, Screen.height)
            : TeammateIndicatorLayout.ArrowAngle(marker.View.x - x, marker.View.y - y, Screen.width, Screen.height);
        PlaceAt(marker, x, y, angle, dt);
    }

    /// <summary>Places and paints a wanted marker at a viewport point, its arrow at an angle, both smoothed.</summary>
    private static void PlaceAt(Marker marker, float x, float y, float angle, float dt) {
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvas,
                new Vector2(x * Screen.width, y * Screen.height), null, out var local)) {
            var step = 1f - Mathf.Exp(-Smooth * dt);
            if (marker.Placed) {
                marker.At = Vector2.Lerp(marker.At, local, step);
                marker.Angle = TeammateIndicatorLayout.ApproachAngle(marker.Angle, angle, Smooth, dt);
            } else {
                marker.At = local;
                marker.Angle = angle;
                marker.Placed = true;
            }
        }

        Arrange(marker);
        if (!marker.Root.activeSelf) marker.Root.SetActive(true);
        marker.Alpha = TeammateIndicatorLayout.AlphaStep(marker.Alpha, true, dt);
        marker.Rect.anchoredPosition = marker.At;
        // only the arrow turns: mask, dress and name stay upright
        marker.Arrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, marker.Angle * Mathf.Rad2Deg);
        Paint(marker);
    }

    /// <summary>
    /// The on-screen doorway markers, one row per interior: each interior's markers side by side, symmetric around
    /// its doorway and in player-id order, so two or three teammates inside one interior never draw atop each other.
    /// The whole arrow-figure-name column stays on screen and at one height, arrow turned straight down at the door,
    /// smoothed like every other marker.
    /// </summary>
    private static void PlaceDoors(List<Marker> doors, Vector2 size, float dt) {
        if (doors.Count == 0) return;
        doors.Sort((a, b) =>
            a.DoorScene == b.DoorScene ? a.Id.CompareTo(b.Id) : string.CompareOrdinal(a.DoorScene, b.DoorScene));
        var top = (ArrowSize / 2f + Gap + FigureHeight + Gap + NameHeight) / size.y;
        for (var start = 0; start < doors.Count;) {
            var end = start + 1;
            while (end < doors.Count && doors[end].DoorScene == doors[start].DoorScene) end++;
            _doorWants.Clear();
            for (var k = start; k < end; k++)
                _doorWants.Add(new Want(Edge.Bottom, 0f, doors[k].Id, ColumnWidth(doors[k])));
            var door = doors[start].DoorAt;
            var at = TeammateIndicatorLayout.CenterRow(_doorWants, door.x * size.x, EdgeGap, 0f, size.x);
            var y = Mathf.Min(door.y + DoorLift / size.y, 1f - top);
            for (var k = 0; k < _doorWants.Count; k++) PlaceAt(doors[start + k], at[k] / size.x, y, -MathF.PI / 2f, dt);
            start = end;
        }
    }

    /// <summary>Every marker not placed this frame fades out, and is off once it is gone.</summary>
    private static void Fade(float dt) {
        foreach (var marker in Markers.Values) {
            if (marker.Wanted) continue;
            marker.Alpha = TeammateIndicatorLayout.AlphaStep(marker.Alpha, false, dt);
            Paint(marker);
            if (marker.Alpha > 0f) continue;
            marker.Alpha = 0f;
            marker.Placed = false;   // next time it appears, at once at its place
            if (marker.Root.activeSelf) marker.Root.SetActive(false);
        }
    }

    /// <summary>
    /// The marker's parts for its edge, the arrow outermost and the name inward: left to right on the left edge,
    /// right to left on the right one, and arrow, figure, name downward (or upward) on the top (or bottom) one.
    /// </summary>
    private static void Arrange(Marker marker) {
        if (marker.Arranged == marker.Edge) return;
        marker.Arranged = marker.Edge;
        var arrow = marker.Arrow.rectTransform;
        arrow.pivot = new Vector2(0.5f, 0.5f);   // rotation keeps the triangle centered on the row or column
        arrow.anchoredPosition = Vector2.zero;
        var mask = marker.Mask.rectTransform;
        var dress = marker.Dress.rectTransform;
        var name = marker.Name.rectTransform;
        var inner = ArrowSize / 2f + Gap;   // the centered arrow's inner edge, then the gap
        switch (marker.Edge) {
            case Edge.Left:
                mask.pivot = dress.pivot = new Vector2(0f, 0.5f);
                mask.anchoredPosition = dress.anchoredPosition = new Vector2(inner, 0f);
                name.pivot = new Vector2(0f, 0.5f);
                name.anchoredPosition = new Vector2(inner + FigureWidth + Gap, 0f);
                marker.Name.alignment = TextAlignmentOptions.Left;
                break;
            case Edge.Right:
                mask.pivot = dress.pivot = new Vector2(1f, 0.5f);
                mask.anchoredPosition = dress.anchoredPosition = new Vector2(-inner, 0f);
                name.pivot = new Vector2(1f, 0.5f);
                name.anchoredPosition = new Vector2(-(inner + FigureWidth + Gap), 0f);
                marker.Name.alignment = TextAlignmentOptions.Right;
                break;
            case Edge.Top:
                mask.pivot = dress.pivot = new Vector2(0.5f, 1f);
                mask.anchoredPosition = dress.anchoredPosition = new Vector2(0f, -inner);
                name.pivot = new Vector2(0.5f, 1f);
                name.anchoredPosition = new Vector2(0f, -(inner + FigureHeight + Gap));
                marker.Name.alignment = TextAlignmentOptions.Center;
                break;
            default:
                mask.pivot = dress.pivot = new Vector2(0.5f, 0f);
                mask.anchoredPosition = dress.anchoredPosition = new Vector2(0f, inner);
                name.pivot = new Vector2(0.5f, 0f);
                name.anchoredPosition = new Vector2(0f, inner + FigureHeight + Gap);
                marker.Name.alignment = TextAlignmentOptions.Center;
                break;
        }
    }

    /// <summary>The marker's parts at its opacity: the mask never tinted, the dress in the player's colour, the name off-white.</summary>
    private static void Paint(Marker marker) {
        var alpha = marker.Alpha;
        marker.Arrow.color = new Color(1f, 1f, 1f, alpha);
        marker.Mask.color = new Color(1f, 1f, 1f, alpha);
        marker.Dress.color = new Color(marker.Tint.r, marker.Tint.g, marker.Tint.b, alpha);
        var name = TeammateIndicatorArt.NameColor;
        marker.Name.color = new Color(name.r, name.g, name.b, alpha);
    }

    /// <summary>
    /// This game's scene, zone, exact map place and anchor to the others: on connect, on every scene or zone change,
    /// and while in a mapped scene, throttled to twice a second, only once the hero moved 0.05 map units. The anchor
    /// (the last mapped place) updates only in a mapped scene, so walking between nested unmapped rooms never
    /// overwrites the doorway the others aim at. The server keeps each player's last one and hands a snapshot to
    /// whoever joins.
    /// </summary>
    private static void SendOwn(GameManager? gm, GameMap? gameMap, HeroController? hero) {
        if (hero == null || gm == null || !TeammateIndicatorLayout.ShouldSendPlayerScene(
                SendScene != null,
                gm.sceneName,
                gm.GameState == GlobalEnums.GameState.PLAYING,
                gm.IsInSceneTransition,
                SSMP.Util.SceneUtil.IsNonGameplayScene(gm.sceneName))) {
            return;
        }

        var scene = gm.sceneName;
        var mapScene = MapSceneName(gm, gameMap);
        var zone = MapZoneOf(gameMap);
        var mapped = TryLocalMap(hero, gameMap, out var at);
        if (mapped) {
            _lastMappedPos = at;
            _lastMappedScene = scene;
        }

        var changed = !_sent || _sentScene != scene || _sentMapScene != mapScene || _sentZone != zone;
        var moved = mapped && (!_sentHasMap || (at - _sentMapPos).sqrMagnitude >= 0.05f * 0.05f);
        if (!changed && !(moved && Time.unscaledTime >= _nextLiveSend)) return;

        _sent = true;
        _sentScene = scene;
        _sentMapScene = mapScene;
        _sentZone = zone;
        _sentHasMap = mapped;
        if (mapped) {
            _sentMapPos = at;
            _nextLiveSend = Time.unscaledTime + 0.5f;
        }
        SendScene!(new PlayerScene {
            Scene = scene,
            MapScene = mapScene,
            MapZone = zone,
            HasMapPos = mapped,
            MapX = mapped ? at.x : 0f,
            MapY = mapped ? at.y : 0f,
            HasAnchor = _lastMappedPos.HasValue,
            AnchorScene = _lastMappedPos.HasValue ? _lastMappedScene : "",
            AnchorX = _lastMappedPos?.x ?? 0f,
            AnchorY = _lastMappedPos?.y ?? 0f
        });
    }

    /// <summary>The scene name the map knows this game by (MapManager's: an overridden name, or the Dust Maze's marker).</summary>
    private static string MapSceneName(GameManager gm, GameMap? gameMap) {
        if (gameMap == null) return gm.sceneName;
        if (!string.IsNullOrEmpty(gameMap.overriddenSceneName)) return gameMap.overriddenSceneName;
        if (MazeController.NewestInstance && !MazeController.NewestInstance.IsCapScene) return "DustMazeCompassMarker";
        return gm.sceneName;
    }

    /// <summary>The map zone this game shows, as MapManager reads it (its own zone, or an overridden scene's).</summary>
    private static int MapZoneOf(GameMap? gameMap) {
        if (gameMap == null) return -1;
        if (!string.IsNullOrEmpty(gameMap.overriddenSceneName)) return (int) gameMap.overriddenSceneRegion;
        return (int) gameMap.currentSceneMapZone;
    }

    /// <summary>
    /// This hero's place on the game's unified map, exactly as SSMP's MapManager computes it for the compass
    /// (SSMP/SSMP/Game/Client/MapManager.cs:151-199): null-guarded, the overridden scene name, the Dust Maze's marker
    /// scene, and the current scene's map zone and size.
    /// </summary>
    private static bool TryLocalMap(HeroController hero, GameMap? gameMap, out Vector2 position) =>
        TryMapPoint(hero.transform.position, gameMap, out position);

    private static (string? Name, int Zone, GameMapScene? Scene, GameObject? Object, Vector2 At, float Until) _mapRoom;

    /// <summary>
    /// A world point's place on the game's unified map, in the same map-local space SSMP's icons use as their
    /// localPosition: the shared truth of the off-screen markers and the in-map pins.
    /// </summary>
    internal static bool TryMapPoint(Vector3 worldPosition, GameMap? gameMap, out Vector2 position) {
        position = default;
        var gm = GameManager.SilentInstance;
        if (gameMap == null || gm == null) return false;

        // (0.3.52) the room is looked up once a second and as it changes, not twice a frame: the game goes through the names
        // of all the zone's rooms, 430 KB of strings a second
        var zone = MapZoneOf(gameMap);
        var name = MapSceneName(gm, gameMap);
        if (_mapRoom.Name != name || _mapRoom.Zone != zone || _mapRoom.Object is not null && !_mapRoom.Object || Time.unscaledTime >= _mapRoom.Until) {
            gameMap.GetSceneInfo(name, (GlobalEnums.MapZone) zone, out var found, out var foundObject, out var foundAt);
            _mapRoom = (name, zone, found, foundObject, foundAt, Time.unscaledTime + 1f);
        }

        if (_mapRoom.Object == null) return false;
        position = gameMap.GetMapPosition((Vector2) worldPosition, _mapRoom.Scene, _mapRoom.Object,
            _mapRoom.At, gameMap.currentSceneSize);
        return float.IsFinite(position.x) && float.IsFinite(position.y);
    }

    /// <summary>What another player's game last said of its scene and map place (the map pins read it too).</summary>
    internal static PlayerScene? KnownScene(ushort id) => _playerScenes.TryGetValue(id, out var known) ? known : null;

    /// <summary>
    /// A teammate's room centre on the map, when their room is mapped and they have not told us an exact place:
    /// the scene's own point out of GetSceneInfo, the same map-local space as this hero's position reads.
    /// </summary>
    internal static bool RoomCenter(PlayerScene known, GameMap? gameMap, out Vector2 position) {
        position = default;
        var mapRoom = known.MapScene.Length > 0 ? known.MapScene : known.Scene;
        if (gameMap == null || mapRoom.Length == 0 || known.HasMapPos) return false;
        var zone = known.MapZone >= 0 && Enum.IsDefined(typeof(GlobalEnums.MapZone), (GlobalEnums.MapZone) known.MapZone)
            ? (GlobalEnums.MapZone) known.MapZone
            : gameMap.GetMapZoneFromSceneName(mapRoom);
        gameMap.GetSceneInfo(mapRoom, zone, out _, out var sceneObject, out var scenePos);
        if (sceneObject == null) return false;
        // the room's own place on the map, exactly as GetSceneInfo reads it: the same local space GetMapPosition
        // returns for this hero (the scene object's world position is offset by the whole pannable map hierarchy)
        position = scenePos;
        return float.IsFinite(position.x) && float.IsFinite(position.y);
    }

    /// <summary>One doorway: where it is, whether it is a door (an interior's ENTER/exit), and its gate side.</summary>
    private readonly struct Door {
        public readonly Vector3 Position;
        public readonly bool IsDoor;
        public readonly GlobalEnums.GatePosition Gate;

        public Door(Vector3 position, bool isDoor, GlobalEnums.GatePosition gate) {
            Position = position;
            IsDoor = isDoor;
            Gate = gate;
        }
    }

    /// <summary>One room's doorways by target scene, and when they were scanned (a miss may re-scan, off the frame).</summary>
    private sealed class DoorCache {
        public float BuiltAt;
        public readonly Dictionary<string, Door> ByTarget = new();
    }

    /// <summary>
    /// One room's doorways by the scene they lead to, built once per room (never a FindObjectsOfType per frame):
    /// when several doors lead to one scene, the one nearest the hero when the room was first looked at. The game's
    /// own TransitionPoint carries the target scene, the gate side (from its name) and whether it is a door, so an
    /// ENTER door into an interior is found exactly. A target that is not there re-scans the room at most every 2 s
    /// (a door may appear later, e.g. a secret exit), so a miss never costs a search per frame.
    /// </summary>
    private static bool TryDoor(string scene, string targetScene, out Door door) {
        door = default;
        if (string.IsNullOrEmpty(targetScene)) return false;
        if (!_doors.TryGetValue(scene, out var cache)) {
            cache = BuildDoors(scene);
            _doors[scene] = cache;
        }
        if (cache.ByTarget.TryGetValue(targetScene, out door)) return true;
        if (Time.unscaledTime - cache.BuiltAt < 2f) return false;
        cache = BuildDoors(scene);
        _doors[scene] = cache;
        return cache.ByTarget.TryGetValue(targetScene, out door);
    }

    /// <summary>Every active TransitionPoint in one room, by target scene, the one nearest the hero per scene.</summary>
    private static DoorCache BuildDoors(string scene) {
        var cache = new DoorCache { BuiltAt = Time.unscaledTime };
        var hero = HeroController.SilentInstance;
        var at = hero != null ? (Vector2) hero.transform.position : Vector2.zero;
        foreach (var point in UnityEngine.Object.FindObjectsByType<TransitionPoint>(FindObjectsSortMode.None)) {
            if (point == null || point.gameObject.scene.name != scene || string.IsNullOrEmpty(point.targetScene))
                continue;
            var gate = point.GetGatePosition();
            var door = new Door(point.transform.position, gate == GlobalEnums.GatePosition.door, gate);
            if (!cache.ByTarget.TryGetValue(point.targetScene, out var old) ||
                ((Vector2) door.Position - at).sqrMagnitude < ((Vector2) old.Position - at).sqrMagnitude)
                cache.ByTarget[point.targetScene] = door;
        }
        return cache;
    }

    /// <summary>The screen edge a corridor exit faces (its gate side), else the dominant edge of its point.</summary>
    private static Edge GateEdge(GlobalEnums.GatePosition gate, float x, float y) => gate switch {
        GlobalEnums.GatePosition.top => Edge.Top,
        GlobalEnums.GatePosition.right => Edge.Right,
        GlobalEnums.GatePosition.left => Edge.Left,
        GlobalEnums.GatePosition.bottom => Edge.Bottom,
        _ => TeammateIndicatorLayout.DominantEdge(x, y)
    };

    /// <summary>
    /// One line when a cross-scene aim's resolved room or source changes (never per frame): the numbers behind the
    /// arrow, so a wrong direction is read from the log instead of guessed. A doorway aim also names whether it is a
    /// door (an interior's ENTER/exit) or a corridor exit.
    /// </summary>
    private static void LogAim(ushort id, string localScene, Vector2 localPos, string remoteScene, string source,
        Vector2 remotePos, float dx, float dy, Edge edge, bool? doorIsDoor = null) {
        var now = (Local: localScene, Remote: remoteScene, Source: source);
        if (_aimLog.TryGetValue(id, out var last) && last == now) return;
        _aimLog[id] = now;
        Debug.Log($"[BossRule] Aim of {id}: local {localScene} {localPos} remote {remoteScene} ({source}) {remotePos} " +
            $"d {dx},{dy} edge {edge}" + (doorIsDoor.HasValue ? $" door {doorIsDoor.Value}" : ""));
    }

    /// <summary>
    /// Whether a teammate's hero shows in this room: her mesh, or the tool sprite that shows her pose instead
    /// (HeroShows.Shows, on their object rather than the local hero).
    /// </summary>
    private static bool SpriteShows(GameObject heroObject) {
        if (heroObject.GetComponent<MeshRenderer>() is not { enabled: false }) return true;
        return heroObject.transform.Find("Tool Effects/Tool Hornet") is { } tool && tool.gameObject.activeInHierarchy &&
               tool.GetComponent<MeshRenderer>() is { enabled: true };
    }
}
