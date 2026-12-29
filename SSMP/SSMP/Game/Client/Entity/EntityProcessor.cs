using System;
using System.Collections.Generic;
using System.Linq;
using SSMP.Networking.Client;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

// ReSharper disable ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
// ReSharper disable NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider
// adding the 'required' modifier or declaring as nullable.
#pragma warning disable CS8625 // Cannot convert null literal to non-nullable reference type.

namespace SSMP.Game.Client.Entity;

/// <summary>
/// Data processing class that receives a set of parameters and processing a given game object into an entity if
/// applicable. Will recursively process children of the game object as well and report success and the list of
/// entities created.
/// </summary>
internal class EntityProcessor {
    /// <summary>
    /// Reference to the dictionary of entities from the entity manager.
    /// </summary>
    private static Dictionary<ushort, Entity> _entities;

    /// <summary>
    /// The net client used to pass onto constructed entities.
    /// </summary>
    private static NetClient _netClient;

    /// <summary>
    /// The last used entity ID.
    /// </summary>
    private static ushort _lastId;

    /// <summary>
    /// The game object to process.
    /// </summary>
    public GameObject GameObject { get; init; }

    /// <summary>
    /// Whether the local client is the scene host.
    /// </summary>
    public bool IsSceneHost { get; init; }

    /// <summary>
    /// Whether the scene host is determined for this scene locally.
    /// </summary>
    public bool IsSceneHostDetermined { get; init; }

    /// <summary>
    /// (0.3.49) The room's scene host epoch: an enemy spawned mid-fight sends its clips under it. Under 0, a player who
    /// came in later (following from the room's epoch) dropped them all as an older run's.
    /// </summary>
    public uint SceneHostEpoch { get; init; }

    /// <summary>
    /// Whether the processing of this entity should happen under the assumption that was a late load of the
    /// game object.
    /// </summary>
    public bool LateLoad { get; init; }

    /// <summary>
    /// Whether IDs should be derived from stable scene object data instead of discovery order.
    /// </summary>
    public bool UseStableSceneId { get; init; }

    /// <summary>
    /// Whether the game object was spawned and should have the designated ID.
    /// </summary>
    public ushort? SpawnedId { get; init; }

    /// <summary>
    /// The list of entities that were created during the processing.
    /// </summary>
    public List<Entity> Entities { get; } = new();

    /// <summary>
    /// Whether the processing of the entity was a success.
    /// </summary>
    public bool Success => Entities.Count > 0;

    /// <summary>
    /// Initialize the entity processor with a reference to the entity dict and the net client.
    /// </summary>
    /// <param name="entities">A reference to the dictionary of entities from the entity manager.</param>
    /// <param name="netClient">The net client instance to pass onto constructed entities.</param>
    public static void Initialize(Dictionary<ushort, Entity> entities, NetClient netClient) {
        _entities = entities;
        _netClient = netClient;

        UnityEngine.SceneManagement.SceneManager.activeSceneChanged += (_, _) => { _lastId = 0; };
    }

    /// <summary>
    /// Process the game object set in this instance with the parameter set in this instance.
    /// </summary>
    /// <returns>The instance of this class for convenience.</returns>
    public EntityProcessor Process() {
        Process(GameObject);
        return this;
    }

    /// <summary>
    /// Process the given game object to (potentially) become an entity. Check for child objects as well and will
    /// recursively process those.
    /// </summary>
    /// <param name="gameObject">The game object to process.</param>
    /// <param name="entries">Entity registry entries to check against for the entity or null to use all
    /// top-level entries.</param>
    /// <param name="parentClientObject">The client object of the parent entity for this entity or null if no such
    /// parent exists.</param>
    private void Process(
        GameObject gameObject,
        IEnumerable<EntityRegistryEntry> entries = null,
        GameObject parentClientObject = null
    ) {
        EntityRegistryEntry foundEntry;

        // If the given entries are null, query the entity registry for all top-level entries
        // Otherwise only use the given entries (used for child entities)
        if (entries == null) {
            // a room's own enemy the registry doesn't name (a game update's) is shared too: TryGetUnlisted
            if (!EntityRegistry.TryGetEntry(gameObject, out foundEntry) &&
                !(UseStableSceneId && EntityRegistry.TryGetUnlisted(gameObject, out foundEntry))) {
                return;
            }
        } else {
            if (!EntityRegistry.TryGetEntry(entries, gameObject, out foundEntry)) {
                return;
            }
        }

        ushort id;

        // If a spawned ID is defined we check whether an entity with the given ID already exists
        // Otherwise we find a new ID that isn't used yet
        if (SpawnedId.HasValue && gameObject == GameObject) {
            id = SpawnedId.Value;

            if (_entities.ContainsKey(id)) {
                Logger.Warn(
                    $"Tried registering entity with forced ID ({id}), but an entity with the ID already exists"
                );
                return;
            }
        } else if (UseStableSceneId) {
            id = GetStableSceneId(gameObject);

            // (Silkbound) An id is 16 bits, so in a big room two enemies can hash alike (and two of one name at one place
            // always do). The second took none: each game ran its own, unshared, beside the others'. It is hashed again.
            // shortcut: every game scans a room in the same order, so the same one of the two comes second; sort them by
            // place if two games are ever seen to disagree
            for (var again = 1; _entities.TryGetValue(id, out var existingEntity); again++) {
                if (existingEntity.Object.Host == gameObject) return;
                var taken = id;
                id = GetStableSceneId(gameObject, again);
                Logger.Info($"(coop) id {taken} is another enemy's: '{gameObject.name}' takes {id}");
            }
        } else {
            if (_entities.Count >= ushort.MaxValue) {
                Logger.Error("Could not register entity because ID space is full!");
                return;
            }

            // First find a usable ID that is not registered to an entity already
            while (_entities.ContainsKey(_lastId)) {
                _lastId++;
            }

            id = _lastId;
            _lastId++;
        }

        // Get the array of component types for the entity or create an empty one if it is null
        var componentTypes = foundEntry.ComponentTypes ?? [];

        // Depending on whether a parent object was given we create the entity with this parent object
        Entity entity;
        if (parentClientObject == null) {
            Logger.Info($"Registering entity ({foundEntry.Type}) '{gameObject.name}' with ID '{id}'");

            entity = new Entity(
                _netClient,
                id,
                foundEntry.Type,
                gameObject,
                types: componentTypes
            );
        } else {
            Logger.Info(
                $"Registering entity ({foundEntry.Type}) '{gameObject.name}' with ID '{id}' with parent: {parentClientObject.name}"
            );

            // Find the correct child of the client object of the parent entity
            var clientObject = parentClientObject.GetChildren()
                                                 .FirstOrDefault(c => {
                                                         if (Entities.Any(processedEntity =>
                                                                 processedEntity.Object.Client == c
                                                             )) {
                                                             return false;
                                                         }

                                                         return c.name.Contains(foundEntry.BaseObjectName);
                                                     }
                                                 );
            if (clientObject == null) {
                Logger.Warn("Could not find child of client object of parent entity");
                return;
            }

            Logger.Debug(
                $"Found child of client object of parent entity: {clientObject.name}, {clientObject.GetInstanceID()}"
            );

            entity = new Entity(
                _netClient,
                id,
                foundEntry.Type,
                gameObject,
                clientObject,
                componentTypes
            );
        }

        _entities[id] = entity;

        Entities.Add(entity);

        // If this entry has child entries, we recursively check the children of the object as well
        if (foundEntry.Children != null) {
            foreach (var childObj in gameObject.GetChildren()) {
                Process(childObj, foundEntry.Children, entity.Object.Client);
            }
        }

        if (LateLoad && IsSceneHostDetermined) {
            if (IsSceneHost) {
                // Since this is a late load it needs to be initialized as host if we are the scene host
                entity.InitializeHost(SceneHostEpoch);
            } else {
                // (0.3.52) told that it follows, as the room's first ones are: until then it holds back whatever switches its
                // original on (OnDoActivateGameObject), also once this game had taken it over
                entity.InitializeClient(SceneHostEpoch);

                // Since this is a late load we need to update the 'active' state of the entity
                entity.UpdateIsActive(true);
            }
        }
    }

    /// <summary>
    /// Creates the same ID for a static scene object even when another client has a different set or discovery order.
    /// </summary>
    /// <param name="again">(Silkbound) How many ids before this one were other objects' (<see cref="PreMadeIds.Again"/>).</param>
    private static ushort GetStableSceneId(GameObject gameObject, int again = 0) {
        var hierarchy = new Stack<Transform>();

        for (var current = gameObject.transform; current != null; current = current.parent) {
            hierarchy.Push(current);
        }

        if (gameObject.GetComponent<FlockFlyer>() != null && FlockCopies.TracksFlockCopies()) {
            return FlockCopies.Id(PreMadeIds.Again(gameObject.scene.name, again), hierarchy.Select(t => (t.name, t.GetSiblingIndex())));
        }

        // (coop) an object a scene object made on Awake is hashed from its maker (PreMadeIds)
        var maker = MakerOf(gameObject);
        return PreMadeIds.Hash(PreMadeIds.Again(gameObject.scene.name, again), PreMadeIds.Chain(Chain(gameObject.transform), maker ? MakerChain(maker) : null));

        static List<(string Name, float X, float Y, float Z)> Chain(Transform leaf) {
            var chain = new List<(string Name, float X, float Y, float Z)>();
            for (var current = leaf; current != null; current = current.parent) {
                var position = current.localPosition;
                // (Silkbound) without its depth: the game gives some a random one as the room loads (Cog_05's flies, the
                // Crawfather's chains), so each game had another id for them and the friend never saw them
                chain.Insert(0, (current.name, position.x, position.y, 0f));
            }

            return chain;
        }

        // the maker by names and sibling places only: its corpse's place differed between the two games when the gnats
        // registered (gnat_ids' first green, 2026-11-14_005543: no two ids alike)
        static List<(string Name, float X, float Y, float Z)> MakerChain(Transform leaf) {
            var chain = new List<(string Name, float X, float Y, float Z)>();
            for (var current = leaf; current != null; current = current.parent) {
                chain.Insert(0, (current.name, current.GetSiblingIndex(), 0f, 0f));
            }

            return chain;
        }
    }

    // (coop) each object made by a PreInstantiateGameObject, by the object that made it; read once a frame
    private static Dictionary<GameObject, Transform> _makers = new();
    private static int _makersFrame = -1;

    /// <summary>(coop) The scene object whose PreInstantiateGameObject made this root object on Awake, or null.</summary>
    private static Transform MakerOf(GameObject gameObject) {
        if (gameObject.transform.parent != null) return null;
        if (_makersFrame != Time.frameCount) {
            _makersFrame = Time.frameCount;
            _makers = new Dictionary<GameObject, Transform>();
            foreach (var pre in UnityEngine.Object.FindObjectsByType<PreInstantiateGameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
                if (pre.InstantiatedGameObject) _makers[pre.InstantiatedGameObject] = pre.transform;
            }
        }

        return _makers.TryGetValue(gameObject, out var maker) ? maker : null;
    }
}
