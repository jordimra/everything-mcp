using System.Text.Json;
using System.Text.Json.Serialization;
using EverythingMcp.Integration.Models;

namespace EverythingMcp.Server.Tools;

/// <summary>Actionable error payload returned by tools instead of throwing
/// (the MCP SDK replaces thrown exception messages with a generic isError text).</summary>
public sealed class ErrorOutput
{
    [JsonPropertyName("status")]
    public string Status { get; set; } = "";

    [JsonPropertyName("error")]
    public string Error { get; set; } = "";
}

public sealed class SearchItemOutput
{
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public string FullPath { get; set; } = "";
    public string Type { get; set; } = "";
    public string? Extension { get; set; }
    public long? Size { get; set; }
    public DateTime? DateCreated { get; set; }
    public DateTime? DateModified { get; set; }
    public DateTime? DateAccessed { get; set; }
    public IReadOnlyList<string>? Attributes { get; set; }
    public uint? RunCount { get; set; }
}

public sealed class BreakdownOutput
{
    public uint Files { get; set; }
    public uint Folders { get; set; }
    public uint Volumes { get; set; }
    public uint Unknown { get; set; }
}

public sealed class SearchOutput
{
    public IReadOnlyList<SearchItemOutput> Items { get; set; } = Array.Empty<SearchItemOutput>();
    public uint TotalMatches { get; set; }
    public bool HasMore { get; set; }
    public BreakdownOutput Breakdown { get; set; } = new();
}

public sealed class LastSearchOutput
{
    public uint TotalMatches { get; set; }
    public uint AvailableInList { get; set; }
    public BreakdownOutput Breakdown { get; set; } = new();
}

public sealed class IndexInfoOutput
{
    public string Version { get; set; } = "";
    public bool DatabaseLoaded { get; set; }
    public uint TargetMachine { get; set; }
    public LastSearchOutput? LastSearch { get; set; }
    public string? Note { get; set; }
}

/// <summary>
/// Source-generated JSON context (AOT-safe): reflection-based serialization
/// is not trim/AOT safe and the approved publish strategy is NativeAOT.
/// Null properties are omitted so unrequested metadata fields do not appear.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(SearchOutput))]
[JsonSerializable(typeof(SearchItemOutput))]
[JsonSerializable(typeof(BreakdownOutput))]
[JsonSerializable(typeof(ErrorOutput))]
[JsonSerializable(typeof(IndexInfoOutput))]
[JsonSerializable(typeof(LastSearchOutput))]
public partial class ToolJsonContext : JsonSerializerContext
{
}

/// <summary>Maps integration models to wire DTOs and serializes them.</summary>
public static class ToolMapper
{
    public static SearchOutput MapSearch(SearchResult result) => new()
    {
        Items = result.Items.Select(MapItem).ToList(),
        TotalMatches = result.TotalMatches,
        HasMore = result.HasMore,
        Breakdown = MapBreakdown(result.Breakdown),
    };

    public static LastSearchOutput MapLastSearch(LastSearchStats stats) => new()
    {
        TotalMatches = stats.TotalMatches,
        AvailableInList = stats.AvailableInList,
        Breakdown = MapBreakdown(stats.Breakdown),
    };

    public static BreakdownOutput MapBreakdown(ResultPageBreakdown breakdown) => new()
    {
        Files = breakdown.Files,
        Folders = breakdown.Folders,
        Volumes = breakdown.Volumes,
        Unknown = breakdown.Unknown,
    };

    private static SearchItemOutput MapItem(SearchItem item) => new()
    {
        Name = item.Name,
        Path = item.Path,
        FullPath = item.FullPath,
        Type = item.Type.ToString().ToLowerInvariant(),
        Extension = item.Extension,
        Size = item.Size,
        DateCreated = item.DateCreated,
        DateModified = item.DateModified,
        DateAccessed = item.DateAccessed,
        Attributes = item.Attributes,
        RunCount = item.RunCount,
    };

    /// <summary>AOT-safe serialization through the source-generated context
    /// (type-specific JsonTypeInfo overloads; no reflection-based APIs).</summary>
    public static string Serialize(SearchOutput value) =>
        JsonSerializer.Serialize(value, ToolJsonContext.Default.SearchOutput);

    public static string Serialize(ErrorOutput value) =>
        JsonSerializer.Serialize(value, ToolJsonContext.Default.ErrorOutput);

    public static string Serialize(IndexInfoOutput value) =>
        JsonSerializer.Serialize(value, ToolJsonContext.Default.IndexInfoOutput);
}
