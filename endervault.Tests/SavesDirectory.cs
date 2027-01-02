using System.IO.Compression;
using endervault.Tests.Services;

namespace endervault.Tests;

/// <summary>Temporary saves directory with generated worlds, deleted on dispose.</summary>
internal sealed class SavesDirectory : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("endervault-tests-").FullName;

    public void Dispose() => Directory.Delete(Path, recursive: true);

    public static byte[] LevelData(string? name, string? version)
    {
        var data = new NbtBuilder();
        if (name is not null)
            data.String("LevelName", name);
        if (version is not null)
            data.Compound("Version", new NbtBuilder().String("Name", version));

        return new NbtBuilder().Compound("Data", data).ToDocument();
    }

    public string CreateWorld(string directoryName, byte[] nbt)
    {
        var path = CreateDirectory(directoryName);
        using var gzip = new GZipStream(File.Create(System.IO.Path.Combine(path, "level.dat")), CompressionMode.Compress);
        gzip.Write(nbt);
        return path;
    }

    public string CreateCorruptedWorld(string directoryName)
    {
        var path = CreateDirectory(directoryName);
        File.WriteAllText(System.IO.Path.Combine(path, "level.dat"), "this is not a gzip file");
        return path;
    }

    public string CreateDirectory(string directoryName) =>
        Directory.CreateDirectory(System.IO.Path.Combine(Path, directoryName)).FullName;
}
