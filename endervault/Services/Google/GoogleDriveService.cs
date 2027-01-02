using endervault.Cloud;
using endervault.DTO;
using Google;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Download;
using Google.Apis.Drive.v3;
using Google.Apis.Http;
using Google.Apis.Services;
using Google.Apis.Upload;
using DriveFile = Google.Apis.Drive.v3.Data.File;

namespace endervault.Services.Google;

/// <summary>Stores files in the "EnderVault" folder on Google Drive.</summary>
/// <param name="auth">Provides the signed-in user.</param>
/// <param name="httpClientFactory">Creates the HTTP client; the default one is used if null.</param>
public sealed class GoogleDriveService(
    GoogleAuthService auth, IHttpClientFactory? httpClientFactory = null) : ICloudDrive
{
    private const string FolderName = "EnderVault";
    private const string FolderMimeType = "application/vnd.google-apps.folder";
    private const string FileMimeType = "application/octet-stream";

    public string Name => "Google Drive";

    public Task SignInAsync(CancellationToken cancellationToken = default) =>
        TranslateErrorsAsync(() => AuthorizeAsync(cancellationToken), cancellationToken);

    public Task<IReadOnlyList<CloudFileDto>> GetFilesAsync(CancellationToken cancellationToken = default) =>
        TranslateErrorsAsync<IReadOnlyList<CloudFileDto>>(async () =>
        {
            using var drive = await ConnectAsync(cancellationToken);
            if (await FindFolderIdAsync(drive, cancellationToken) is not { } folderId)
                return [];

            var files = await FindAsync(drive, $"'{folderId}' in parents", cancellationToken);
            return files
                .Select(file => new CloudFileDto(file.Name, file.Size ?? 0, file.ModifiedTimeDateTimeOffset ?? default))
                .ToList();
        }, cancellationToken);

    public Task UploadAsync(string fileName, Stream content, CancellationToken cancellationToken = default) =>
        TranslateErrorsAsync(async () =>
        {
            using var drive = await ConnectAsync(cancellationToken);
            var folderId = await FindFolderIdAsync(drive, cancellationToken)
                           ?? await CreateFolderAsync(drive, cancellationToken);
            var existingId = await FindFileIdAsync(drive, folderId, fileName, cancellationToken);

            // Google Drive allows many files with the same name, so an existing one has to be updated by id.
            ResumableUpload upload = existingId is null
                ? drive.Files.Create(new DriveFile { Name = fileName, Parents = [folderId] }, content, FileMimeType)
                : drive.Files.Update(new DriveFile(), existingId, content, FileMimeType);

            var progress = await upload.UploadAsync(cancellationToken);
            progress.ThrowOnFailure();
            return true;
        }, cancellationToken);

    public Task DownloadAsync(string fileName, Stream destination, CancellationToken cancellationToken = default) =>
        TranslateErrorsAsync(async () =>
        {
            using var drive = await ConnectAsync(cancellationToken);
            var folderId = await FindFolderIdAsync(drive, cancellationToken);
            var fileId = folderId is null
                ? null
                : await FindFileIdAsync(drive, folderId, fileName, cancellationToken);
            if (fileId is null)
                throw new CloudDriveException($"File '{fileName}' does not exist on {Name}.");

            var progress = await drive.Files.Get(fileId).DownloadAsync(destination, cancellationToken);
            progress.ThrowOnFailure();
            return true;
        }, cancellationToken);

    private async Task<DriveService> ConnectAsync(CancellationToken cancellationToken) =>
        new(new BaseClientService.Initializer
        {
            ApplicationName = "EnderVault",
            HttpClientInitializer = await AuthorizeAsync(cancellationToken),
            HttpClientFactory = httpClientFactory
        });

    private async Task<UserCredential> AuthorizeAsync(CancellationToken cancellationToken)
    {
        if (!auth.HasClientSecret)
            throw new CloudDriveException("No OAuth client key. Run 'endervault login <client_secret.json>' "
                                          + "with the key downloaded from Google Cloud Console.");

        try
        {
            return await auth.AuthorizeAsync(cancellationToken);
        }
        catch (NotSupportedException e)
        {
            throw new CloudDriveException($"Cannot open the browser: {e.Message}", e);
        }
    }

    private static async Task<string?> FindFolderIdAsync(DriveService drive, CancellationToken cancellationToken) =>
        (await FindAsync(drive, $"name = '{FolderName}' and mimeType = '{FolderMimeType}'", cancellationToken))
        .FirstOrDefault()?.Id;

    private static async Task<string?> FindFileIdAsync(
        DriveService drive, string folderId, string fileName, CancellationToken cancellationToken)
    {
        var escapedName = fileName.Replace(@"\", @"\\").Replace("'", @"\'");
        var files = await FindAsync(drive, $"'{folderId}' in parents and name = '{escapedName}'", cancellationToken);
        return files.FirstOrDefault()?.Id;
    }

    private static async Task<string> CreateFolderAsync(DriveService drive, CancellationToken cancellationToken)
    {
        var folder = new DriveFile { Name = FolderName, MimeType = FolderMimeType };
        return (await drive.Files.Create(folder).ExecuteAsync(cancellationToken)).Id;
    }

    /// <summary>Returns all files matching the query, the most recently modified first.</summary>
    private static async Task<List<DriveFile>> FindAsync(
        DriveService drive, string query, CancellationToken cancellationToken)
    {
        var request = drive.Files.List();
        request.Q = $"{query} and trashed = false";
        request.Fields = "nextPageToken, files(id, name, size, modifiedTime)";
        request.OrderBy = "modifiedTime desc";

        var files = new List<DriveFile>();
        do
        {
            var page = await request.ExecuteAsync(cancellationToken);
            files.AddRange(page.Files);
            request.PageToken = page.NextPageToken;
        } while (!string.IsNullOrEmpty(request.PageToken));

        return files;
    }

    private async Task<T> TranslateErrorsAsync<T>(Func<Task<T>> operation, CancellationToken cancellationToken)
    {
        try
        {
            return await operation();
        }
        catch (TokenResponseException e)
        {
            throw new CloudDriveException(
                $"{Name} refused access: {e.Error?.ErrorDescription ?? e.Error?.Error ?? e.Message}", e);
        }
        catch (GoogleApiException e)
        {
            throw new CloudDriveException($"{Name} returned an error: {e.Error?.Message ?? e.Message}", e);
        }
        catch (HttpRequestException e)
        {
            throw new CloudDriveException($"Cannot connect to {Name}: {e.Message}", e);
        }
        catch (OperationCanceledException e) when (!cancellationToken.IsCancellationRequested)
        {
            throw new CloudDriveException($"{Name} did not respond in time.", e);
        }
    }
}
