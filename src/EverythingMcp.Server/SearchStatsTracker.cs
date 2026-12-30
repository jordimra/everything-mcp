using EverythingMcp.Integration.Models;

namespace EverythingMcp.Server;

/// <summary>Statistics of the last search executed in this server session.</summary>
public sealed record LastSearchStats(uint TotalMatches, uint AvailableInList, ResultPageBreakdown Breakdown);

/// <summary>
/// Tracks the last successful search so <c>index_info</c> can report query
/// statistics without touching SDK list state outside a serialized sequence.
/// </summary>
public sealed class SearchStatsTracker
{
    private readonly object _gate = new();
    private LastSearchStats? _last;

    public LastSearchStats? Last
    {
        get
        {
            lock (_gate)
            {
                return _last;
            }
        }
    }

    public void Record(SearchResult result)
    {
        var stats = new LastSearchStats(result.TotalMatches, (uint)result.Items.Count, result.Breakdown);
        lock (_gate)
        {
            _last = stats;
        }
    }
}
