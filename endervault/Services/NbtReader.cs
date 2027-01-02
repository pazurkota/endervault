using System.Buffers.Binary;
using System.Text;

namespace endervault.Services;

/// <summary>
/// Minimal NBT reader (Java Edition, big-endian). Returns only strings
/// and nested compounds; all other tags are skipped.
/// </summary>
internal static class NbtReader
{
    private const int MaxDepth = 512;

    private const byte End = 0, Byte = 1, Short = 2, Int = 3, Long = 4, Float = 5, Double = 6,
        ByteArray = 7, String = 8, List = 9, Compound = 10, IntArray = 11, LongArray = 12;

    public static Dictionary<string, object?> Read(Stream stream)
    {
        if (ReadByte(stream) != Compound)
            throw new InvalidDataException("The root NBT tag is not a compound.");

        ReadString(stream); // root tag name
        return ReadCompound(stream, 0);
    }

    private static Dictionary<string, object?> ReadCompound(Stream stream, int depth)
    {
        var result = new Dictionary<string, object?>();

        while (ReadByte(stream) is var type && type != End)
        {
            var name = ReadString(stream);
            result[name] = ReadPayload(stream, type, depth + 1);
        }

        return result;
    }

    private static object? ReadPayload(Stream stream, byte type, int depth)
    {
        if (depth > MaxDepth)
            throw new InvalidDataException("NBT data is nested too deeply.");

        switch (type)
        {
            case Byte: Skip(stream, 1); return null;
            case Short: Skip(stream, 2); return null;
            case Int or Float: Skip(stream, 4); return null;
            case Long or Double: Skip(stream, 8); return null;
            case ByteArray: Skip(stream, ReadLength(stream)); return null;
            case IntArray: Skip(stream, ReadLength(stream) * 4L); return null;
            case LongArray: Skip(stream, ReadLength(stream) * 8L); return null;
            case String: return ReadString(stream);
            case Compound: return ReadCompound(stream, depth);
            case List: SkipList(stream, depth); return null;
            default: throw new InvalidDataException($"Unknown NBT tag type: {type}.");
        }
    }

    private static void SkipList(Stream stream, int depth)
    {
        var elementType = ReadByte(stream);
        var length = ReadInt32(stream); // may be <= 0 for an empty list

        if (elementType == End && length > 0)
            throw new InvalidDataException("Non-empty NBT list has no element type.");

        for (var i = 0; i < length; i++)
            ReadPayload(stream, elementType, depth + 1);
    }

    private static byte ReadByte(Stream stream)
    {
        var value = stream.ReadByte();
        return value >= 0 ? (byte)value : throw new EndOfStreamException("Unexpected end of NBT data.");
    }

    private static int ReadInt32(Stream stream)
    {
        Span<byte> buffer = stackalloc byte[4];
        stream.ReadExactly(buffer);
        return BinaryPrimitives.ReadInt32BigEndian(buffer);
    }

    private static int ReadLength(Stream stream)
    {
        var length = ReadInt32(stream);
        return length >= 0 ? length : throw new InvalidDataException("Negative NBT array length.");
    }

    private static void Skip(Stream stream, long count)
    {
        Span<byte> buffer = stackalloc byte[256];
        while (count > 0)
        {
            var chunk = (int)Math.Min(count, buffer.Length);
            stream.ReadExactly(buffer[..chunk]);
            count -= chunk;
        }
    }

    // NBT uses Java's "modified UTF-8": characters outside the BMP (e.g. emoji)
    // are two 3-byte surrogates, which Encoding.UTF8 cannot decode.
    private static string ReadString(Stream stream)
    {
        var bytes = new byte[ReadByte(stream) << 8 | ReadByte(stream)];
        stream.ReadExactly(bytes);

        var text = new StringBuilder(bytes.Length);
        for (var i = 0; i < bytes.Length;)
        {
            int b = bytes[i];
            var size = b < 0x80 ? 1 : (b & 0xE0) == 0xC0 ? 2 : (b & 0xF0) == 0xE0 ? 3 : 0;
            if (size == 0 || i + size > bytes.Length)
                throw new InvalidDataException("Invalid string in NBT data.");

            text.Append((char)(size switch
            {
                1 => b,
                2 => (b & 0x1F) << 6 | bytes[i + 1] & 0x3F,
                _ => (b & 0x0F) << 12 | (bytes[i + 1] & 0x3F) << 6 | bytes[i + 2] & 0x3F
            }));
            i += size;
        }

        return text.ToString();
    }
}
