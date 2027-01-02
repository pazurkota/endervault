using System.Buffers.Binary;
using System.Text;

namespace endervault.Tests.Services;

/// <summary>Builds the content of an NBT compound (Java Edition, big-endian) for tests.</summary>
internal sealed class NbtBuilder
{
    private readonly MemoryStream _stream = new();

    public NbtBuilder String(string name, string value) => Tag(8, name, EncodeString(value));

    public NbtBuilder Compound(string name, NbtBuilder content) => Tag(10, name, content.ToPayload());

    /// <summary>Adds a tag of any type with an already encoded payload.</summary>
    public NbtBuilder Tag(byte type, string name, params byte[] payload)
    {
        _stream.WriteByte(type);
        _stream.Write(EncodeString(name));
        _stream.Write(payload);
        return this;
    }

    /// <summary>Returns a complete NBT document with this compound as the unnamed root.</summary>
    public byte[] ToDocument() => [10, 0, 0, .. ToPayload()];

    private byte[] ToPayload() => [.. _stream.ToArray(), 0];

    // Encodes each UTF-16 unit separately, as Java's "modified UTF-8" does.
    private static byte[] EncodeString(string value)
    {
        var bytes = new List<byte>();
        foreach (var c in value)
        {
            if (char.IsSurrogate(c))
                bytes.AddRange([(byte)(0xE0 | c >> 12), (byte)(0x80 | c >> 6 & 0x3F), (byte)(0x80 | c & 0x3F)]);
            else
                bytes.AddRange(Encoding.UTF8.GetBytes([c]));
        }

        var length = new byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(length, (ushort)bytes.Count);
        return [.. length, .. bytes];
    }
}
