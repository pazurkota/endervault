using endervault.Services.Google;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Requests;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Util.Store;

namespace endervault.Tests.Services;

public sealed class GoogleAuthServiceTests : IDisposable
{
    private const string ValidKey = """{"installed":{"client_id":"test-id","client_secret":"test-secret"}}""";

    private readonly string _root = Directory.CreateTempSubdirectory("endervault-tests-").FullName;
    private readonly FakeCodeReceiver _receiver = new();
    private readonly string _config;
    private readonly GoogleAuthService _service;

    public GoogleAuthServiceTests()
    {
        _config = Path.Combine(_root, "config");
        _service = new GoogleAuthService(_config, _receiver);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task ImportClientSecret_ValidKey_IsSaved()
    {
        Assert.False(_service.HasClientSecret);

        await _service.ImportClientSecretAsync(CreateKey(ValidKey));

        Assert.True(_service.HasClientSecret);
        Assert.Equal(ValidKey, File.ReadAllText(Path.Combine(_config, "client_secret.json")));
    }

    [Fact]
    public async Task ImportClientSecret_ConfigDirectory_IsPrivate()
    {
        await _service.ImportClientSecretAsync(CreateKey(ValidKey));

        if (!OperatingSystem.IsWindows())
            Assert.Equal(
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
                File.GetUnixFileMode(_config));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"installed":{"client_id":"test-id"}}""")]
    [InlineData("""{"installed":{"client_id":"","client_secret":""}}""")]
    [InlineData("""{"web":{"client_id":"test-id","client_secret":"test-secret"}}""")]
    public async Task ImportClientSecret_InvalidKey_ThrowsAndKeepsPreviousKey(string content)
    {
        await _service.ImportClientSecretAsync(CreateKey(ValidKey));

        await Assert.ThrowsAsync<InvalidDataException>(() => _service.ImportClientSecretAsync(CreateKey(content)));

        Assert.Equal(ValidKey, File.ReadAllText(Path.Combine(_config, "client_secret.json")));
    }

    [Fact]
    public async Task ImportClientSecret_MissingFile_Throws() =>
        await Assert.ThrowsAsync<FileNotFoundException>(
            () => _service.ImportClientSecretAsync(Path.Combine(_root, "missing.json")));

    [Fact]
    public async Task Authorize_WithoutKey_Throws() =>
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.AuthorizeAsync());

    [Fact]
    public async Task Authorize_SavedToken_IsUsedWithoutSigningIn()
    {
        await _service.ImportClientSecretAsync(CreateKey(ValidKey));
        await SaveTokenAsync();

        var credential = await _service.AuthorizeAsync();

        Assert.Equal("saved-token", credential.Token.AccessToken);
        Assert.Null(_receiver.Request);
    }

    [Fact]
    public async Task Authorize_AfterImportingNewKey_RequiresSigningIn()
    {
        await _service.ImportClientSecretAsync(CreateKey(ValidKey));
        await SaveTokenAsync();
        await _service.ImportClientSecretAsync(CreateKey(ValidKey));

        // The fake user refuses access.
        var exception = await Assert.ThrowsAsync<TokenResponseException>(() => _service.AuthorizeAsync());

        Assert.Equal("access_denied", exception.Error.Error);
        Assert.Equal("test-id", _receiver.Request?.ClientId);
        Assert.Equal("https://www.googleapis.com/auth/drive.file", _receiver.Request?.Scope);
    }

    private string CreateKey(string content)
    {
        var path = Path.Combine(_root, "downloaded.json");
        File.WriteAllText(path, content);
        return path;
    }

    private Task SaveTokenAsync() =>
        new FileDataStore(Path.Combine(_config, "tokens"), fullPath: true).StoreAsync("user", new TokenResponse
        {
            AccessToken = "saved-token",
            RefreshToken = "refresh-token",
            ExpiresInSeconds = 3600,
            IssuedUtc = DateTime.UtcNow
        });

    /// <summary>Replaces the browser: records the request and refuses access.</summary>
    private sealed class FakeCodeReceiver : ICodeReceiver
    {
        public AuthorizationCodeRequestUrl? Request { get; private set; }

        public string RedirectUri => "http://localhost/";

        public Task<AuthorizationCodeResponseUrl> ReceiveCodeAsync(
            AuthorizationCodeRequestUrl url, CancellationToken taskCancellationToken)
        {
            Request = url;
            return Task.FromResult(new AuthorizationCodeResponseUrl { Error = "access_denied" });
        }
    }
}
