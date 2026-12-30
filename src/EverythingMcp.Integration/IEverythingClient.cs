using EverythingMcp.Integration.Models;

namespace EverythingMcp.Integration;

/// <summary>
/// Everything integration facade used by the MCP server layer.
/// Implementations guarantee that all SDK access is serialized and that
/// managed results are fully copied before returning.
/// </summary>
public interface IEverythingClient
{
    /// <summary>Reads Everything version, database state and target machine through the SDK IPC.</summary>
    EverythingVersionInfo GetVersionInfo();

    /// <summary>
    /// Executes one serialized SDK sequence (state setup, query, result reading)
    /// and returns the page of results plus query statistics.
    /// </summary>
    SearchResult Search(SearchRequest request, CancellationToken cancellationToken);
}
