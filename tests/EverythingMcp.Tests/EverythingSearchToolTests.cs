using System.Text.Json;
using EverythingMcp.Integration;
using EverythingMcp.Integration.Models;
using EverythingMcp.Server;
using EverythingMcp.Server.Tools;

namespace EverythingMcp.Tests;

/// <summary>
/// Unit tests of the search MCP tool (tasks 5.1/5.3): parameter validation
/// before any SDK call, error payloads, JSON mapping and stats tracking.
/// </summary>
public class EverythingSearchToolTests
{
    private static (EverythingSearchTool Tool, RecordingNativeFake Fake, SearchStatsTracker Tracker) CreateTool(
        uint major = 1, uint minor = 4, uint revision = 1, uint build = 1032)
    {
        var fake = new RecordingNativeFake
        {
            MajorVersion = major,
            MinorVersion = minor,
            Revision = revision,
            Build = build,
        };

        var client = new EverythingClient(fake);
        var diagnostics = new EverythingDiagnostics(client, () => new[] { "Everything" });
        var tracker = new SearchStatsTracker();
        return (new EverythingSearchTool(diagnostics, client, tracker), fake, tracker);
    }

    private static JsonDocument Parse(string json) => JsonDocument.Parse(json);

    [Fact]
    public void Search_ValidQuery_ReturnsMappedJson()
    {
        var (tool, fake, tracker) = CreateTool();
        fake.ResultCount = 2;
        fake.TotalResults = 100;

        string json = tool.Search(query: "a", maxResults: 2, fields: "size");

        using var doc = Parse(json);
        JsonElement root = doc.RootElement;

        Assert.Equal(100u, root.GetProperty("totalMatches").GetUInt32());
        Assert.True(root.GetProperty("hasMore").GetBoolean());
        Assert.Equal(2, root.GetProperty("items").GetArrayLength());

        JsonElement item = root.GetProperty("items")[0];
        Assert.Equal("test.txt", item.GetProperty("name").GetString());
        Assert.Equal(@"C:\Tests", item.GetProperty("path").GetString());
        Assert.Equal(@"C:\Tests\test.txt", item.GetProperty("fullPath").GetString());
        Assert.Equal("file", item.GetProperty("type").GetString());
        Assert.Equal(1234, item.GetProperty("size").GetInt64());

        // Unrequested fields must be absent (WhenWritingNull).
        Assert.False(item.TryGetProperty("extension", out _));
        Assert.False(item.TryGetProperty("dateCreated", out _));
        Assert.False(item.TryGetProperty("attributes", out _));

        JsonElement breakdown = root.GetProperty("breakdown");
        Assert.Equal(2u, breakdown.GetProperty("files").GetUInt32());
        Assert.Equal(0u, breakdown.GetProperty("folders").GetUInt32());

        // Tracker recorded the last search for index_info.
        LastSearchStats? last = tracker.Last;
        Assert.NotNull(last);
        Assert.Equal(100u, last!.TotalMatches);
        Assert.Equal(2u, last.AvailableInList);
    }

    [Fact]
    public void Search_RequestedMetadataFields_AppearInItems()
    {
        var (tool, fake, _) = CreateTool();
        fake.ResultCount = 1;
        fake.TotalResults = 1;

        string json = tool.Search(query: "a", fields: "extension,attributes,runcount");

        using var doc = Parse(json);
        JsonElement item = doc.RootElement.GetProperty("items")[0];
        Assert.Equal(".txt", item.GetProperty("extension").GetString());
        Assert.Equal(JsonValueKind.Array, item.GetProperty("attributes").ValueKind);
        Assert.Equal(7u, item.GetProperty("runCount").GetUInt32());
    }

    [Theory]
    [InlineData("name", "ascending", -1, 100, "", "offset")]
    [InlineData("name", "ascending", 0, 0, "", "maxResults")]
    [InlineData("name", "ascending", 0, 1001, "", "maxResults")]
    [InlineData("bogus", "ascending", 0, 100, "", "sort")]
    [InlineData("name", "sideways", 0, 100, "", "sortDirection")]
    [InlineData("name", "ascending", 0, 100, "bogus", "fields")]
    public void Search_InvalidParameters_ReturnValidationErrorWithoutSdkCalls(
        string sort, string direction, int offset, int maxResults, string fields, string expectedMention)
    {
        var (tool, fake, _) = CreateTool();

        string json = tool.Search(
            query: "a", sort: sort, sortDirection: direction,
            offset: offset, maxResults: maxResults, fields: fields);

        using var doc = Parse(json);
        Assert.Equal("invalid_parameters", doc.RootElement.GetProperty("status").GetString());
        Assert.Contains(expectedMention, doc.RootElement.GetProperty("error").GetString());

        // Validation must happen before any SDK/IPC interaction.
        Assert.Empty(fake.Calls);
    }

    [Fact]
    public void Search_EverythingNotRunning_ReturnsActionableError()
    {
        var (tool, _, _) = CreateTool(major: 0, minor: 0, revision: 0, build: 0);

        string json = tool.Search(query: "a");

        using var doc = Parse(json);
        Assert.Equal("not_running", doc.RootElement.GetProperty("status").GetString());
        Assert.Contains("Start Everything", doc.RootElement.GetProperty("error").GetString());
    }

    [Fact]
    public void Search_VersionTooOld_ReturnsActionableError()
    {
        var (tool, _, _) = CreateTool(minor: 3, revision: 99);

        string json = tool.Search(query: "a");

        using var doc = Parse(json);
        Assert.Equal("version_too_old", doc.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public void Search_Everything15_ReturnsInformationalRejection()
    {
        var (tool, _, _) = CreateTool(minor: 5, build: 1424);

        string json = tool.Search(query: "a");

        using var doc = Parse(json);
        Assert.Equal("version_unsupported", doc.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public void Search_QueryFailure_ReturnsQueryErrorWithSdkCode()
    {
        var (tool, fake, _) = CreateTool();
        fake.QuerySucceeds = false;
        fake.LastErrorCode = 2;

        string json = tool.Search(query: "a");

        using var doc = Parse(json);
        Assert.Equal("query_error", doc.RootElement.GetProperty("status").GetString());
        string error = doc.RootElement.GetProperty("error").GetString()!;
        Assert.Contains("2", error);
        Assert.Contains("not running", error);
    }

    [Fact]
    public void Search_MissingDll_ReturnsDllMissingStatus()
    {
        var client = new ThrowingEverythingClient(new DllNotFoundException("Everything64.dll"));
        var diagnostics = new EverythingDiagnostics(client, () => Array.Empty<string>());
        var tool = new EverythingSearchTool(diagnostics, client, new SearchStatsTracker());

        string json = tool.Search(query: "a");

        using var doc = Parse(json);
        Assert.Equal("dll_missing", doc.RootElement.GetProperty("status").GetString());
        Assert.Contains("packaging", doc.RootElement.GetProperty("error").GetString());
    }

    [Fact]
    public void Search_UnavailableSize_IsOmittedFromJson()
    {
        var (tool, fake, _) = CreateTool();
        fake.ResultCount = 1;
        fake.TotalResults = 1;
        fake.ResultSize = -1; // Everything sentinel for folders/volumes

        string json = tool.Search(query: "a", fields: "size");

        using var doc = Parse(json);
        JsonElement item = doc.RootElement.GetProperty("items")[0];
        Assert.False(item.TryGetProperty("size", out _));
    }

    [Fact]
    public void Search_ZeroSize_IsPreservedInJson()
    {
        var (tool, fake, _) = CreateTool();
        fake.ResultCount = 1;
        fake.TotalResults = 1;
        fake.ResultSize = 0;

        string json = tool.Search(query: "a", fields: "size");

        using var doc = Parse(json);
        JsonElement item = doc.RootElement.GetProperty("items")[0];
        Assert.True(item.TryGetProperty("size", out JsonElement size));
        Assert.Equal(0, size.GetInt64());
    }

    [Fact]
    public void Search_SlowOperation_ReturnsTimeoutWithoutBlocking()
    {
        var fake = new RecordingNativeFake
        {
            QueryDelay = TimeSpan.FromMilliseconds(900),
            ResultCount = 1,
            TotalResults = 1,
        };
        var client = new EverythingClient(fake);
        var diagnostics = new EverythingDiagnostics(client, () => new[] { "Everything" });
        var tool = new EverythingSearchTool(
            diagnostics, client, new SearchStatsTracker(), TimeSpan.FromMilliseconds(200));

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        string json = tool.Search(query: "a");
        stopwatch.Stop();

        using var doc = Parse(json);
        Assert.Equal("operation_timeout", doc.RootElement.GetProperty("status").GetString());
        Assert.Contains("seconds", doc.RootElement.GetProperty("error").GetString());

        // The caller must not wait for the abandoned native sequence.
        Assert.True(stopwatch.ElapsedMilliseconds < 850, $"blocked too long: {stopwatch.ElapsedMilliseconds} ms");
    }

    /// <summary>Client stub that throws on probe calls (simulates load failures).</summary>
    private sealed class ThrowingEverythingClient : IEverythingClient
    {
        private readonly Exception _exception;

        public ThrowingEverythingClient(Exception exception) => _exception = exception;

        public EverythingVersionInfo GetVersionInfo() => throw _exception;

        public SearchResult Search(SearchRequest request, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
