using System.IO.Compression;
using endervault.DTO;

namespace endervault.Services;

/// <summary>Reads Minecraft Java Edition world information from level.dat files.</summary>
public sealed class MinecraftWorldService
{
    private const string LevelFileName = "level.dat";

    /// <summary>Version returned for worlds from before Minecraft 1.9, which do not store it.</summary>
    public const string UnknownVersion = "unknown";

    /// <summary>Reads the world from the given directory.</summary>
    /// <exception cref="IOException">The level.dat file is missing or cannot be read.</exception>
    /// <exception cref="InvalidDataException">The level.dat file is corrupted.</exception>
    public MinecraftWorldDto GetWorld(string worldDirectory)
    {
        var location = Path.TrimEndingDirectorySeparator(Path.GetFullPath(worldDirectory));

        using var file = File.OpenRead(Path.Combine(location, LevelFileName));
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var buffered = new BufferedStream(gzip);

        var root = NbtReader.Read(buffered);
        if (root.GetValueOrDefault("Data") is not Dictionary<string, object?> data)
            throw new InvalidDataException($"{LevelFileName} in '{location}' does not contain a Data section.");

        var name = data.GetValueOrDefault("LevelName") as string;
        var version = data.GetValueOrDefault("Version") as Dictionary<string, object?>;

        return new MinecraftWorldDto(
            string.IsNullOrWhiteSpace(name) ? Path.GetFileName(location) : name,
            location,
            version?.GetValueOrDefault("Name") as string ?? UnknownVersion);
    }

    /// <summary>
    /// Returns all worlds from the saves directory (e.g. ~/.minecraft/saves).
    /// Skips directories without a level.dat file and worlds that cannot be read.
    /// </summary>
    public IReadOnlyList<MinecraftWorldDto> GetWorlds(string savesDirectory)
    {
        var worlds = new List<MinecraftWorldDto>();

        foreach (var directory in Directory.EnumerateDirectories(savesDirectory))
        {
            if (!File.Exists(Path.Combine(directory, LevelFileName)))
                continue;

            try
            {
                worlds.Add(GetWorld(directory));
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                // One corrupted world should not prevent the others from being read.
            }
        }

        return worlds;
    }
}
