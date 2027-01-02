using System.Text.Json;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Drive.v3;
using Google.Apis.Util.Store;

namespace endervault.Services.Google;

/// <summary>Stores the Google OAuth client key and signs the user in to Google Drive.</summary>
/// <param name="configDirectory">Directory for the client key and the tokens.</param>
/// <param name="codeReceiver">Receives the authorization code; by default from the system browser.</param>
public sealed class GoogleAuthService(string configDirectory, ICodeReceiver? codeReceiver = null)
{
    private const string UserId = "user";

    // Access only to files created by EnderVault, not to the whole Drive.
    private static readonly string[] Scopes = [DriveService.Scope.DriveFile];

    private readonly string _clientSecretPath = Path.Combine(configDirectory, "client_secret.json");
    private readonly string _tokenDirectory = Path.Combine(configDirectory, "tokens");

    /// <summary>Default directory, e.g. ~/.config/endervault or %APPDATA%\endervault.</summary>
    public static string DefaultConfigDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "endervault");

    /// <summary>Whether a client key has been imported.</summary>
    public bool HasClientSecret => File.Exists(_clientSecretPath);

    /// <summary>
    /// Validates the client key downloaded from Google Cloud Console and copies it to the
    /// configuration directory. Removes saved tokens, as they belong to the previous key.
    /// </summary>
    /// <exception cref="IOException">The file is missing or cannot be read.</exception>
    /// <exception cref="InvalidDataException">The file is not a key of a desktop application.</exception>
    public async Task ImportClientSecretAsync(string path, CancellationToken cancellationToken = default)
    {
        var content = await File.ReadAllBytesAsync(path, cancellationToken);
        ParseClientSecret(content, path);

        CreatePrivateDirectory(configDirectory);
        await File.WriteAllBytesAsync(_clientSecretPath, content, cancellationToken);
        await CreateTokenStore().ClearAsync();
    }

    /// <summary>Returns the saved credential, opening the browser if the user has to sign in.</summary>
    /// <exception cref="InvalidOperationException">No client key has been imported.</exception>
    /// <exception cref="InvalidDataException">The imported client key is corrupted.</exception>
    /// <exception cref="TokenResponseException">Google or the user refused access.</exception>
    public async Task<UserCredential> AuthorizeAsync(CancellationToken cancellationToken = default)
    {
        if (!HasClientSecret)
            throw new InvalidOperationException("The Google OAuth client key has not been imported.");

        var content = await File.ReadAllBytesAsync(_clientSecretPath, cancellationToken);
        var secrets = ParseClientSecret(content, _clientSecretPath);
        var receiver = codeReceiver ?? new LocalServerCodeReceiver();

        CreatePrivateDirectory(configDirectory);
        var credential = await GoogleWebAuthorizationBroker.AuthorizeAsync(
            secrets, Scopes, UserId, cancellationToken, CreateTokenStore(), receiver);

        try
        {
            // Refreshes an expired token, which fails if the access has been revoked.
            await credential.GetAccessTokenForRequestAsync(cancellationToken: cancellationToken);
        }
        catch (TokenResponseException e) when (e.Error?.Error == "invalid_grant")
        {
            await GoogleWebAuthorizationBroker.ReauthorizeAsync(credential, cancellationToken, receiver);
        }

        return credential;
    }

    private FileDataStore CreateTokenStore() => new(_tokenDirectory, fullPath: true);

    private static ClientSecrets ParseClientSecret(byte[] content, string path)
    {
        try
        {
            using var document = JsonDocument.Parse(content);

            // Keys of web applications have a "web" section instead and do not allow signing in from a CLI.
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("installed", out var installed)
                && installed.ValueKind == JsonValueKind.Object
                && GetString(installed, "client_id") is { } id
                && GetString(installed, "client_secret") is { } secret)
                return new ClientSecrets { ClientId = id, ClientSecret = secret };
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"'{path}' is not a valid JSON file.", e);
        }

        throw new InvalidDataException($"'{path}' is not an OAuth client key of a desktop application.");
    }

    private static string? GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
        && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()
            : null;

    // The tokens are not encrypted, so other users must not be able to read them.
    private static void CreatePrivateDirectory(string path)
    {
        Directory.CreateDirectory(path);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }
}
