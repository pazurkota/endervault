using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Web;
using Google.Apis.Http;

namespace endervault.Tests.Services;

/// <summary>In-memory replacement for the parts of the Google Drive API used by EnderVault.</summary>
internal sealed class FakeGoogleDrive : HttpClientFactory
{
    public sealed record StoredFile(string Id, string Name, string? MimeType, string? Parent)
    {
        public byte[] Content { get; set; } = [];
    }

    public List<StoredFile> Files { get; } = [];

    /// <summary>If set, every request fails with this status.</summary>
    public HttpStatusCode? Failure { get; set; }

    /// <summary>If set, every request throws this exception.</summary>
    public Exception? Exception { get; set; }

    public int PageSize { get; set; } = 100;

    protected override HttpMessageHandler CreateHandler(CreateHttpClientArgs args) => new Handler(this);

    private async Task<HttpResponseMessage> RespondAsync(HttpRequestMessage request)
    {
        if (Exception is not null)
            throw Exception;
        if (Failure is { } status)
            return Json(new { error = new { code = (int)status, message = "Fake failure" } }, status);

        var uri = request.RequestUri!;
        var query = HttpUtility.ParseQueryString(uri.Query);
        var id = uri.AbsolutePath.Split("/files").Last().Trim('/');

        // Content of an upload started by one of the requests below.
        if (request.Method == HttpMethod.Put)
        {
            var file = Files.Single(file => file.Id == id);
            file.Content = await request.Content!.ReadAsByteArrayAsync();
            return Json(new { id });
        }

        if (request.Method == HttpMethod.Get)
            return id == ""
                ? List(query["q"]!, int.Parse(query["pageToken"] ?? "0"))
                : new HttpResponseMessage { Content = new ByteArrayContent(Files.Single(file => file.Id == id).Content) };

        if (request.Method == HttpMethod.Post)
        {
            var metadata = JsonNode.Parse(await ReadTextAsync(request.Content!))!;
            id = $"id{Files.Count}";
            Files.Add(new StoredFile(
                id, (string)metadata["name"]!, (string?)metadata["mimeType"], (string?)metadata["parents"]?[0]));
        }

        var response = Json(new { id });
        if (query["uploadType"] == "resumable")
            response.Headers.Location = new Uri($"https://www.googleapis.com/upload/drive/v3/files/{id}");
        return response;
    }

    private HttpResponseMessage List(string query, int offset)
    {
        var matching = Files.Where(file => query.Split(" and ").All(condition => condition switch
        {
            "trashed = false" => true,
            _ when condition.StartsWith("name = ") => condition == $"name = '{Escape(file.Name)}'",
            _ when condition.StartsWith("mimeType = ") => condition == $"mimeType = '{file.MimeType}'",
            _ when condition.EndsWith(" in parents") => condition == $"'{file.Parent}' in parents",
            _ => throw new InvalidOperationException($"Unknown condition: {condition}")
        })).ToList();

        var next = offset + PageSize;
        return Json(new
        {
            nextPageToken = next < matching.Count ? next.ToString() : null,
            files = matching.Skip(offset).Take(PageSize).Select(file => new
            {
                id = file.Id,
                name = file.Name,
                size = file.Content.Length.ToString(),
                modifiedTime = "2026-01-02T03:04:05.000Z"
            })
        });
    }

    private static string Escape(string name) => name.Replace(@"\", @"\\").Replace("'", @"\'");

    private static async Task<string> ReadTextAsync(HttpContent content)
    {
        await using var stream = await content.ReadAsStreamAsync();
        await using Stream decoded = content.Headers.ContentEncoding.Contains("gzip")
            ? new System.IO.Compression.GZipStream(stream, System.IO.Compression.CompressionMode.Decompress)
            : stream;
        using var reader = new StreamReader(decoded);
        return await reader.ReadToEndAsync();
    }

    private static HttpResponseMessage Json(object value, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json") };

    private sealed class Handler(FakeGoogleDrive drive) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var response = await drive.RespondAsync(request);
            response.RequestMessage = request;
            return response;
        }
    }
}
