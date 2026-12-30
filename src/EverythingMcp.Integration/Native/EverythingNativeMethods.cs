using System.Runtime.InteropServices;
using System.Text;

namespace EverythingMcp.Integration.Native;

/// <summary>
/// Raw P/Invoke signatures for the official Everything SDK v2 wrapper
/// (Everything64.dll, __stdcall exports).
///
/// Only the approved read-only subset is declared. Administrative and
/// destructive functions (Everything_Exit, RebuildDB, SaveDB,
/// UpdateAllFolderIndexes, DeleteRunHistory, run-count setters, etc.)
/// are intentionally NOT declared, per project criteria.
///
/// Version annotations refer to sdk/include/Everything.h:
/// - unannotated: base SDK v2 API (Everything 1.4 baseline)
/// - 1.4.1: SetSort, SetRequestFlags, result metadata getters, IsDBLoaded,
///   GetTargetMachine, GetResultRunCount
/// - 1.4.1.859: IsFastSort / IsFileInfoIndexed (not declared; optional
///   diagnostics gated by build number in a later phase)
/// </summary>
internal static class EverythingNativeMethods
{
    private const string Library = "Everything64.dll";
    private const CallingConvention Call = CallingConvention.StdCall;

    // --- Search state (base API) ---

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true, CharSet = CharSet.Unicode)]
    public static extern void Everything_SetSearchW([MarshalAs(UnmanagedType.LPWStr)] string lpString);

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true, CharSet = CharSet.Ansi)]
    public static extern void Everything_SetSearchA([MarshalAs(UnmanagedType.LPStr)] string lpString);

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern void Everything_SetMatchPath([MarshalAs(UnmanagedType.Bool)] bool bEnable);

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern void Everything_SetMatchCase([MarshalAs(UnmanagedType.Bool)] bool bEnable);

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern void Everything_SetMatchWholeWord([MarshalAs(UnmanagedType.Bool)] bool bEnable);

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern void Everything_SetRegex([MarshalAs(UnmanagedType.Bool)] bool bEnable);

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern void Everything_SetMax(uint dwMax);

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern void Everything_SetOffset(uint dwOffset);

    // --- Sorting and request flags (Everything 1.4.1) ---

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern void Everything_SetSort(uint dwSort);

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern void Everything_SetRequestFlags(uint dwRequestFlags);

    // --- Query (base API) ---

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool Everything_QueryW([MarshalAs(UnmanagedType.Bool)] bool bWait);

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool Everything_QueryA([MarshalAs(UnmanagedType.Bool)] bool bWait);

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern uint Everything_GetLastError();

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern void Everything_Reset();

    // --- Result counts (base API) ---

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern uint Everything_GetNumResults();

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern uint Everything_GetTotResults();

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern uint Everything_GetNumFileResults();

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern uint Everything_GetTotFileResults();

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern uint Everything_GetNumFolderResults();

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern uint Everything_GetTotFolderResults();

    // --- Result types (base API) ---

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool Everything_IsFileResult(uint dwIndex);

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool Everything_IsFolderResult(uint dwIndex);

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool Everything_IsVolumeResult(uint dwIndex);

    // --- Result fields (base API for name/path/full path) ---

    // NOTE: the string getters return IntPtr for MANUAL marshaling. The
    // automatic LPWStr return conversion crashes under .NET 10 (verified
    // empirically against Everything 1.4.1.1032); EverythingNativeInterop
    // reads the length-prefixed string safely instead.
    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern IntPtr Everything_GetResultFileNameW(uint dwIndex);

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern IntPtr Everything_GetResultPathW(uint dwIndex);

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true, CharSet = CharSet.Unicode)]
    public static extern uint Everything_GetResultFullPathNameW(uint dwIndex, StringBuilder wbuf, uint wbufSizeInWChars);

    // --- Result metadata (Everything 1.4.1) ---

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern IntPtr Everything_GetResultExtensionW(uint dwIndex);

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool Everything_GetResultSize(uint dwIndex, out long lpSize);

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool Everything_GetResultDateCreated(uint dwIndex, out long lpDateCreated);

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool Everything_GetResultDateModified(uint dwIndex, out long lpDateModified);

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool Everything_GetResultDateAccessed(uint dwIndex, out long lpDateAccessed);

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern uint Everything_GetResultAttributes(uint dwIndex);

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern uint Everything_GetResultRunCount(uint dwIndex);

    // --- Application information ---

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern uint Everything_GetMajorVersion();

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern uint Everything_GetMinorVersion();

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern uint Everything_GetRevision();

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern uint Everything_GetBuildNumber();

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool Everything_IsDBLoaded();

    [DllImport(Library, CallingConvention = Call, ExactSpelling = true)]
    public static extern uint Everything_GetTargetMachine();
}
