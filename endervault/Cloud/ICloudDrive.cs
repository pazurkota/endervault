using endervault.DTO;

namespace endervault.Cloud;

/// <summary>
/// Cloud drive storing EnderVault files. Files are kept in one place without subdirectories
/// and identified by name. All methods throw <see cref="CloudDriveException"/> when the
/// provider fails, and sign the user in if needed.
/// </summary>
public interface ICloudDrive
{
    /// <summary>Provider name shown to the user, e.g. "Google Drive".</summary>
    string Name { get; }

    /// <summary>Signs the user in, or checks that the saved sign-in still works.</summary>
    Task SignInAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns all files stored by EnderVault.</summary>
    Task<IReadOnlyList<CloudFileDto>> GetFilesAsync(CancellationToken cancellationToken = default);

    /// <summary>Uploads a file, replacing the existing one with the same name.</summary>
    Task UploadAsync(string fileName, Stream content, CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads a file to the given stream. Throws if the file does not exist.
    /// After a failure the stream may contain incomplete data.
    /// </summary>
    Task DownloadAsync(string fileName, Stream destination, CancellationToken cancellationToken = default);
}
