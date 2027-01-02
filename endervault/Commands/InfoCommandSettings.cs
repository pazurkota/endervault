using System.ComponentModel;
using Spectre.Console;
using Spectre.Console.Cli;

namespace endervault.Commands;

/// <summary>Arguments of the <see cref="InfoCommand"/>.</summary>
internal sealed class InfoCommandSettings : CommandSettings
{
    [CommandArgument(0, "<path>")]
    [Description("Path to the world directory (the one containing level.dat).")]
    public required string WorldPath { get; init; }

    public override ValidationResult Validate() =>
        string.IsNullOrWhiteSpace(WorldPath)
            ? ValidationResult.Error("The world path cannot be empty.")
            : ValidationResult.Success();
}
