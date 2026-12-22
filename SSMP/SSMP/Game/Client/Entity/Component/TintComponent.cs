using SSMP.Game.Client.Entity.Action;
using SSMP.Networking.Client;
using SSMP.Networking.Packet.Data;
using UnityEngine;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (Silkbound) The colour an enemy's sprite has settled on. The colour a state sets is sent as it is set, but not one set
/// before the friend's game had the copy (the Crow Court's waiting crows are dark, and were bright in the friend's game),
/// nor one a fade left behind. A colour still changing is not sent: the copy plays the fade itself.
/// </summary>
internal class TintComponent : EntityComponent {
    /// <summary>How long a colour must stay to count as settled.</summary>
    private const float SettledAfter = 0.25f;

    private readonly HostClientPair<tk2dBaseSprite> _sprite;

    private Color _last;
    private Color? _sent;
    private float _since;

    public TintComponent(
        NetClient netClient,
        ushort entityId,
        HostClientPair<GameObject> gameObject,
        HostClientPair<tk2dBaseSprite> sprite
    ) : base(netClient, entityId, gameObject) {
        _sprite = sprite;
    }

    /// <inheritdoc />
    public override void OnUpdate() {
        if (IsControlled || _sprite.Host == null) return;

        var color = _sprite.Host.color;
        if (color != _last) {
            _last = color;
            _since = Time.time;
        } else if (color != _sent && Time.time - _since >= SettledAfter) {
            Send(color);
        }
    }

    /// <inheritdoc />
    protected override void InitializeHost() {
        if (_sprite.Host != null) Send(_last = _sprite.Host.color);
    }

    private void Send(Color color) {
        _sent = color;
        var data = new EntityNetworkData { Type = EntityComponentType.Tint };
        EntityFsmActions.WriteColor(data, color);
        SendData(data);
    }

    /// <inheritdoc />
    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        var color = EntityFsmActions.ReadColor(data);
        // the hidden original too: it is the one seen after a take-over
        foreach (var sprite in new[] { _sprite.Host, _sprite.Client }) {
            if (sprite == null) continue;
            EntityFsmActions.EndTween(sprite);
            sprite.color = color;
        }
    }

    /// <inheritdoc />
    public override void Destroy() {
    }
}
