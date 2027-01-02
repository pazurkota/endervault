using endervault.Services;
using Spectre.Console;

namespace endervault.Tests.Commands;

/// <summary>
/// Runs commands through the application entry point, so their registration and argument
/// parsing are tested as well. Console output is global, so every test class using this
/// must belong to the <see cref="Collection"/> collection to not run in parallel.
/// </summary>
internal static class ConsoleApp
{
    public const string Collection = "Console";

    // Spectre.Console.Cli keeps the console from its first run for the whole process,
    // so every run has to write to the same writers.
    private static readonly StringWriter Output = new();
    private static readonly StringWriter Error = new();

    public static (int ExitCode, string Output, string Error) Run(params string[] args)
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
