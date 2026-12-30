using System.ComponentModel;
using EverythingMcp.Integration;
using EverythingMcp.Integration.Errors;
using EverythingMcp.Integration.Models;
using ModelContextProtocol.Server;

namespace EverythingMcp.Server.Tools;

/// <summary>
/// MCP tool: file/folder search over the Everything index (spec: file-search,
/// result-metadata). Validation happens before any SDK/IPC call; failures are
/// returned as actionable JSON error payloads (never thrown: the MCP SDK
/// replaces exception messages with a generic isError text) and logged to stderr.
/// </summary>
[McpServerToolType]
public sealed class EverythingSearchTool
{
    public const int DefaultMaxResults = 100;
    public const int MaxResultsLimit = 1000;

    /// <summary>Proposed default operation timeout (caller-side bound; adjustable).</summary>
    public static readonly TimeSpan DefaultOperationTimeout = TimeSpan.FromSeconds(30);

    private static readonly string[] SortFields = { "name", "path", "size", "extension", "created", "modified", "accessed" };
    private static readonly string[] SortDirections = { "ascending", "descending" };
    private static readonly string[] MetadataFieldNames = { "extension", "size", "created", "modified", "accessed", "attributes", "runcount" };

    private readonly EverythingDiagnostics _diagnostics;
    private readonly IEverythingClient _client;
    private readonly SearchStatsTracker _tracker;
    private readonly TimeSpan _operationTimeout;

    public EverythingSearchTool(
        EverythingDiagnostics diagnostics,
        IEverythingClient client,
        SearchStatsTracker tracker,
        TimeSpan? operationTimeout = null)
    {
        _diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
        _operationTimeout = operationTimeout ?? DefaultOperationTimeout;
    }

    [McpServerTool(Name = "search")]
    [Description(
        "Search files, folders and volumes in the Everything index. The query uses Everything search syntax. " +
        "Returns JSON. On success: {items:[{name,path,fullPath,type,extension?,size?,dateCreated?,dateModified?,dateAccessed?,attributes?[],runCount?}],totalMatches,hasMore,breakdown:{files,folders,volumes,unknown}}. " +
        "On failure: {status,error} with actionable guidance; status is one of: invalid_parameters, dll_missing, architecture_mismatch, not_running, version_too_old, version_unsupported, version_unknown, query_error, operation_timeout. " +
        "Note: query-wide file/folder totals are not available through Everything SDK v2; breakdown covers the returned page only.")]
    public string Search(
        [Description("Search query using Everything syntax (e.g. 'report', 'ext:pdf size:>1mb'). An empty query matches everything.")] string query = "",
        [Description("Also match against paths instead of names only.")] bool matchPath = false,
        [Description("Case-sensitive matching.")] bool matchCase = false,
        [Description("Match whole words only.")] bool matchWholeWord = false,
        [Description("Treat the query as a regular expression.")] bool regex = false,
        [Description("Sort field: name|path|size|extension|created|modified|accessed.")] string sort = "name",
        [Description("Sort direction: ascending|descending.")] string sortDirection = "ascending",
        [Description("Result offset for pagination (>= 0).")] int offset = 0,
        [Description("Maximum results to return (1-1000, default 100; validation errors report the exact bounds).")] int maxResults = DefaultMaxResults,
        [Description("Comma-separated optional metadata fields: extension,size,created,modified,accessed,attributes,runcount.")] string fields = "")
    {
        if (!TryParse(query, matchPath, matchCase, matchWholeWord, regex, sort, sortDirection, offset, maxResults, fields,
                      out SearchRequest request, out ErrorOutput? validationError))
        {
            ServerLog.Error("search", validationError!.Error);
            return ToolMapper.Serialize(validationError);
        }

        try
        {
            // The timeout bounds the caller-side wait only: an in-flight SDK
            // sequence cannot be aborted mid-IPC and completes under the
            // client lock; subsequent operations queue behind it with their
            // own bounded wait (documented limitation, design D5).
            return RunWithTimeout(() =>
            {
                ServerProbeResult probe = _diagnostics.Probe();
                if (probe.Status != ServerStatus.Ok)
                {
                    ServerLog.Error("search", $"probe {probe.Status}: {probe.Message}");
                    return ToolMapper.Serialize(new ErrorOutput { Status = ToStatusName(probe.Status), Error = probe.Message });
                }

                try
                {
                    SearchResult result = _client.Search(request, CancellationToken.None);
                    _tracker.Record(result);
                    return ToolMapper.Serialize(ToolMapper.MapSearch(result));
                }
                catch (EverythingException ex)
                {
                    ServerLog.Error("search", $"query failed ({ex.ErrorCode}): {ex.Message}");
                    return ToolMapper.Serialize(new ErrorOutput
                    {
                        Status = "query_error",
                        Error = $"Everything SDK error {(uint)ex.ErrorCode} ({ex.ErrorCode}): {ex.Message}",
                    });
                }
            }, _operationTimeout);
        }
        catch (TimeoutException ex)
        {
            ServerLog.Error("search", ex.Message);
            return ToolMapper.Serialize(new ErrorOutput
            {
                Status = "operation_timeout",
                Error = ex.Message + " The SDK sequence may still complete in the background; retry shortly.",
            });
        }
    }

    /// <summary>
    /// Runs <paramref name="action"/> on a worker thread with a caller-side
    /// timeout. On timeout the worker is left running (the native IPC call
    /// cannot be aborted); its eventual fault is observed and logged so no
    /// failure is silent.
    /// </summary>
    private static T RunWithTimeout<T>(Func<T> action, TimeSpan timeout)
    {
        Task<T> task = Task.Run(action);
        if (!task.Wait(timeout))
        {
            task.ContinueWith(
                abandoned => ServerLog.Error("search", $"abandoned operation faulted: {abandoned.Exception?.Message}"),
                CancellationToken.None);
            throw new TimeoutException(
                $"The Everything operation did not complete within {timeout.TotalSeconds:0.##} seconds.");
        }

        return task.Result;
    }

    private static bool TryParse(
        string query, bool matchPath, bool matchCase, bool matchWholeWord, bool regex,
        string sort, string sortDirection, int offset, int maxResults, string fields,
        out SearchRequest request, out ErrorOutput? error)
    {
        request = null!;
        error = null;

        if (offset < 0)
        {
            error = InvalidParameter($"offset must be >= 0 (received {offset}).");
            return false;
        }

        if (maxResults < 1 || maxResults > MaxResultsLimit)
        {
            error = InvalidParameter($"maxResults must be between 1 and {MaxResultsLimit} (received {maxResults}).");
            return false;
        }

        if (string.IsNullOrEmpty(sort) || !SortFields.Contains(sort, StringComparer.OrdinalIgnoreCase))
        {
            error = InvalidParameter($"sort must be one of: {string.Join("|", SortFields)} (received '{sort}').");
            return false;
        }

        if (string.IsNullOrEmpty(sortDirection) || !SortDirections.Contains(sortDirection, StringComparer.OrdinalIgnoreCase))
        {
            error = InvalidParameter($"sortDirection must be one of: {string.Join("|", SortDirections)} (received '{sortDirection}').");
            return false;
        }

        var parsedFields = new List<MetadataField>();
        foreach (string raw in (fields ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!MetadataFieldNames.Contains(raw, StringComparer.OrdinalIgnoreCase))
            {
                error = InvalidParameter($"fields contains unknown '{raw}'; allowed values: {string.Join(",", MetadataFieldNames)}.");
                return false;
            }

            parsedFields.Add(ParseMetadataField(raw));
        }

        request = new SearchRequest
        {
            Query = query ?? string.Empty,
            MatchPath = matchPath,
            MatchCase = matchCase,
            MatchWholeWord = matchWholeWord,
            Regex = regex,
            Sort = ParseSortField(sort),
            Direction = string.Equals(sortDirection, "descending", StringComparison.OrdinalIgnoreCase)
                ? SortDirection.Descending
                : SortDirection.Ascending,
            Offset = (uint)offset,
            MaxResults = (uint)maxResults,
            Fields = parsedFields,
        };

        return true;
    }

    private static ErrorOutput InvalidParameter(string detail) =>
        new() { Status = "invalid_parameters", Error = detail };

    private static SortField ParseSortField(string sort) => sort.ToLowerInvariant() switch
    {
        "name" => SortField.Name,
        "path" => SortField.Path,
        "size" => SortField.Size,
        "extension" => SortField.Extension,
        "created" => SortField.Created,
        "modified" => SortField.Modified,
        "accessed" => SortField.Accessed,
        _ => throw new InvalidOperationException($"Unexpected sort value validated earlier: {sort}"),
    };

    private static MetadataField ParseMetadataField(string field) => field.ToLowerInvariant() switch
    {
        "extension" => MetadataField.Extension,
        "size" => MetadataField.Size,
        "created" => MetadataField.Created,
        "modified" => MetadataField.Modified,
        "accessed" => MetadataField.Accessed,
        "attributes" => MetadataField.Attributes,
        "runcount" => MetadataField.RunCount,
        _ => throw new InvalidOperationException($"Unexpected metadata field validated earlier: {field}"),
    };

    internal static string ToStatusName(ServerStatus status) => status switch
    {
        ServerStatus.Ok => "ok",
        ServerStatus.DllMissing => "dll_missing",
        ServerStatus.ArchitectureMismatch => "architecture_mismatch",
        ServerStatus.NotRunning => "not_running",
        ServerStatus.VersionTooOld => "version_too_old",
        ServerStatus.VersionUnsupported => "version_unsupported",
        ServerStatus.VersionUnknown => "version_unknown",
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };
}
