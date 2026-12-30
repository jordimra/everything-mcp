using System.Text;

namespace EverythingMcp.Integration.Native;

/// <summary>
/// Testable seam over the native Everything SDK v2 wrapper.
///
/// The production implementation (<see cref="EverythingNativeInterop"/>)
/// delegates to the raw P/Invoke signatures; unit tests substitute a fake
/// to verify sequencing and serialization without a real Everything
/// installation. Only the Unicode (W) surface used by the server is
/// represented here.
/// </summary>
public interface IEverythingNative
{
    // Search state
    void SetSearchW(string query);
    void SetMatchPath(bool enable);
    void SetMatchCase(bool enable);
    void SetMatchWholeWord(bool enable);
    void SetRegex(bool enable);
    void SetMax(uint max);
    void SetOffset(uint offset);

    // Sorting and request flags (Everything 1.4.1)
    void SetSort(uint sort);
    void SetRequestFlags(uint requestFlags);

    // Query and state
    bool QueryWait();
    uint GetLastError();
    void Reset();

    // Result counts
    uint GetNumResults();
    uint GetTotResults();
    uint GetNumFileResults();
    uint GetTotFileResults();
    uint GetNumFolderResults();
    uint GetTotFolderResults();

    // Result types
    bool IsFileResult(uint index);
    bool IsFolderResult(uint index);
    bool IsVolumeResult(uint index);

    // Result fields
    string? GetResultFileName(uint index);
    string? GetResultPath(uint index);
    uint GetResultFullPathName(uint index, StringBuilder buffer, uint capacity);
    string? GetResultExtension(uint index);
    bool TryGetResultSize(uint index, out long size);
    bool TryGetResultDateCreated(uint index, out long fileTime);
    bool TryGetResultDateModified(uint index, out long fileTime);
    bool TryGetResultDateAccessed(uint index, out long fileTime);
    uint GetResultAttributes(uint index);
    uint GetResultRunCount(uint index);

    // Application information
    uint GetMajorVersion();
    uint GetMinorVersion();
    uint GetRevision();
    uint GetBuildNumber();
    bool IsDatabaseLoaded();
    uint GetTargetMachine();
}
