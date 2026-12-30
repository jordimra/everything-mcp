using System.Text;
using EverythingMcp.Integration.Native;

namespace EverythingMcp.Tests;

/// <summary>
/// In-memory fake of the Everything native surface. Records every call
/// (name, thread id, argument, sequence id) and returns configurable values,
/// enabling unit tests of sequencing and serialization without a real
/// Everything installation.
///
/// The sequence id increments on every <see cref="Reset"/> call, which the
/// production client issues at the start of each serialized SDK sequence.
/// </summary>
public sealed class RecordingNativeFake : IEverythingNative
{
    private readonly object _gate = new();
    private readonly List<RecordedCall> _calls = new();
    private int _sequence;

    public bool QuerySucceeds { get; set; } = true;
    public uint LastErrorCode { get; set; }
    public TimeSpan QueryDelay { get; set; } = TimeSpan.Zero;

    public uint ResultCount { get; set; } = 1;
    public uint TotalResults { get; set; } = 1;
    public uint TotalFileResults { get; set; } = 1;
    public uint TotalFolderResults { get; set; }
    public string ResultName { get; set; } = "test.txt";
    public string ResultPath { get; set; } = @"C:\Tests";
    public string ResultFullPath { get; set; } = @"C:\Tests\test.txt";
    public string ResultExtension { get; set; } = ".txt";
    public long ResultSize { get; set; } = 1234;
    public long ResultFileTime { get; set; } = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).ToFileTimeUtc();
    public uint ResultAttributes { get; set; } = 32; // FILE_ATTRIBUTE_ARCHIVE
    public uint ResultRunCount { get; set; } = 7;

    public uint MajorVersion { get; set; } = 1;
    public uint MinorVersion { get; set; } = 4;
    public uint Revision { get; set; } = 1;
    public uint Build { get; set; } = 1032;
    public bool DatabaseLoaded { get; set; } = true;
    public uint TargetMachine { get; set; } = 2;

    public IReadOnlyList<RecordedCall> Calls
    {
        get
        {
            lock (_gate)
            {
                return _calls.ToList();
            }
        }
    }

    private void Record(string call, string? arg = null)
    {
        lock (_gate)
        {
            _calls.Add(new RecordedCall(call, Environment.CurrentManagedThreadId, arg, _sequence));
        }
    }

    // --- Search state ---

    public void SetSearchW(string query) => Record(nameof(SetSearchW), query);

    public void SetMatchPath(bool enable) => Record(nameof(SetMatchPath), enable.ToString());

    public void SetMatchCase(bool enable) => Record(nameof(SetMatchCase), enable.ToString());

    public void SetMatchWholeWord(bool enable) => Record(nameof(SetMatchWholeWord), enable.ToString());

    public void SetRegex(bool enable) => Record(nameof(SetRegex), enable.ToString());

    public void SetMax(uint max) => Record(nameof(SetMax), max.ToString());

    public void SetOffset(uint offset) => Record(nameof(SetOffset), offset.ToString());

    // --- Sorting and request flags ---

    public void SetSort(uint sort) => Record(nameof(SetSort), sort.ToString());

    public void SetRequestFlags(uint requestFlags) => Record(nameof(SetRequestFlags), requestFlags.ToString());

    // --- Query and state ---

    public bool QueryWait()
    {
        Record(nameof(QueryWait));
        if (QueryDelay > TimeSpan.Zero)
        {
            Thread.Sleep(QueryDelay);
        }

        return QuerySucceeds;
    }

    public uint GetLastError()
    {
        Record(nameof(GetLastError));
        return LastErrorCode;
    }

    public void Reset()
    {
        lock (_gate)
        {
            _sequence++;
        }

        Record(nameof(Reset));
    }

    // --- Result counts ---

    public uint GetNumResults() { Record(nameof(GetNumResults)); return ResultCount; }
    public uint GetTotResults() { Record(nameof(GetTotResults)); return TotalResults; }
    public uint GetNumFileResults() { Record(nameof(GetNumFileResults)); return ResultCount; }
    public uint GetTotFileResults() { Record(nameof(GetTotFileResults)); return TotalFileResults; }
    public uint GetNumFolderResults() { Record(nameof(GetNumFolderResults)); return 0; }
    public uint GetTotFolderResults() { Record(nameof(GetTotFolderResults)); return TotalFolderResults; }

    // --- Result types ---

    public bool IsFileResult(uint index) { Record(nameof(IsFileResult), index.ToString()); return index < ResultCount; }
    public bool IsFolderResult(uint index) { Record(nameof(IsFolderResult), index.ToString()); return false; }
    public bool IsVolumeResult(uint index) { Record(nameof(IsVolumeResult), index.ToString()); return false; }

    // --- Result fields ---

    public string? GetResultFileName(uint index) { Record(nameof(GetResultFileName), index.ToString()); return ResultName; }

    public string? GetResultPath(uint index) { Record(nameof(GetResultPath), index.ToString()); return ResultPath; }

    public uint GetResultFullPathName(uint index, StringBuilder buffer, uint capacity)
    {
        Record(nameof(GetResultFullPathName), index.ToString());
        int required = ResultFullPath.Length + 1;
        if (required > (int)capacity)
        {
            return (uint)required;
        }

        buffer.Append(ResultFullPath);
        return (uint)ResultFullPath.Length;
    }

    public string? GetResultExtension(uint index) { Record(nameof(GetResultExtension), index.ToString()); return ResultExtension; }

    public bool TryGetResultSize(uint index, out long size) { Record(nameof(TryGetResultSize), index.ToString()); size = ResultSize; return true; }

    public bool TryGetResultDateCreated(uint index, out long fileTime) { Record(nameof(TryGetResultDateCreated), index.ToString()); fileTime = ResultFileTime; return true; }

    public bool TryGetResultDateModified(uint index, out long fileTime) { Record(nameof(TryGetResultDateModified), index.ToString()); fileTime = ResultFileTime; return true; }

    public bool TryGetResultDateAccessed(uint index, out long fileTime) { Record(nameof(TryGetResultDateAccessed), index.ToString()); fileTime = ResultFileTime; return true; }

    public uint GetResultAttributes(uint index) { Record(nameof(GetResultAttributes), index.ToString()); return ResultAttributes; }

    public uint GetResultRunCount(uint index) { Record(nameof(GetResultRunCount), index.ToString()); return ResultRunCount; }

    // --- Application information ---

    public uint GetMajorVersion() { Record(nameof(GetMajorVersion)); return MajorVersion; }
    public uint GetMinorVersion() { Record(nameof(GetMinorVersion)); return MinorVersion; }
    public uint GetRevision() { Record(nameof(GetRevision)); return Revision; }
    public uint GetBuildNumber() { Record(nameof(GetBuildNumber)); return Build; }
    public bool IsDatabaseLoaded() { Record(nameof(IsDatabaseLoaded)); return DatabaseLoaded; }
    public uint GetTargetMachine() { Record(nameof(GetTargetMachine)); return TargetMachine; }
}

/// <summary>One recorded native call.</summary>
public sealed record RecordedCall(string Call, int ThreadId, string? Arg, int Sequence);
