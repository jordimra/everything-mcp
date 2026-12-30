using System.Runtime.InteropServices;
using EverythingMcp.Integration;
using EverythingMcp.Integration.Models;

namespace EverythingMcp.Tests;

/// <summary>
/// Integration smoke test against a real Everything installation (task 3.2:
/// manual smoke). Degrades gracefully when the SDK DLL is not deployed or
/// Everything is not running, so it never fails on machines without the
/// dependency; full coverage lives in phase 6 (task 7.1).
/// </summary>
[Collection("EverythingNative")]
public class EverythingClientSmokeTests
{
    [Fact]
    public void ProbeAndBasicSearchAgainstLocalEverything()
    {
        EverythingVersionInfo info;
        try
        {
            info = new EverythingClient().GetVersionInfo();
        }
        catch (DllNotFoundException)
        {
            return; // SDK DLL not deployed on this machine: nothing to verify.
        }
        catch (BadImageFormatException)
        {
            return; // Architecture mismatch on this machine: nothing to verify.
        }

        if (!info.IsProbeReadable)
        {
            // Everything is not running: graceful degradation is the specified behavior.
            Assert.Equal("unknown", info.Display);
            return;
        }

        // Everything is reachable: verify the approved version range and a real search.
        Assert.True(info.Major >= 1, $"Unexpected Everything version: {info.Display}");

        var result = new EverythingClient().Search(
            new SearchRequest { Query = string.Empty, MaxResults = 5 },
            CancellationToken.None);

        Assert.NotNull(result.Items);
        Assert.True(result.Items.Count <= 5);
        Assert.True(result.TotalMatches >= (uint)result.Items.Count);

        // Base fields must be present and well-formed on every returned item.
        foreach (SearchItem item in result.Items)
        {
            Assert.False(string.IsNullOrEmpty(item.Name));
            Assert.False(string.IsNullOrEmpty(item.FullPath));
            Assert.True(item.Type != ResultType.Unknown);
        }
    }

    [Fact]
    public void DiagnosticsProbeAgainstLocalEverything()
    {
        ServerProbeResult probe;
        try
        {
            probe = new EverythingDiagnostics().Probe();
        }
        catch (DllNotFoundException)
        {
            return; // SDK DLL not deployed on this machine: nothing to verify.
        }
        catch (BadImageFormatException)
        {
            return; // Architecture mismatch on this machine: nothing to verify.
        }

        if (probe.Status == ServerStatus.NotRunning)
        {
            return; // Everything not running here: graceful path already covered.
        }

        Assert.Equal(ServerStatus.Ok, probe.Status);
        Assert.True(probe.Version.IsProbeReadable);
        Assert.True(probe.Version.Major >= 1, $"Unexpected version: {probe.Version.Display}");
    }
}
