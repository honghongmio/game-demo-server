using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace FightMock.Server.Networking;

internal static class PacketCodec
{
    private const int HeaderLength = 14;

    public static byte[] Encode(GamePacket packet)
    {
        var body = packet.Body ?? Array.Empty<byte>();
        var buffer = new byte[HeaderLength + body.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(0, 2), packet.MessageType);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(2, 4), packet.UserId);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(6, 4), packet.MessageCode);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(10, 4), body.Length);
        body.CopyTo(buffer.AsSpan(HeaderLength));
        return buffer;
    }

    public static bool TryRead(List<byte> pendingBuffer, out GamePacket packet)
    {
        packet = default;
        if (pendingBuffer.Count < HeaderLength)
        {
            return false;
        }

        var span = CollectionsMarshal.AsSpan(pendingBuffer);
        var bodyLength = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(10, 4));
        if (bodyLength < 0)
        {
            throw new InvalidDataException($"Negative packet body length: {bodyLength}");
        }

        var packetLength = HeaderLength + bodyLength;
        if (span.Length < packetLength)
        {
            return false;
        }

        var messageType = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(0, 2));
        var userId = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(2, 4));
        var messageCode = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(6, 4));
        var body = span.Slice(HeaderLength, bodyLength).ToArray();

        pendingBuffer.RemoveRange(0, packetLength);
        packet = new GamePacket(messageType, userId, messageCode, body);
        return true;
    }
}
