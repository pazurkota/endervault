using endervault.Commands;
using Spectre.Console.Cli;

var app = new CommandApp();

app.Configure(config =>
{
    config.SetApplicationName("endervault");

    config.AddCommand<InfoCommand>("info")
        .WithDescription("Show information about a Minecraft world.")
        .WithExample("info", "~/.minecraft/saves/MyWorld");
});

return app.Run(args);
