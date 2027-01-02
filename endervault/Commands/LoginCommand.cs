using endervault.Cloud;
using endervault.Services.Google;
using Spectre.Console.Cli;

namespace endervault.Commands;

/// <summary>Signs the user in to the selected cloud drive.</summary>
internal sealed class LoginCommand : AsyncCommand<LoginCommandSettings>
{
    public override async Task<int> ExecuteAsync(
        CommandContext context, LoginCommandSettings settings, CancellationToken cancellationToken)
    {
        try
        {
            var drive = settings.Provider switch
            {
                CloudProvider.GoogleDrive => await PrepareGoogleDriveAsync(settings, cancellationToken),
                _ => throw new CloudDriveException($"Signing in to {settings.Provider} is not supported.")
            };

            Console.WriteLine($"Signing in to {drive.Name}. If a browser opens, continue there...");
            await drive.SignInAsync(cancellationToken);
            Console.WriteLine($"Signed in to {drive.Name}.");
            return 0;
        }
        catch (Exception e) when (e is CloudDriveException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return Fail(e.Message);
        }
    }

    private static async Task<ICloudDrive> PrepareGoogleDriveAsync(
        LoginCommandSettings settings, CancellationToken cancellationToken)
    {
        var auth = new GoogleAuthService(GoogleAuthService.DefaultConfigDirectory);
        if (settings.ClientSecretPath is not null)
            await auth.ImportClientSecretAsync(settings.ClientSecretPath, cancellationToken);

        return new GoogleDriveService(auth);
    }

    private static int Fail(string message)
    {
        Console.Error.WriteLine($"Error: {message}");
        return 1;
    }
}
