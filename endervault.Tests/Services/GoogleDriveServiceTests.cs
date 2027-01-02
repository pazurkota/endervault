using System.Net;
using System.Text;
using endervault.Cloud;
using endervault.DTO;
using endervault.Services.Google;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Util.Store;

namespace endervault.Tests.Services;

public sealed class GoogleDriveServiceTests : IAsyncLifetime
{
    private readonly string _root = Directory.CreateTempSubdirectory("endervault-tests-").FullName;
    private readonly FakeGoogleDrive _google = new();
    private ICloudDrive _drive = null!;

    // Saves a valid token, so the tests never open the browser.
    public async Task InitializeAsync()
    {
        var key = Path.Combine(_root, "key.json");
        await File.WriteAllTextAsync(key, """{"installed":{"client_id":"id","client_secret":"secret"}}""");

        var config = Path.Combine(_root, "config");
        var auth = new GoogleAuthService(config);
        await auth.ImportClientSecretAsync(key);
        await new FileDataStore(Path.Combine(config, "tokens"), fullPath: true).StoreAsync("user", new TokenResponse
        {
            AccessToken = "token",
            RefreshToken = "refresh",
            ExpiresInSeconds = 3600,
            IssuedUtc = DateTime.UtcNow
        });

        _drive = new GoogleDriveService(auth, _google);
    }

    public Task DisposeAsync()
    {
        Directory.Delete(_root, recursive: true);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task SignIn_WithoutKey_Throws()
    {
        var drive = new GoogleDriveService(new GoogleAuthService(Path.Combine(_root, "empty")), _google);

        var exception = await Assert.ThrowsAsync<CloudDriveException>(() => drive.SignInAsync());

        Assert.Contains("No OAuth client key", exception.Message);
    }

    [Fact]
    public async Task SignIn_SavedToken_Succeeds() => await _drive.SignInAsync();

    [Fact]
    public async Task GetFiles_NothingUploaded_ReturnsEmptyListAndCreatesNothing()
    {
        Assert.Empty(await _drive.GetFilesAsync());
        Assert.Empty(_google.Files);
    }

    [Fact]
    public async Task GetFiles_ManyPages_ReturnsAllFiles()
    {
        _google.PageSize = 2;
        foreach (var name in new[] { "a", "b", "c", "d", "e" })
            await UploadAsync(name, "12345");

        var files = await _drive.GetFilesAsync();

        Assert.Equal(["a", "b", "c", "d", "e"], files.Select(file => file.Name).Order());
        Assert.Contains(new CloudFileDto("a", 5, new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero)), files);
    }

    [Fact]
    public async Task Upload_NewFiles_AreStoredInOneFolder()
    {
        await UploadAsync("first.zip", "1");
        await UploadAsync("second.zip", "2");

        var folder = Assert.Single(_google.Files, file => file.Name == "EnderVault");
        Assert.Equal(3, _google.Files.Count);
        Assert.All(_google.Files.Where(file => file != folder), file => Assert.Equal(folder.Id, file.Parent));
    }

    [Theory]
    [InlineData("world.zip")]
    [InlineData("Świat 🏰.zip")]
    [InlineData(@"Steve's \ world.zip")]
    public async Task Upload_ExistingFile_IsReplaced(string name)
    {
        await UploadAsync(name, "old content");
        await UploadAsync(name, "new");

        Assert.Equal(name, Assert.Single(await _drive.GetFilesAsync()).Name);
        Assert.Equal("new", await DownloadAsync(name));
    }

    [Fact]
    public async Task Download_MissingFile_Throws()
    {
        await UploadAsync("other.zip", "content");

        var exception = await Assert.ThrowsAsync<CloudDriveException>(() => DownloadAsync("missing.zip"));

        Assert.Contains("'missing.zip' does not exist", exception.Message);
    }

    [Fact]
    public async Task ApiError_IsTranslated()
    {
        _google.Failure = HttpStatusCode.Forbidden;

        var exception = await Assert.ThrowsAsync<CloudDriveException>(() => _drive.GetFilesAsync());

        Assert.Contains("Fake failure", exception.Message);
    }

    [Fact]
    public async Task ConnectionError_IsTranslated()
    {
        _google.Exception = new HttpRequestException("No network");

        var exception = await Assert.ThrowsAsync<CloudDriveException>(() => _drive.GetFilesAsync());

        Assert.Contains("No network", exception.Message);
    }

    [Fact]
    public async Task Cancellation_IsNotTranslated() =>
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _drive.GetFilesAsync(new CancellationToken(canceled: true)));

    private async Task UploadAsync(string name, string content)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(content));
        await _drive.UploadAsync(name, stream);
    }

    private async Task<string> DownloadAsync(string name)
    {
        using var stream = new MemoryStream();
        await _drive.DownloadAsync(name, stream);
        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
