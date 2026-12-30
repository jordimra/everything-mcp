using System.ComponentModel;
using EverythingMcp.Integration;
using EverythingMcp.Integration.Models;
using ModelContextProtocol.Server;

namespace EverythingMcp.Server.Tools;

/// <summary>
/// MCP tool: Everything index information (spec: index-info). Reports version,
/// database state, best-effort target machine and the statistics of the last
/// search executed in this server session (tracked in-process; the SDK does not
/// expose query-wide file/folder totals under the v2 protocol).
/// </summary>
[McpServerToolType]
public sealed class EverythingIndexInfoTool
{
    private readonly EverythingDiagnostics _diagnostics;
    private readonly SearchStatsTracker _tracker;

    public EverythingIndexInfoTool(EverythingDiagnostics diagnostics, SearchStatsTracker tracker)
    {
        _diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
        _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
    }

    [McpServerTool(Name = "index_info")]
    [Description(
        "Returns Everything index information: version, database-loaded state, target machine (best-effort raw value) " +
        "and statistics of the last search executed in this server session. " +
        "Returns JSON {version,databaseLoaded,targetMachine,lastSearch?:{totalMatches,availableInList,breakdown:{files,folders,volumes,unknown}},note?}; " +
        "on failure {status,error}. Query statistics are per-query; database-wide totals are not available through Everything SDK v2.")]
    public string IndexInfo()
    {
        ServerProbeResult probe = _diagnostics.Probe();
        if (probe.Status != ServerStatus.Ok)
        {
            ServerLog.Error("index_info", $"probe {probe.Status}: {probe.Message}");
            return ToolMapper.Serialize(new ErrorOutput
            {
                Status = EverythingSearchTool.ToStatusName(probe.Status),
                Error = probe.Message,
            });
        }

        LastSearchStats? last = _tracker.Last;

        var output = new IndexInfoOutput
        {
            Version = probe.Version.Display,
            DatabaseLoaded = probe.Version.IsDatabaseLoaded,
            TargetMachine = probe.Version.TargetMachine,
            LastSearch = last is null ? null : ToolMapper.MapLastSearch(last),
            Note = last is null
                ? "No search has been executed in this server session yet; query statistics are unavailable."
                : null,
        };

        return ToolMapper.Serialize(output);
    }
}
