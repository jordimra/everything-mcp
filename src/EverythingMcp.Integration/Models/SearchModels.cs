namespace EverythingMcp.Integration.Models;

/// <summary>Kind of Everything result entry.</summary>
public enum ResultType
{
    Unknown,
    File,
    Folder,
    Volume,
}

/// <summary>Sortable fields exposed by the server (SDK sort constants).</summary>
public enum SortField
{
    Name,
    Path,
    Size,
    Extension,
    Created,
    Modified,
    Accessed,
}

/// <summary>Sort direction.</summary>
public enum SortDirection
{
    Ascending,
    Descending,
}

/// <summary>Optional per-result metadata fields requested by the caller.</summary>
public enum MetadataField
{
    Extension,
    Size,
    Created,
    Modified,
    Accessed,
    Attributes,
    RunCount,
}

/// <summary>Validated search request consumed by the integration layer.</summary>
public sealed record SearchRequest
{
    /// <summary>Everything search syntax query.</summary>
    public required string Query { get; init; }

    public bool MatchPath { get; init; }

    public bool MatchCase { get; init; }

    public bool MatchWholeWord { get; init; }

    public bool Regex { get; init; }

    public SortField Sort { get; init; } = SortField.Name;

    public SortDirection Direction { get; init; } = SortDirection.Ascending;

    /// <summary>Pagination offset (SDK SetOffset).</summary>
    public uint Offset { get; init; }

    /// <summary>Maximum results to return (SDK SetMax).</summary>
    public uint MaxResults { get; init; } = 100;

    /// <summary>Optional metadata fields to request for each result.</summary>
    public IReadOnlyCollection<MetadataField> Fields { get; init; } = Array.Empty<MetadataField>();
}

/// <summary>One search result entry. Optional metadata is null when not requested or not provided by Everything.</summary>
public sealed record SearchItem
{
    public required string Name { get; init; }

    public required string Path { get; init; }

    public required string FullPath { get; init; }

    public required ResultType Type { get; init; }

    public string? Extension { get; set; }

    public long? Size { get; set; }

    public DateTime? DateCreated { get; set; }

    public DateTime? DateModified { get; set; }

    public DateTime? DateAccessed { get; set; }

    public IReadOnlyList<string>? Attributes { get; set; }

    public uint? RunCount { get; set; }
}

/// <summary>
/// Per-type breakdown of the RETURNED PAGE only. The SDK v2 in v2 protocol
/// mode does not provide query-wide file/folder counts (GetNumFileResults,
/// GetNumFolderResults, GetTotFileResults and GetTotFolderResults are v1-only
/// and yield INVALIDCALL under v2; verified in sdk/src/Everything.c), so the
/// breakdown is computed from per-item types of the current page.
/// </summary>
public sealed record ResultPageBreakdown(uint Files, uint Folders, uint Volumes, uint Unknown);

/// <summary>
/// Search outcome: page of items plus query statistics.
/// TotalMatches is the query-wide match count (SDK GetTotResults, valid in
/// v2 mode); query-wide file/folder totals are not available (see
/// <see cref="ResultPageBreakdown"/>).
/// </summary>
public sealed record SearchResult(
    IReadOnlyList<SearchItem> Items,
    uint TotalMatches,
    bool HasMore,
    ResultPageBreakdown Breakdown);
