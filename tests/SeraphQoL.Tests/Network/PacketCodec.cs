using ProtoBuf;

namespace SeraphQoL.Tests;

internal static class PacketCodec
{
    internal static T RoundTrip<T>(T packet)
    {
        using var ms = new MemoryStream();
        Serializer.Serialize(ms, packet);
        ms.Position = 0;
        return Serializer.Deserialize<T>(ms);
    }
}
