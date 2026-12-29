namespace SSMP.Networking.Packet.Data;

/// <summary>
/// (0.3.52) The kinds of update an entity update holds, one bit each. A HashSet took some 250 bytes for every enemy in
/// every packet, made anew where it is sent, relayed and received.
/// </summary>
internal sealed class EntityUpdateTypes {
    private uint _bits;

    public int Count {
        get {
            var count = 0;
            for (var bits = _bits; bits != 0; bits &= bits - 1) count++;
            return count;
        }
    }

    public bool Contains(EntityUpdateType type) => (_bits & Bit(type)) != 0;

    public void Add(EntityUpdateType type) => _bits |= Bit(type);

    public void Remove(EntityUpdateType type) => _bits &= ~Bit(type);

    public void Clear() => _bits = 0;

    private static uint Bit(EntityUpdateType type) => 1u << (int) type;
}
