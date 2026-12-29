using System;
using System.Collections.Generic;

namespace SSMP.Networking.Packet;

/// <summary>
/// (coop) How an update packet bigger than a datagram travels: in pieces, each its own datagram that starts with a
/// zero length (no packet is empty, so a whole packet's datagram never starts so), then the packet's number, this
/// piece's index and the count of pieces. Before, the pieces had no header and the receiver read them as one stream,
/// so a lost piece (or another player's datagram in between, on the server) shifted how every later datagram was read.
/// </summary>
internal static class Pieces {
    /// <summary>The zero length (2 bytes), the packet's number (2), the piece's index (1) and the count (1).</summary>
    public const int HeaderSize = 6;

    /// <summary>
    /// The datagrams, each at most <paramref name="mtu"/> bytes, for a packet's bytes (its length first, as a whole
    /// packet's datagram has them).
    /// </summary>
    public static List<byte[]> Split(byte[] packet, ushort number, int mtu) {
        var size = mtu - HeaderSize;
        var count = (packet.Length + size - 1) / size;
        if (count > byte.MaxValue) {
            throw new ArgumentException($"A packet of {packet.Length} bytes needs {count} pieces, more than {byte.MaxValue}");
        }

        var pieces = new List<byte[]>(count);
        for (var i = 0; i < count; i++) {
            var length = System.Math.Min(size, packet.Length - i * size);
            var piece = new byte[HeaderSize + length];
            piece[2] = (byte) number;
            piece[3] = (byte) (number >> 8);
            piece[4] = (byte) i;
            piece[5] = (byte) count;
            Array.Copy(packet, i * size, piece, HeaderSize, length);
            pieces.Add(piece);
        }

        return pieces;
    }

    /// <summary>
    /// Whether a packet's pieces go as reliable sends: when the packet has reliable data, and always on a transport
    /// where SSMP sends nothing again itself (Steam P2P, whose reliable messages keep their order). There a newer
    /// packet's unreliable piece could come in while a reliable one was still being resent, and the assembler, which
    /// keeps one packet at a time, would drop the reliable packet for good.
    /// </summary>
    public static bool SendsReliably(bool reliableData, bool ssmpResends) => reliableData || !ssmpResends;

    /// <summary>Whether a datagram is a piece: its first two bytes, where a whole packet has its length, are zero.</summary>
    public static bool IsPiece(byte[] data, int length) => length >= HeaderSize && data[0] == 0 && data[1] == 0;
}

/// <summary>
/// (coop) One sender's pieces back into whole packets. (0.3.52) The last few packets at a time: on a line whose datagrams
/// overtake each other, a newer big packet's first piece threw away one that was nearly whole.
/// </summary>
internal sealed class PieceAssembler {
    /// <summary>How many of the newest packets are put together at a time; an older one's pieces are ignored.</summary>
    private const int Open = 8;

    private readonly Slot?[] _slots = new Slot?[Open];
    private int _newest = -1;

    /// <summary>A packet's pieces so far: none are kept once it came whole, and it is delivered once.</summary>
    private sealed class Slot(int number, int count) {
        public readonly int Number = number;
        public byte[]?[]? Pieces = new byte[]?[count];
        public int Missing = count;
    }

    /// <summary>
    /// A piece in; the packet's bytes (its length first) once it is the last one missing, else null (a packet not yet
    /// whole, or a piece with a broken header).
    /// </summary>
    public byte[]? Add(byte[] data, int length) {
        if (!Pieces.IsPiece(data, length)) {
            return null;
        }

        var number = data[2] | (data[3] << 8);
        int index = data[4], count = data[5];
        if (index >= count) {
            return null;
        }

        var ahead = (short) (number - _newest);
        if (_newest < 0 || ahead > 0) _newest = number;
        else if (ahead <= -Open) return null;

        var slot = _slots[number % Open];
        if (slot?.Number != number || slot.Pieces is { } begun && begun.Length != count) {
            _slots[number % Open] = slot = new Slot(number, count);
        }

        if (slot.Pieces is not { } pieces) {
            return null; // a piece again after its packet came whole (a resend, a doubled datagram)
        }

        if (pieces[index] == null) {
            var piece = new byte[length - Pieces.HeaderSize];
            Array.Copy(data, Pieces.HeaderSize, piece, 0, piece.Length);
            pieces[index] = piece;
            slot.Missing--;
        }

        if (slot.Missing > 0) {
            return null;
        }

        var size = 0;
        foreach (var piece in pieces) size += piece!.Length;
        var whole = new byte[size];
        var at = 0;
        foreach (var piece in pieces) {
            Array.Copy(piece!, 0, whole, at, piece!.Length);
            at += piece.Length;
        }

        slot.Pieces = null;
        return whole;
    }
}
