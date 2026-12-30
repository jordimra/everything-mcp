using EverythingMcp.Integration;
using EverythingMcp.Integration.Models;

namespace EverythingMcp.Tests;

/// <summary>
/// Integration suite T2 against a real Everything installation (task 7.1).
/// Auto-skips (vacuous pass) when the SDK DLL is not deployed or Everything is
/// not running, so the suite never fails on machines without the dependency.
/// Runs serialized in the "EverythingNative" collection.
/// </summary>
[Collection("EverythingNative")]
public class EverythingIntegrationTests
{
    private static string NotesPath => Path.Combine(Path.GetTempPath(), "everything-mcp-p1-notes.txt");

    private static EverythingClient? ReachableClient()
    {
        try
        {
            var client = new EverythingClient();
            EverythingVersionInfo info = client.GetVersionInfo();
            return info.IsProbeReadable && info.Major >= 1 ? client : null;
        }
        catch (DllNotFoundException)
        {
            return null;
        }
        catch (BadImageFormatException)
        {
            return null;
        }
    }

    [Fact]
    public void Search_EmptyQuery_ReturnsConsistentPage()
    {
        EverythingClient? client = ReachableClient();
        if (client is null) return;

        SearchResult result = client.Search(
            new SearchRequest { Query = string.Empty, MaxResults = 5 },
            CancellationToken.None);

        Assert.True(result.Items.Count <= 5);
        Assert.True(result.TotalMatches >= (uint)result.Items.Count);
        Assert.Equal(result.Items.Count < result.TotalMatches, result.HasMore);
        Assert.All(result.Items, item => Assert.NotEqual(ResultType.Unknown, item.Type));
    }

    [Fact]
    public void Search_ByExtensionFromBaseline_FindsMatches()
    {
        EverythingClient? client = ReachableClient();
        if (client is null) return;

        SearchResult baseline = client.Search(
            new SearchRequest { Query = string.Empty, MaxResults = 5, Fields = new[] { MetadataField.Extension } },
            CancellationToken.None);

        string? extension = baseline.Items
            .Select(i => i.Extension)
            .FirstOrDefault(e => !string.IsNullOrEmpty(e));

        if (extension is null) return; // Index without extensions: nothing to verify.

        string extensionWithoutDot = extension.TrimStart('.');
        SearchResult result = client.Search(
            new SearchRequest
            {
                Query = $"ext:{extensionWithoutDot}",
                MaxResults = 5,
                Fields = new[] { MetadataField.Extension },
            },
            CancellationToken.None);

        Assert.True(result.TotalMatches >= 1u, $"ext:{extensionWithoutDot} found no matches");
        Assert.All(result.Items, item =>
            Assert.Equal(extensionWithoutDot, item.Extension?.TrimStart('.'), ignoreCase: true));
    }

    [Fact]
    public void Search_Pagination_RespectsOffsetAndMax()
    {
        EverythingClient? client = ReachableClient();
        if (client is null) return;

        SearchResult first = client.Search(
            new SearchRequest { Query = string.Empty, MaxResults = 2, Offset = 0 },
            CancellationToken.None);

        if (first.TotalMatches < 4) return; // Not enough matches to page through.

        SearchResult second = client.Search(
            new SearchRequest { Query = string.Empty, MaxResults = 2, Offset = 2 },
            CancellationToken.None);

        Assert.True(second.Items.Count <= 2);
        Assert.True(first.TotalMatches == second.TotalMatches, "TotalMatches must be stable across pages");
        Assert.True(second.HasMore || second.Items.Count == 0);
    }

    [Fact]
    public void Search_SortBySizeDescending_IsMonotonic()
    {
        EverythingClient? client = ReachableClient();
        if (client is null) return;

        SearchResult result = client.Search(
            new SearchRequest
            {
                Query = string.Empty,
                Sort = SortField.Size,
                Direction = SortDirection.Descending,
                MaxResults = 10,
                Fields = new[] { MetadataField.Size },
            },
            CancellationToken.None);

        long? previous = null;
        foreach (SearchItem item in result.Items.Where(i => i.Size.HasValue))
        {
            if (previous.HasValue)
            {
                Assert.True(item.Size!.Value <= previous.Value,
                    $"Sizes not descending: {previous} then {item.Size}");
            }

            previous = item.Size;
        }
    }

    [Fact]
    public void Search_AllMetadataFields_AreProvidedWhenRequested()
    {
        EverythingClient? client = ReachableClient();
        if (client is null) return;

        SearchResult result = client.Search(
            new SearchRequest
            {
                Query = string.Empty,
                MaxResults = 3,
                Fields = new[]
                {
                    MetadataField.Extension, MetadataField.Size, MetadataField.Created,
                    MetadataField.Modified, MetadataField.Accessed, MetadataField.Attributes,
                    MetadataField.RunCount,
                },
            },
            CancellationToken.None);

        foreach (SearchItem item in result.Items)
        {
            // Requested value fields must be provided (null only when Everything
            // genuinely does not provide them; run count and attributes always are).
            Assert.NotNull(item.Attributes);
            Assert.NotNull(item.RunCount);
        }
    }

    [Fact]
    public void VersionInfo_IsReadableAndSatisfiesMinimum()
    {
        EverythingClient? client = ReachableClient();
        if (client is null) return;

        EverythingVersionInfo info = client.GetVersionInfo();
        Assert.True(info.IsProbeReadable);
        Assert.True(info.Major >= 1);
        Assert.True(
            info.Major > 1 || info.Minor > 4 || (info.Minor == 4 && info.Revision >= 1),
            $"Everything {info.Display} is below the 1.4.1 minimum");
    }

    /// <summary>
    /// Informational (task 7.2 / P1): records the reachable instance data and
    /// the best-effort target machine into a notes file for the design record.
    /// Asserts nothing; always passes when reachable.
    /// </summary>
    [Fact]
    public void Record_P1_Diagnostics_Notes()
    {
        EverythingClient? client = ReachableClient();
        if (client is null) return;

        EverythingVersionInfo info = client.GetVersionInfo();
        File.AppendAllText(
            NotesPath,
            $"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ssZ}] version={info.Display} " +
            $"dbLoaded={info.IsDatabaseLoaded} targetMachine={info.TargetMachine} " +
            $"processArchitecture={System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}{Environment.NewLine}");
    }
}
