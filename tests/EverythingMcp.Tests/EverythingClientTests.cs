using EverythingMcp.Integration;
using EverythingMcp.Integration.Errors;
using EverythingMcp.Integration.Models;

namespace EverythingMcp.Tests;

/// <summary>
/// Unit tests of the serialized Everything facade against the recording fake
/// (task 3.2: sequence and serialization without a real Everything).
/// </summary>
public class EverythingClientTests
{
    [Fact]
    public void Search_SetsStateBeforeQuery_AndCopiesResults()
    {
        var fake = new RecordingNativeFake { ResultCount = 1, TotalResults = 1 };
        var client = new EverythingClient(fake);

        var result = client.Search(
            new SearchRequest
            {
                Query = "test.txt",
                MaxResults = 50,
                Offset = 10,
                Fields = new[] { MetadataField.Extension, MetadataField.Size, MetadataField.Created },
            },
            CancellationToken.None);

        var item = Assert.Single(result.Items);
        Assert.Equal("test.txt", item.Name);
        Assert.Equal(@"C:\Tests", item.Path);
        Assert.Equal(@"C:\Tests\test.txt", item.FullPath);
        Assert.Equal(ResultType.File, item.Type);
        Assert.Equal(".txt", item.Extension);
        Assert.Equal(1234, item.Size);
        Assert.NotNull(item.DateCreated);

        var calls = fake.Calls;
        Assert.Equal("1", ArgOf(calls, nameof(RecordingNativeFake.SetSort)));   // name ascending
        Assert.Equal("63", ArgOf(calls, nameof(RecordingNativeFake.SetRequestFlags))); // base 7 | ext 8 | size 16 | created 32
        Assert.Equal("50", ArgOf(calls, nameof(RecordingNativeFake.SetMax)));
        Assert.Equal("10", ArgOf(calls, nameof(RecordingNativeFake.SetOffset)));

        int reset = IndexOf(calls, nameof(RecordingNativeFake.Reset));
        int search = IndexOf(calls, nameof(RecordingNativeFake.SetSearchW));
        int query = IndexOf(calls, nameof(RecordingNativeFake.QueryWait));
        int reads = IndexOf(calls, nameof(RecordingNativeFake.GetNumResults));

        Assert.True(reset < search, "Reset must precede the state setup");
        Assert.True(search < query, "State setup must precede the query");
        Assert.True(query < reads, "Result reading must follow the query");

        foreach (var call in calls.Skip(search + 1).Take(query - search - 1))
        {
            Assert.StartsWith("Set", call.Call);
        }
    }

    [Fact]
    public void Search_QueryFailure_ThrowsTypedIpcException()
    {
        var fake = new RecordingNativeFake { QuerySucceeds = false, LastErrorCode = 2 };
        var client = new EverythingClient(fake);

        var ex = Assert.Throws<EverythingException>(
            () => client.Search(new SearchRequest { Query = "x" }, CancellationToken.None));

        Assert.Equal(EverythingErrorCode.Ipc, ex.ErrorCode);
        Assert.Contains("not running", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(-1L, null)]     // SDK sentinel "no size" -> unavailable
    [InlineData(0L, 0L)]        // real zero preserved
    [InlineData(1234L, 1234L)]  // real size preserved
    public void Search_SizeSentinel_MappedToUnavailable(long nativeSize, long? expected)
    {
        var fake = new RecordingNativeFake
        {
            ResultCount = 1,
            TotalResults = 1,
            ResultSize = nativeSize,
        };
        var client = new EverythingClient(fake);

        var result = client.Search(
            new SearchRequest { Query = "x", Fields = new[] { MetadataField.Size } },
            CancellationToken.None);

        var item = Assert.Single(result.Items);
        Assert.Equal(expected, item.Size);
    }

    [Fact]
    public async Task Search_ConcurrentCalls_DoNotInterleave()
    {
        var fake = new RecordingNativeFake
        {
            QueryDelay = TimeSpan.FromMilliseconds(60),
            ResultCount = 1,
            TotalResults = 1,
        };
        var client = new EverythingClient(fake);

        Task first = Task.Run(() => client.Search(new SearchRequest { Query = "AAA" }, CancellationToken.None));
        Task second = Task.Run(() => client.Search(new SearchRequest { Query = "BBB" }, CancellationToken.None));
        await Task.WhenAll(first, second);

        var calls = fake.Calls;

        // Each SDK sequence gets its own sequence id (Reset increments it).
        var sequences = calls.Select(c => c.Sequence).Distinct().Count();
        Assert.Equal(2, sequences);

        // The log must contain exactly one block per sequence (no interleaving).
        int transitions = 0;
        for (int i = 1; i < calls.Count; i++)
        {
            if (calls[i].Sequence != calls[i - 1].Sequence)
            {
                transitions++;
            }
        }

        Assert.Equal(1, transitions);

        // Each sequence ran entirely on a single thread.
        foreach (var group in calls.GroupBy(c => c.Sequence))
        {
            Assert.Single(group.Select(c => c.ThreadId).Distinct());
        }
    }

    [Fact]
    public void Search_CancelledToken_DoesNotTouchSdk()
    {
        var fake = new RecordingNativeFake();
        var client = new EverythingClient(fake);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(
            () => client.Search(new SearchRequest { Query = "x" }, cts.Token));

        Assert.Empty(fake.Calls);
    }

    [Fact]
    public void Search_RequestsOnlySelectedFields()
    {
        var fake = new RecordingNativeFake { ResultCount = 1, TotalResults = 1 };
        var client = new EverythingClient(fake);

        client.Search(
            new SearchRequest { Query = "x", Fields = new[] { MetadataField.Size } },
            CancellationToken.None);

        var calls = fake.Calls;
        Assert.Equal("23", ArgOf(calls, nameof(RecordingNativeFake.SetRequestFlags))); // base 7 | size 16
        Assert.DoesNotContain(calls, c => c.Call == nameof(RecordingNativeFake.GetResultExtension));
    }

    [Fact]
    public void Search_ComputesHasMoreAndBreakdown()
    {
        var fake = new RecordingNativeFake
        {
            ResultCount = 2,
            TotalResults = 100,
        };
        var client = new EverythingClient(fake);

        var result = client.Search(
            new SearchRequest { Query = "x", MaxResults = 2 },
            CancellationToken.None);

        Assert.Equal(2, result.Items.Count);
        Assert.True(result.HasMore);
        Assert.Equal(100u, result.TotalMatches);
        // The fake reports IsFileResult=true for every in-range index.
        Assert.Equal(2u, result.Breakdown.Files);
        Assert.Equal(0u, result.Breakdown.Folders);
        Assert.Equal(0u, result.Breakdown.Volumes);
    }

    [Fact]
    public void GetVersionInfo_ReturnsReadableAndUnreadableShapes()
    {
        var fake = new RecordingNativeFake();
        var client = new EverythingClient(fake);

        var info = client.GetVersionInfo();
        Assert.True(info.IsProbeReadable);
        Assert.Equal("1.4.1.1032", info.Display);
        Assert.True(info.IsDatabaseLoaded);

        var offline = new RecordingNativeFake
        {
            MajorVersion = 0,
            MinorVersion = 0,
            Revision = 0,
            Build = 0,
            DatabaseLoaded = false,
        };
        var unreadable = new EverythingClient(offline).GetVersionInfo();
        Assert.False(unreadable.IsProbeReadable);
        Assert.Equal("unknown", unreadable.Display);
    }

    private static int IndexOf(IReadOnlyList<RecordedCall> calls, string name)
    {
        int index = calls.ToList().FindIndex(c => c.Call == name);
        Assert.True(index >= 0, $"Call not recorded: {name}");
        return index;
    }

    private static string? ArgOf(IReadOnlyList<RecordedCall> calls, string name)
    {
        var call = calls.First(c => c.Call == name);
        return call.Arg;
    }
}
