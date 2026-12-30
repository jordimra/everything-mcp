using EverythingMcp.Integration;
using EverythingMcp.Integration.Models;

namespace EverythingMcp.Tests;

/// <summary>
/// Unit tests of the dependency probe and version gate (tasks 4.1/4.2, T4):
/// a mocked client drives every status class without real Everything.
/// </summary>
public class EverythingDiagnosticsTests
{
    private static IEverythingClient ClientWith(
        uint major = 1, uint minor = 4, uint revision = 1, uint build = 1032,
        Exception? throwOnProbe = null)
    {
        var fake = new RecordingNativeFake
        {
            MajorVersion = major,
            MinorVersion = minor,
            Revision = revision,
            Build = build,
        };

        if (throwOnProbe is not null)
        {
            return new ThrowingClient(throwOnProbe);
        }

        return new EverythingClient(fake);
    }

    [Fact]
    public void Probe_OkVersion_ReturnsOk()
    {
        var diagnostics = new EverythingDiagnostics(ClientWith(), () => new[] { "Everything" });
        var result = diagnostics.Probe();

        Assert.Equal(ServerStatus.Ok, result.Status);
        Assert.Equal("1.4.1.1032", result.Version.Display);
        Assert.Contains("reachable", result.Message);
    }

    [Fact]
    public void Probe_ExactMinimum_141_IsOk()
    {
        var diagnostics = new EverythingDiagnostics(ClientWith(1, 4, 1, 0), () => Array.Empty<string>());
        Assert.Equal(ServerStatus.Ok, diagnostics.Probe().Status);
    }

    [Theory]
    [InlineData(1, 3, 99, 99)]  // 1.3.x: pre-1.4
    [InlineData(1, 4, 0, 999)]  // 1.4.0: below the 1.4.1 minimum
    public void Probe_BelowMinimum_ReturnsVersionTooOld(uint major, uint minor, uint revision, uint build)
    {
        var diagnostics = new EverythingDiagnostics(ClientWith(major, minor, revision, build), () => Array.Empty<string>());
        var result = diagnostics.Probe();

        Assert.Equal(ServerStatus.VersionTooOld, result.Status);
        Assert.Contains("1.4.1", result.Message);
    }

    [Theory]
    [InlineData(1, 5, 0, 1424)]
    [InlineData(1, 6, 0, 0)]
    [InlineData(2, 0, 0, 0)]
    public void Probe_AtLeast15_ReturnsVersionUnsupported(uint major, uint minor, uint revision, uint build)
    {
        var diagnostics = new EverythingDiagnostics(ClientWith(major, minor, revision, build), () => Array.Empty<string>());
        var result = diagnostics.Probe();

        Assert.Equal(ServerStatus.VersionUnsupported, result.Status);
        Assert.Contains("1.4.1", result.Message);
    }

    [Fact]
    public void Probe_NotRunning_WithoutAnyProcess_SuggestsInstallation()
    {
        var diagnostics = new EverythingDiagnostics(ClientWith(0, 0, 0, 0), () => new[] { "explorer", "dotnet" });
        var result = diagnostics.Probe();

        Assert.Equal(ServerStatus.NotRunning, result.Status);
        Assert.False(result.InstallationLikelyDetected);
        Assert.Contains("not running", result.Message);
        Assert.Contains("voidtools.com", result.Message);
    }

    [Fact]
    public void Probe_NotRunning_WithEverythingProcess_DoesNotClaimUninstalled()
    {
        var diagnostics = new EverythingDiagnostics(ClientWith(0, 0, 0, 0), () => new[] { "Everything" });
        var result = diagnostics.Probe();

        Assert.Equal(ServerStatus.NotRunning, result.Status);
        Assert.True(result.InstallationLikelyDetected);
        Assert.Contains("not running", result.Message);
        Assert.DoesNotContain("voidtools.com", result.Message);
    }

    [Fact]
    public void Probe_DllNotFound_ReturnsDllMissing()
    {
        var diagnostics = new EverythingDiagnostics(
            ClientWith(throwOnProbe: new DllNotFoundException("Everything64.dll")),
            () => Array.Empty<string>());
        var result = diagnostics.Probe();

        Assert.Equal(ServerStatus.DllMissing, result.Status);
        Assert.Contains("packaging", result.Message);
    }

    [Fact]
    public void Probe_BadImageFormat_ReturnsArchitectureMismatch()
    {
        var diagnostics = new EverythingDiagnostics(
            ClientWith(throwOnProbe: new BadImageFormatException("mismatch")),
            () => Array.Empty<string>());
        var result = diagnostics.Probe();

        Assert.Equal(ServerStatus.ArchitectureMismatch, result.Status);
        Assert.Contains("architecture", result.Message);
    }

    /// <summary>Client stub that throws on the version probe (simulates load failures).</summary>
    private sealed class ThrowingClient : IEverythingClient
    {
        private readonly Exception _exception;

        public ThrowingClient(Exception exception) => _exception = exception;

        public EverythingVersionInfo GetVersionInfo() => throw _exception;

        public SearchResult Search(SearchRequest request, CancellationToken cancellationToken) =>
            throw new NotSupportedException("probe tests do not search");
    }
}
