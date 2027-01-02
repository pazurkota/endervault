using System.IO.Compression;
using endervault.DTO;
using endervault.Services;

namespace endervault.Tests.Services;

public sealed class MinecraftWorldServiceTests : IDisposable
{
    private readonly string _saves = Directory.CreateTempSubdirectory("endervault-tests-").FullName;
    private readonly MinecraftWorldService _service = new();

    public void Dispose() => Directory.Delete(_saves, recursive: true);

    [Fact]
    public void GetWorld_ValidWorld_ReturnsNamePathAndVersion()
    {
        var path = CreateWorld("world", LevelData("My World", "1.21.4"));

        Assert.Equal(new MinecraftWorldDto("My World", path, "1.21.4"), _service.GetWorld(path));
    }

    [Theory]
    [InlineData("bum szakalaka zostaw mego ptaka")]
    [InlineData("世界")]
    [InlineData("Castle 🏰")]
    public void GetWorld_NonAsciiName_IsDecoded(string name)
    {
        var path = CreateWorld("world", LevelData(name, "1.21.4"));

        Assert.Equal(name, _service.GetWorld(path).Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void GetWorld_MissingOrBlankName_UsesDirectoryName(string? name)
    {
        var path = CreateWorld("my-folder", LevelData(name, "1.21.4"));

        Assert.Equal("my-folder", _service.GetWorld(path).Name);
    }

    [Fact]
    public void GetWorld_WithoutVersion_ReturnsUnknownVersion()
    {
        var path = CreateWorld("old", LevelData("Old World", null));

        Assert.Equal(MinecraftWorldService.UnknownVersion, _service.GetWorld(path).McVersion);
    }

    [Fact]
    public void GetWorld_TrailingSeparator_IsTrimmedFromPath()
    {
        var path = CreateWorld("world", LevelData(null, "1.21.4"));

        var world = _service.GetWorld(path + Path.DirectorySeparatorChar);

        Assert.Equal(path, world.Path);
        Assert.Equal("world", world.Name);
    }

    [Fact]
    public void GetWorld_RelativePath_ReturnsAbsolutePath()
    {
        var path = CreateWorld("world", LevelData("My World", "1.21.4"));
        var relative = Path.GetRelativePath(Directory.GetCurrentDirectory(), path);

        Assert.Equal(path, _service.GetWorld(relative).Path);
    }

    [Fact]
    public void GetWorld_OtherTagTypes_AreSkipped()
    {
        // Every other tag type is placed before the values that are read,
        // so skipping the wrong number of bytes would break them.
        var data = new NbtBuilder()
            .Tag(1, "byte", 1)
            .Tag(2, "short", 1, 2)
            .Tag(3, "int", 1, 2, 3, 4)
            .Tag(4, "long", 1, 2, 3, 4, 5, 6, 7, 8)
            .Tag(5, "float", 1, 2, 3, 4)
            .Tag(6, "double", 1, 2, 3, 4, 5, 6, 7, 8)
            .Tag(7, "byteArray", [0, 0, 1, 44, .. new byte[300]])
            .Tag(11, "intArray", [0, 0, 0, 2, .. new byte[8]])
            .Tag(12, "longArray", [0, 0, 0, 2, .. new byte[16]])
            .Tag(9, "emptyList", 0, 0, 0, 0, 0)
            .Tag(9, "stringList", 8, 0, 0, 0, 2, 0, 1, (byte)'a', 0, 1, (byte)'b')
            .Tag(9, "compoundList", 10, 0, 0, 0, 2, 0, 0)
            .String("LevelName", "My World")
            .Compound("Version", new NbtBuilder().String("Name", "1.21.4"));
        var path = CreateWorld("world", new NbtBuilder().Compound("Data", data).ToDocument());

        Assert.Equal(new MinecraftWorldDto("My World", path, "1.21.4"), _service.GetWorld(path));
    }

    [Fact]
    public void GetWorld_MissingDirectory_Throws() =>
        Assert.Throws<DirectoryNotFoundException>(() => _service.GetWorld(Path.Combine(_saves, "missing")));

    [Fact]
    public void GetWorld_MissingLevelFile_Throws()
    {
        var path = Directory.CreateDirectory(Path.Combine(_saves, "empty")).FullName;

        Assert.Throws<FileNotFoundException>(() => _service.GetWorld(path));
    }

    [Fact]
    public void GetWorld_NotGzip_Throws()
    {
        var path = CreateCorruptedWorld("corrupted");

        Assert.Throws<InvalidDataException>(() => _service.GetWorld(path));
    }

    [Fact]
    public void GetWorld_MissingDataSection_Throws()
    {
        var path = CreateWorld("world", new NbtBuilder().String("Other", "value").ToDocument());

        Assert.Throws<InvalidDataException>(() => _service.GetWorld(path));
    }

    [Fact]
    public void GetWorld_RootIsNotCompound_Throws()
    {
        var path = CreateWorld("world", [8, 0, 0, 0, 0]);

        Assert.Throws<InvalidDataException>(() => _service.GetWorld(path));
    }

    [Fact]
    public void GetWorld_TruncatedNbt_Throws()
    {
        var path = CreateWorld("world", LevelData("My World", "1.21.4")[..^10]);

        Assert.Throws<EndOfStreamException>(() => _service.GetWorld(path));
    }

    [Fact]
    public void GetWorlds_ReturnsAllWorlds()
    {
        var first = CreateWorld("first", LevelData("First", "1.20.1"));
        var second = CreateWorld("second", LevelData("Second", "1.21.4"));

        // The order of directories depends on the file system.
        Assert.Equal(
            [new MinecraftWorldDto("First", first, "1.20.1"), new MinecraftWorldDto("Second", second, "1.21.4")],
            _service.GetWorlds(_saves).OrderBy(world => world.Name));
    }

    [Fact]
    public void GetWorlds_SkipsCorruptedWorldsAndOtherEntries()
    {
        CreateWorld("valid", LevelData("Valid", "1.21.4"));
        CreateCorruptedWorld("corrupted");
        CreateWorld("truncated", LevelData("Truncated", "1.21.4")[..^10]);
        Directory.CreateDirectory(Path.Combine(_saves, "not-a-world"));
        File.WriteAllText(Path.Combine(_saves, "file.txt"), "text");

        Assert.Equal("Valid", Assert.Single(_service.GetWorlds(_saves)).Name);
    }

    [Fact]
    public void GetWorlds_EmptyDirectory_ReturnsEmptyList() =>
        Assert.Empty(_service.GetWorlds(_saves));

    [Fact]
    public void GetWorlds_MissingDirectory_Throws() =>
        Assert.Throws<DirectoryNotFoundException>(() => _service.GetWorlds(Path.Combine(_saves, "missing")));

    private static byte[] LevelData(string? name, string? version)
    {
        var data = new NbtBuilder();
        if (name is not null)
            data.String("LevelName", name);
        if (version is not null)
            data.Compound("Version", new NbtBuilder().String("Name", version));

        return new NbtBuilder().Compound("Data", data).ToDocument();
    }

    private string CreateWorld(string directoryName, byte[] nbt)
    {
        var path = Directory.CreateDirectory(Path.Combine(_saves, directoryName)).FullName;
        using var gzip = new GZipStream(File.Create(Path.Combine(path, "level.dat")), CompressionMode.Compress);
        gzip.Write(nbt);
        return path;
    }

    private string CreateCorruptedWorld(string directoryName)
    {
        var path = Directory.CreateDirectory(Path.Combine(_saves, directoryName)).FullName;
        File.WriteAllText(Path.Combine(path, "level.dat"), "this is not a gzip file");
        return path;
    }
}
