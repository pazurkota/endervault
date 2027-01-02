using endervault.Services;
using Spectre.Console;
using static endervault.Tests.SavesDirectory;

namespace endervault.Tests.Commands;

/// <summary>
/// Runs the "info" command through the application entry point,
/// so its registration and argument parsing are tested as well.
/// </summary>
public sealed class InfoCommandTests : IDisposable
{
    // Spectre.Console.Cli keeps the console from its first run for the whole process,
    // so every run has to write to the same writers.
    private static readonly StringWriter Output = new();
    private static readonly StringWriter Error = new();

    private readonly SavesDirectory _saves = new();

    public void Dispose() => _saves.Dispose();

    [Fact]
    public void Info_ValidWorld_PrintsNameVersionAndPath()
    {
        var path = _saves.CreateWorld("world", LevelData("My World", "1.21.4"));

        var result = Run("info", path);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(["Name:    My World", "Version: 1.21.4", $"Path:    {path}"], Lines(result.Output));
        Assert.Empty(result.Error);
    }

    [Fact]
    public void Info_WorldWithoutVersion_PrintsUnknown()
    {
        var path = _saves.CreateWorld("old", LevelData("Old World", null));

        var result = Run("info", path);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains($"Version: {MinecraftWorldService.UnknownVersion}", Lines(result.Output));
    }

    [Theory]
    [InlineData("Świat [red]test[/]")]
    [InlineData("Broken [markup")]
    public void Info_NameWithMarkup_IsPrintedLiterally(string name)
    {
        var path = _saves.CreateWorld("world", LevelData(name, "1.21.4"));

        var result = Run("info", path);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains($"Name:    {name}", Lines(result.Output));
    }

    [Fact]
    public void Info_LongPath_IsNotWrapped()
    {
        var path = _saves.CreateWorld(new string('a', 200), LevelData("My World", "1.21.4"));

        Assert.Contains($"Path:    {path}", Lines(Run("info", path).Output));
    }

    [Fact]
    public void Info_MissingDirectory_PrintsErrorAndReturnsOne() =>
        AssertFails(Path.Combine(_saves.Path, "missing"), "No Minecraft world found");

    [Fact]
    public void Info_MissingLevelFile_PrintsErrorAndReturnsOne() =>
        AssertFails(_saves.CreateDirectory("empty"), "No Minecraft world found");

    [Fact]
    public void Info_CorruptedWorld_PrintsErrorAndReturnsOne() =>
        AssertFails(_saves.CreateCorruptedWorld("corrupted"), "Cannot read the world");

    [Fact]
    public void Info_TruncatedWorld_PrintsErrorAndReturnsOne() =>
        AssertFails(_saves.CreateWorld("truncated", LevelData("My World", "1.21.4")[..^10]), "Cannot read the world");

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Info_BlankPath_IsRejected(string path)
    {
        var result = Run("info", path);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("The world path cannot be empty.", result.Output);
    }

    [Fact]
    public void Info_WithoutPath_IsRejected()
    {
        var result = Run("info");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("missing required argument 'path'", result.Output);
    }

    private static void AssertFails(string path, string expectedError)
    {
        var result = Run("info", path);

        Assert.Equal(1, result.ExitCode);
        Assert.Empty(result.Output);
        Assert.StartsWith($"Error: {expectedError}", result.Error);
        Assert.Contains($"'{path}'", result.Error);
    }

    private static string[] Lines(string output) =>
        output.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

    // Console output is global. Tests within one class do not run in parallel,
    // so other classes that capture it must share a collection with this one.
    private static (int ExitCode, string Output, string Error) Run(params string[] args)
    {
        var (originalOut, originalError, originalConsole) = (Console.Out, Console.Error, AnsiConsole.Console);
        Output.GetStringBuilder().Clear();
        Error.GetStringBuilder().Clear();

        try
        {
            Console.SetOut(Output);
            Console.SetError(Error);
            AnsiConsole.Console = AnsiConsole.Create(new AnsiConsoleSettings
            {
                Ansi = AnsiSupport.No,
                // Without this, colors are forced on when running on a CI server.
                Enrichment = new ProfileEnrichment { UseDefaultEnrichers = false },
                Out = new AnsiConsoleOutput(Output)
            });

            var entryPoint = typeof(MinecraftWorldService).Assembly.EntryPoint!;
            var exitCode = (int)entryPoint.Invoke(null, [args])!;
            return (exitCode, Output.ToString(), Error.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
            AnsiConsole.Console = originalConsole;
        }
    }
}
