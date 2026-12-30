namespace EverythingMcp.Integration.Models;

/// <summary>
/// Outcome classes of the dependency probe (spec: server-runtime).
/// </summary>
public enum ServerStatus
{
    /// <summary>Everything is reachable and its version passes the gate.</summary>
    Ok,

    /// <summary>The SDK wrapper DLL is not available next to the executable (packaging problem).</summary>
    DllMissing,

    /// <summary>The SDK DLL does not match the process architecture.</summary>
    ArchitectureMismatch,

    /// <summary>Everything is not running (no IPC reply).</summary>
    NotRunning,

    /// <summary>Everything is older than the minimum supported version (1.4.1).</summary>
    VersionTooOld,

    /// <summary>Everything 1.5+ is not supported/verified with SDK v2 (informational rejection).</summary>
    VersionUnsupported,

    /// <summary>The version probe failed without a clean IPC error; never assumed compatible.</summary>
    VersionUnknown,
}

/// <summary>
/// Result of the dependency probe: status, version data (when readable),
/// best-effort installation signal and an actionable message for the agent.
/// </summary>
public sealed record ServerProbeResult(
    ServerStatus Status,
    EverythingVersionInfo Version,
    bool InstallationLikelyDetected,
    string Message);
