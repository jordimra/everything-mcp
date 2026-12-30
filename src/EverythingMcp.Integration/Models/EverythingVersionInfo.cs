namespace EverythingMcp.Integration.Models;

/// <summary>
/// Raw Everything application information obtained through the SDK IPC.
/// Version format: major.minor.revision.build (SDK IPC header).
/// When Everything is not running, the IPC version commands yield zeros:
/// <see cref="IsProbeReadable"/> distinguishes "unreadable" from a real 0.x version.
/// </summary>
public sealed record EverythingVersionInfo(
    uint Major,
    uint Minor,
    uint Revision,
    uint Build,
    bool IsDatabaseLoaded,
    uint TargetMachine)
{
    /// <summary>Default instance for probes that read no version data.</summary>
    public static EverythingVersionInfo Unreadable { get; } = new(0, 0, 0, 0, false, 0);

    /// <summary>True when the version probe returned readable data.</summary>
    public bool IsProbeReadable => Major != 0 || Minor != 0 || Revision != 0 || Build != 0;

    /// <summary>Human-readable version string (e.g. "1.4.1.1032").</summary>
    public string Display => IsProbeReadable ? $"{Major}.{Minor}.{Revision}.{Build}" : "unknown";
}
