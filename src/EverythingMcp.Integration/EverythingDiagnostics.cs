using System.Diagnostics;
using EverythingMcp.Integration.Models;

namespace EverythingMcp.Integration;

/// <summary>
/// Dependency probe for the Everything integration (spec: server-runtime).
///
/// Detection order and rules (approved decisions):
/// 1. SDK DLL availability (P/Invoke load errors map to DllMissing /
///    ArchitectureMismatch).
/// 2. IPC availability: the version probe goes through the SDK window-message
///    IPC; an unreadable reply means "not running" (never "unknown but fine").
/// 3. Version gate: minimum 1.4.1; anything >= 1.5 is an informational
///    rejection (SDK v2 does not cover the official 1.5 named-pipes SDK).
/// 4. Installation detection is best-effort (process-name enumeration, no
///    fixed paths) and only refines the "not running" message; the IPC signal
///    always prevails.
///
/// The probe is stateless and retryable by design; caching (if needed) belongs
/// to the server layer.
/// </summary>
public sealed class EverythingDiagnostics
{
    /// <summary>Minimum supported version: Everything 1.4.1 (SDK v2 annotations).</summary>
    public const uint MinimumMajor = 1;
    public const uint MinimumMinor = 4;
    public const uint MinimumRevision = 1;

    /// <summary>Everything 1.5+ is not supported/verified with SDK v2.</summary>
    public const uint UnsupportedMinor = 5;

    private static readonly string[] KnownProcessPrefixes = { "Everything" };

    private readonly IEverythingClient _client;
    private readonly Func<IReadOnlyList<string>> _processNames;

    public EverythingDiagnostics()
        : this(new EverythingClient(), DefaultProcessNames)
    {
    }

    internal EverythingDiagnostics(IEverythingClient client, Func<IReadOnlyList<string>>? processNames = null)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _processNames = processNames ?? DefaultProcessNames;
    }

    /// <summary>Runs the full probe and returns an actionable result.</summary>
    public ServerProbeResult Probe()
    {
        EverythingVersionInfo info;
        try
        {
            info = _client.GetVersionInfo();
        }
        catch (DllNotFoundException)
        {
            return new ServerProbeResult(
                ServerStatus.DllMissing,
                EverythingVersionInfo.Unreadable,
                InstallationLikelyDetected: false,
                Message: "Everything SDK wrapper DLL (Everything64.dll) was not found next to the server executable. " +
                         "This is a packaging problem of the server itself: restore Everything64.dll beside the exe (see README).");
        }
        catch (BadImageFormatException)
        {
            return new ServerProbeResult(
                ServerStatus.ArchitectureMismatch,
                EverythingVersionInfo.Unreadable,
                InstallationLikelyDetected: false,
                Message: "The Everything SDK DLL does not match the process architecture " +
                         "(an x64 server must load Everything64.dll). Check the deployment architecture.");
        }

        if (!info.IsProbeReadable)
        {
            bool installationLikely = IsInstallationLikely();
            string message = "Everything is not running: the SDK IPC probe got no reply from the Everything window. " +
                             "Start Everything and retry.";
            if (!installationLikely)
            {
                message += " No Everything process was detected; if Everything is not installed, " +
                           "get it from https://www.voidtools.com/.";
            }

            return new ServerProbeResult(ServerStatus.NotRunning, info, installationLikely, message);
        }

        // Version gate (Everything 1.5+ is an informational rejection, not an error to retry).
        if (IsUnsupportedVersion(info))
        {
            return new ServerProbeResult(
                ServerStatus.VersionUnsupported,
                info,
                InstallationLikelyDetected: true,
                Message: $"Everything {info.Display} (1.5 or newer) is not supported/verified with Everything SDK v2 " +
                         "(the official 1.5 SDK uses named pipes with a different API). Use Everything 1.4.1.x.");
        }

        if (IsBelowMinimum(info))
        {
            return new ServerProbeResult(
                ServerStatus.VersionTooOld,
                info,
                InstallationLikelyDetected: true,
                Message: $"Everything {info.Display} is older than the minimum supported version " +
                         $"({MinimumMajor}.{MinimumMinor}.{MinimumRevision}). Update Everything to 1.4.1 or newer.");
        }

        return new ServerProbeResult(
            ServerStatus.Ok,
            info,
            InstallationLikelyDetected: true,
            Message: $"Everything {info.Display} is reachable (database loaded: {info.IsDatabaseLoaded}).");
    }

    private static bool IsUnsupportedVersion(EverythingVersionInfo info) =>
        info.Major > MinimumMajor || (info.Major == MinimumMajor && info.Minor >= UnsupportedMinor);

    private static bool IsBelowMinimum(EverythingVersionInfo info) =>
        info.Major < MinimumMajor ||
        (info.Major == MinimumMajor &&
         (info.Minor < MinimumMinor ||
          (info.Minor == MinimumMinor && info.Revision < MinimumRevision)));

    private bool IsInstallationLikely()
    {
        try
        {
            return _processNames().Any(name =>
                KnownProcessPrefixes.Any(prefix =>
                    name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)));
        }
        catch
        {
            // Best-effort signal: never fail the probe because of process enumeration.
            return false;
        }
    }

    private static IReadOnlyList<string> DefaultProcessNames()
    {
        try
        {
            return Process.GetProcesses().Select(p => p.ProcessName).ToList();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }
}
