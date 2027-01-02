using static endervault.Tests.Commands.ConsoleApp;

namespace endervault.Tests.Commands;

// Only cases that fail before the real user configuration is read or changed.
[Collection(ConsoleApp.Collection)]
public sealed class LoginCommandTests
{
    [Fact]
    public void Login_MissingKeyFile_PrintsErrorAndReturnsOne()
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName(), "client_secret.json");

        var result = Run("login", path);

        Assert.Equal(1, result.ExitCode);
        Assert.Empty(result.Output);
        Assert.StartsWith("Error: ", result.Error);
        Assert.Contains(path, result.Error);
    }

    [Fact]
    public void Login_InvalidKeyFile_PrintsErrorAndReturnsOne()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "{}");

            var result = Run("login", path);

            Assert.Equal(1, result.ExitCode);
            Assert.Contains("not an OAuth client key of a desktop application", result.Error);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("--provider", "googledrive")]
    [InlineData("--provider", "GoogleDrive")]
    [InlineData("-p", "googledrive")]
    public void Login_KnownProvider_IsAccepted(string option, string provider)
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName(), "client_secret.json");

        var result = Run("login", path, option, provider);

        // The provider was accepted, as the command failed only on the missing key.
        Assert.Equal(1, result.ExitCode);
        Assert.Contains(path, result.Error);
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("99")]
    public void Login_UnknownProvider_IsRejected(string provider)
    {
        var result = Run("login", "--provider", provider);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains(provider, result.Output);
    }

    [Fact]
    public void Login_BlankPath_IsRejected()
    {
        var result = Run("login", " ");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("The client key path cannot be empty.", result.Output);
    }
}
