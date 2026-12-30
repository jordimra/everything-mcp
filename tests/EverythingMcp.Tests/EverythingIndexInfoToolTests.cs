using System.Text.Json;
using EverythingMcp.Integration;
using EverythingMcp.Integration.Models;
using EverythingMcp.Server;
using EverythingMcp.Server.Tools;

namespace EverythingMcp.Tests;

/// <summary>
/// Unit tests of the index_info MCP tool (task 5.2).
/// </summary>
public class EverythingIndexInfoToolTests
{
    private static (EverythingIndexInfoTool Tool, SearchStatsTracker Tracker, RecordingNativeFake Fake) CreateTool(
        uint major = 1, uint minor = 4, uint revision = 1, uint build = 1032, bool dbLoaded = true)
    {
        var fake = new RecordingNativeFake
        {
            MajorVersion = major,
            MinorVersion = minor,
            Revision = revision,
            Build = build,
            DatabaseLoaded = dbLoaded,
        };

        var client = new EverythingClient(fake);
        var diagnostics = new EverythingDiagnostics(client, () => new[] { "Everything" });
        var tracker = new SearchStatsTracker();
        return (new EverythingIndexInfoTool(diagnostics, tracker), tracker, fake);
    }

    [Fact]
    public void IndexInfo_WithoutPreviousSearch_ReportsVersionAndNote()
    {
        var (tool, _, _) = CreateTool();

        string json = tool.IndexInfo();
        using var doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        Assert.Equal("1.4.1.1032", root.GetProperty("version").GetString());
        Assert.True(root.GetProperty("databaseLoaded").GetBoolean());
        Assert.False(root.TryGetProperty("lastSearch", out _));
        Assert.Contains("No search has been executed", root.GetProperty("note").GetString());
    }

    [Fact]
    public void IndexInfo_WithTrackedSearch_ReportsStatistics()
    {
        var (tool, tracker, _) = CreateTool();
        tracker.Record(new SearchResult(
            new[] { new SearchItem { Name = "a", Path = @"C:\", FullPath = @"C:\a", Type = ResultType.File } },
            TotalMatches: 42,
            HasMore: true,
            Breakdown: new ResultPageBreakdown(1, 0, 0, 0)));

        string json = tool.IndexInfo();
        using var doc = JsonDocument.Parse(json);
        JsonElement last = doc.RootElement.GetProperty("lastSearch");

        Assert.Equal(42u, last.GetProperty("totalMatches").GetUInt32());
        Assert.Equal(1u, last.GetProperty("availableInList").GetUInt32());
        Assert.Equal(1u, last.GetProperty("breakdown").GetProperty("files").GetUInt32());
        Assert.False(doc.RootElement.TryGetProperty("note", out _));
    }

    [Fact]
    public void IndexInfo_DatabaseNotLoaded_ReportsState()
    {
        var (tool, _, _) = CreateTool(dbLoaded: false);

        string json = tool.IndexInfo();
        using var doc = JsonDocument.Parse(json);
        Assert.False(doc.RootElement.GetProperty("databaseLoaded").GetBoolean());
    }

    [Fact]
    public void IndexInfo_EverythingNotRunning_ReturnsError()
    {
        var (tool, _, _) = CreateTool(major: 0, minor: 0, revision: 0, build: 0);

        string json = tool.IndexInfo();
        using var doc = JsonDocument.Parse(json);
        Assert.Equal("not_running", doc.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public void IndexInfo_Everything15_ReturnsInformationalRejection()
    {
        var (tool, _, _) = CreateTool(minor: 5, build: 1424);

        string json = tool.IndexInfo();
        using var doc = JsonDocument.Parse(json);
        Assert.Equal("version_unsupported", doc.RootElement.GetProperty("status").GetString());
    }
}
