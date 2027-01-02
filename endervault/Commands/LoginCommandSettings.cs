using System.ComponentModel;
using endervault.Cloud;
using Spectre.Console;
using Spectre.Console.Cli;

namespace endervault.Commands;

/// <summary>Arguments of the <see cref="LoginCommand"/>.</summary>
internal sealed class LoginCommandSettings : CommandSettings
{
    [CommandArgument(0, "[client-secret]")]
    [Description("Path to the OAuth client key (client_secret_*.json). Needed only for the first login or to change the key.")]
    public string? ClientSecretPath { get; init; }

    [CommandOption("-p|--provider <PROVIDER>")]
    [Description("Cloud drive to sign in to. Available: googledrive.")]
    [DefaultValue(CloudProvider.GoogleDrive)]
    public CloudProvider Provider { get; init; }

    public override ValidationResult Validate()
    {
        // Numbers are also converted to the enum, even if they do not match any provider.
        if (!Enum.IsDefined(Provider))
            return ValidationResult.Error($"Unknown provider '{Provider}'.");

        return ClientSecretPath is not null && string.IsNullOrWhiteSpace(ClientSecretPath)
            ? ValidationResult.Error("The client key path cannot be empty.")
            : ValidationResult.Success();
    }
}
