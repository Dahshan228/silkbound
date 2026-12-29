using System.Collections.Generic;
using System.Runtime.CompilerServices;
using SSMP.Networking.Packet.Data;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (coop) The order of a component's numbered updates. SSMP sends entity data reliably: the data of a lost packet is
/// sent again later, after newer updates, and a copy given it went back to where the scene host's thing was a moment
/// before (with 1% of the friend's packets lost, the Vampire Gnat's sickle jumped 8 units back for a tenth of a second,
/// and its FSMs were given the older states again).
/// </summary>
internal static class UpdateOrder {
    /// <summary>
    /// How many numbers back an update is still a resend of one already overtaken; further back is another sender's
    /// numbering (a new scene host whose first update came before this game reset its last number).
    /// </summary>
    public const int Window = 64;

    /// <summary>
    /// Whether the update numbered <paramref name="number"/> is the last one applied (<paramref name="last"/>, -1 for
    /// none) or older: a resend, to drop.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool IsStale(ushort number, int last) => last >= 0 && (ushort) (last - number) < Window;

    /// <summary>
    /// (0.3.49) Whether the type's data is all of its state each time, so only the newest counts. Not the FSM's actions,
    /// health, deaths or sounds: each of those is something that happened.
    /// </summary>
    public static bool KeepsLatest(EntityComponentType type) => type is
        EntityComponentType.Invincibility or EntityComponentType.Rotation or EntityComponentType.Collider or
        EntityComponentType.DamageHero or EntityComponentType.MeshRenderer or EntityComponentType.Velocity or
        EntityComponentType.GravityScale or EntityComponentType.ZPosition or EntityComponentType.ChildrenActivation or
        EntityComponentType.SpriteRenderer or EntityComponentType.Layer or EntityComponentType.ChildPlaces or
        EntityComponentType.BodyBox or EntityComponentType.Interactables or EntityComponentType.Flock or
        EntityComponentType.WhalePose or EntityComponentType.Tint or EntityComponentType.LoopingEffects;

    /// <summary>
    /// (0.3.49) Whether newer data of this type from the same player was already applied; if not, this is now the newest.
    /// A lost packet's data comes again half a second later: Lace's slash hurt the watcher long after it had ended, and
    /// an enemy hidden and shown again could stay hidden there, or not to be hit.
    /// </summary>
    public static bool Overtaken(Dictionary<EntityComponentType, (ushort Sender, ushort Order)> newest, EntityNetworkData data) {
        if (!KeepsLatest(data.Type)) return false;
        if (newest.TryGetValue(data.Type, out var last) && last.Sender == data.SenderId && IsStale(data.Order, last.Order)) return true;
        newest[data.Type] = (data.SenderId, data.Order);
        return false;
    }
}
