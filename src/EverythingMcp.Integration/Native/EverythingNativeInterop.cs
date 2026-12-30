using System.Runtime.InteropServices;
using System.Text;

namespace EverythingMcp.Integration.Native;

/// <summary>
/// Production implementation of <see cref="IEverythingNative"/> delegating
/// to the raw P/Invoke signatures of the Everything SDK v2 wrapper.
///
/// String results are read with MANUAL marshaling: the SDK returns pointers
/// to length-prefixed UTF-16 strings owned by the SDK's result buffer. The
/// automatic LPWStr return conversion of P/Invoke crashes under .NET 10
/// (verified empirically against Everything 1.4.1.1032), so the raw pointer
/// is converted here with a length-bounded copy that does not depend on
/// NUL scanning.
/// </summary>
public sealed class EverythingNativeInterop : IEverythingNative
{
    private const int MaxStringLength = 1 << 20; // 1M chars sanity bound
    public void SetSearchW(string query) => EverythingNativeMethods.Everything_SetSearchW(query);

    public void SetMatchPath(bool enable) => EverythingNativeMethods.Everything_SetMatchPath(enable);

    public void SetMatchCase(bool enable) => EverythingNativeMethods.Everything_SetMatchCase(enable);

    public void SetMatchWholeWord(bool enable) => EverythingNativeMethods.Everything_SetMatchWholeWord(enable);

    public void SetRegex(bool enable) => EverythingNativeMethods.Everything_SetRegex(enable);

    public void SetMax(uint max) => EverythingNativeMethods.Everything_SetMax(max);

    public void SetOffset(uint offset) => EverythingNativeMethods.Everything_SetOffset(offset);

    public void SetSort(uint sort) => EverythingNativeMethods.Everything_SetSort(sort);

    public void SetRequestFlags(uint requestFlags) => EverythingNativeMethods.Everything_SetRequestFlags(requestFlags);

    public bool QueryWait() => EverythingNativeMethods.Everything_QueryW(true);

    public uint GetLastError() => EverythingNativeMethods.Everything_GetLastError();

    public void Reset() => EverythingNativeMethods.Everything_Reset();

    public uint GetNumResults() => EverythingNativeMethods.Everything_GetNumResults();

    public uint GetTotResults() => EverythingNativeMethods.Everything_GetTotResults();

    public uint GetNumFileResults() => EverythingNativeMethods.Everything_GetNumFileResults();

    public uint GetTotFileResults() => EverythingNativeMethods.Everything_GetTotFileResults();

    public uint GetNumFolderResults() => EverythingNativeMethods.Everything_GetNumFolderResults();

    public uint GetTotFolderResults() => EverythingNativeMethods.Everything_GetTotFolderResults();

    public bool IsFileResult(uint index) => EverythingNativeMethods.Everything_IsFileResult(index);

    public bool IsFolderResult(uint index) => EverythingNativeMethods.Everything_IsFolderResult(index);

    public bool IsVolumeResult(uint index) => EverythingNativeMethods.Everything_IsVolumeResult(index);

    public string? GetResultFileName(uint index) =>
        ReadLengthPrefixedString(EverythingNativeMethods.Everything_GetResultFileNameW(index));

    public string? GetResultPath(uint index) =>
        ReadLengthPrefixedString(EverythingNativeMethods.Everything_GetResultPathW(index));

    public uint GetResultFullPathName(uint index, StringBuilder buffer, uint capacity) =>
        EverythingNativeMethods.Everything_GetResultFullPathNameW(index, buffer, capacity);

    public string? GetResultExtension(uint index) =>
        ReadLengthPrefixedString(EverythingNativeMethods.Everything_GetResultExtensionW(index));

    public bool TryGetResultSize(uint index, out long size) => EverythingNativeMethods.Everything_GetResultSize(index, out size);

    public bool TryGetResultDateCreated(uint index, out long fileTime) => EverythingNativeMethods.Everything_GetResultDateCreated(index, out fileTime);

    public bool TryGetResultDateModified(uint index, out long fileTime) => EverythingNativeMethods.Everything_GetResultDateModified(index, out fileTime);

    public bool TryGetResultDateAccessed(uint index, out long fileTime) => EverythingNativeMethods.Everything_GetResultDateAccessed(index, out fileTime);

    public uint GetResultAttributes(uint index) => EverythingNativeMethods.Everything_GetResultAttributes(index);

    public uint GetResultRunCount(uint index) => EverythingNativeMethods.Everything_GetResultRunCount(index);

    public uint GetMajorVersion() => EverythingNativeMethods.Everything_GetMajorVersion();

    public uint GetMinorVersion() => EverythingNativeMethods.Everything_GetMinorVersion();

    public uint GetRevision() => EverythingNativeMethods.Everything_GetRevision();

    public uint GetBuildNumber() => EverythingNativeMethods.Everything_GetBuildNumber();

    public bool IsDatabaseLoaded() => EverythingNativeMethods.Everything_IsDBLoaded();

    public uint GetTargetMachine() => EverythingNativeMethods.Everything_GetTargetMachine();

    /// <summary>
    /// Converts a raw SDK pointer to a length-prefixed UTF-16 string. The
    /// 4-byte character count sits immediately before the characters; the
    /// copy is length-bounded (no NUL scanning) and sanity-capped.
    /// </summary>
    private static string? ReadLengthPrefixedString(IntPtr ptr)
    {
        if (ptr == IntPtr.Zero)
        {
            return null;
        }

        int length = Marshal.ReadInt32(ptr - sizeof(int));
        if (length <= 0 || length > MaxStringLength)
        {
            return null;
        }

        return Marshal.PtrToStringUni(ptr, length);
    }
}
