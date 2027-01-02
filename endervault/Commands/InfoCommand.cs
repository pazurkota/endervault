using endervault.Services;
using Spectre.Console;
using Spectre.Console.Cli;

namespace endervault.Commands;

/// <summary>Displays information about a single Minecraft world.</summary>
internal sealed class InfoCommand : Command<InfoCommandSettings>
{
    public override int Execute(CommandContext context, InfoCommandSettings settings, CancellationToken cancellationToken)
    {
        try
        {
            var world = new MinecraftWorldService().GetWorld(settings.WorldPath);

            WriteField("Name", world.Name);
            WriteField("Version", world.McVersion);
            WriteField("Path", world.Path);
            return 0;
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return Fail($"No Minecraft world found in '{settings.WorldPath}' (missing level.dat).");
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return Fail($"Cannot read the world in '{settings.WorldPath}': {e.Message}");
        }
    }

    // Values bypass Spectre.Console, which would wrap long paths and parse [brackets] as markup.
    private static void WriteField(string label, string value)
    {
        AnsiConsole.Markup($"[green]{label + ":",-9}[/]");
        Console.WriteLine(value);
    }

    private static int Fail(string message)
    {
        Console.Error.WriteLine($"Error: {message}");
        return 1;
    }
}
