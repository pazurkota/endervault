using endervault.Commands;
using Spectre.Console.Cli;

var app = new CommandApp();

app.Configure(config =>
{
    config.SetApplicationName("endervault");

    config.AddCommand<InfoCommand>("info")
        .WithDescription("Show information about a Minecraft world.")
        .WithExample("info", "~/.minecraft/saves/MyWorld");

    config.AddCommand<LoginCommand>("login")
        .WithDescription("Sign in to a cloud drive.")
        .WithExample("login", "client_secret.json")
        .WithExample("login", "--provider", "googledrive");
});

return app.Run(args);
