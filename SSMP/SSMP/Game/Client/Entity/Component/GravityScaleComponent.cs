using SSMP.Networking.Client;
using SSMP.Networking.Packet.Data;
using UnityEngine;

namespace SSMP.Game.Client.Entity.Component;

/// <inheritdoc />
/// This component manages the gravity scale of an entity, and (0.3.51) its body type (dynamic, kinematic).
internal class GravityScaleComponent : EntityComponent {
    /// <summary>
    /// The host <see cref="Rigidbody2D"/> unity component of the entity.
    /// </summary>
    private readonly Rigidbody2D _rigidbody;

    /// <summary>
    /// The last value of the gravity scale.
    /// </summary>
    private float _lastScale;

    /// <summary>
    /// The gravity scale received from updates to this component. Used to keep track of the gravity scale as we
    /// cannot apply it the rigidbody of our host object as long as the host object is not active.
    /// </summary>
    private float? _receivedGravityScale;

    /// <summary>(0.3.51) The body type last sent or received; null before the first.</summary>
    private RigidbodyType2D? _lastType;

    /// <summary>(0.3.51) The body type in the game that ran the enemy last; null when none was told.</summary>
    private RigidbodyType2D? _receivedType;

    public GravityScaleComponent(
        NetClient netClient,
        ushort entityId,
        HostClientPair<GameObject> gameObject,
        Rigidbody2D rigidbody
    ) : base(netClient, entityId, gameObject) {
        _rigidbody = rigidbody;
        _lastScale = rigidbody.gravityScale;
    }

    /// <summary>
    /// Callback for checking the gravity scale each update.
    /// </summary>
    /// <inheritdoc />
    public override void OnUpdate() {
        if (IsControlled) {
            return;
        }

        if (GameObject.Host == null) {
            return;
        }

        if (_receivedGravityScale.HasValue && GameObject.Host.activeInHierarchy) {
            _rigidbody.gravityScale = _receivedGravityScale.Value;
            _receivedGravityScale = null;
        }

        var newGravityScale = _rigidbody.gravityScale;
        var newType = _rigidbody.bodyType;
        // the first look is always told: another game's original is as its room placed it
        if (!newGravityScale.Equals(_lastScale) || newType != _lastType) {
            _lastScale = newGravityScale;
            _lastType = newType;

            var data = new EntityNetworkData {
                Type = EntityComponentType.GravityScale
            };
            data.Packet.Write(newGravityScale);
            data.Packet.Write((byte) newType);

            SendData(data);
        }
    }

    /// <inheritdoc />
    protected override void InitializeHost() {
    }

    /// <inheritdoc />
    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        if (!IsControlled) {
            return;
        }

        _receivedGravityScale = _lastScale = data.Packet.ReadFloat();
        _receivedType = _lastType = (RigidbodyType2D) data.Packet.ReadByte();
    }

    /// <summary>
    /// (0.3.51) This game runs the enemy from now: its original, which ran none of its states here, gets the gravity it has
    /// in the last runner's game, before the state it goes on from is entered (that one's own setting counts). An enemy
    /// that starts over (<paramref name="fresh"/>) keeps its room's. The Coral King, whose script gives him his gravity as
    /// he comes in, jumped out of the room after the host had left and never landed.
    /// </summary>
    /// <returns>The body type it has there, for the takeover to set; null when it is to work it out itself
    /// (<see cref="TakeoverBodies"/>).</returns>
    public RigidbodyType2D? TakeOver(bool fresh) {
        if (_receivedGravityScale is not { } scale || _rigidbody == null) return null;
        if (!fresh) _rigidbody.gravityScale = scale;
        // one an inactive body does not take is set once it is on (OnUpdate)
        if (fresh || _rigidbody.gravityScale.Equals(scale)) _receivedGravityScale = null;
        return fresh ? null : _receivedType;
    }

    /// <inheritdoc />
    public override void Destroy() {
    }
}
