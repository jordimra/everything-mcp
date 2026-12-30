using System.Text;
using EverythingMcp.Integration.Errors;
using EverythingMcp.Integration.Mapping;
using EverythingMcp.Integration.Models;
using EverythingMcp.Integration.Native;

namespace EverythingMcp.Integration;

/// <summary>
/// Production <see cref="IEverythingClient"/> over the Everything SDK v2 wrapper.
///
/// The SDK keeps global state per process (verified in sdk/src/Everything.c:
/// a single CRITICAL_SECTION guards memory, but the Set* -> Query -> read
/// sequence is NOT atomic). Therefore one lock serializes every full SDK
/// sequence inside this client, and all managed data (strings, sizes, dates)
/// is copied while the lock is held.
///
/// Cancellation is cooperative: the token is checked before touching SDK
/// state; a query already in flight cannot be aborted mid-IPC (documented
/// limitation; caller-side timeouts bound the waiting side).
/// </summary>
public sealed class EverythingClient : IEverythingClient
{
    private const int FullPathBufferInitialCapacity = 512;
    private const int FullPathBufferMaxRetries = 4;

    private readonly IEverythingNative _native;
    private readonly object _sync = new();

    public EverythingClient()
        : this(new EverythingNativeInterop())
    {
    }

    internal EverythingClient(IEverythingNative native)
    {
        _native = native ?? throw new ArgumentNullException(nameof(native));
    }

    /// <inheritdoc />
    public EverythingVersionInfo GetVersionInfo()
    {
        lock (_sync)
        {
            return new EverythingVersionInfo(
                Major: _native.GetMajorVersion(),
                Minor: _native.GetMinorVersion(),
                Revision: _native.GetRevision(),
                Build: _native.GetBuildNumber(),
                IsDatabaseLoaded: _native.IsDatabaseLoaded(),
                TargetMachine: _native.GetTargetMachine());
        }
    }

    /// <inheritdoc />
    public SearchResult Search(SearchRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_sync)
        {
            // Cooperative cancellation: do not start a new SDK sequence once cancelled.
            cancellationToken.ThrowIfCancellationRequested();

            // Guard against state left dirty by a previously abandoned operation.
            _native.Reset();

            _native.SetSearchW(request.Query);
            _native.SetMatchPath(request.MatchPath);
            _native.SetMatchCase(request.MatchCase);
            _native.SetMatchWholeWord(request.MatchWholeWord);
            _native.SetRegex(request.Regex);
            _native.SetSort(SortMapper.ToNative(request.Sort, request.Direction));
            _native.SetRequestFlags(RequestFlagMapper.Compute(request.Fields));
            _native.SetMax(request.MaxResults);
            _native.SetOffset(request.Offset);

            if (!_native.QueryWait())
            {
                throw EverythingException.FromLastError(_native.GetLastError());
            }

            IReadOnlyList<SearchItem> items = ReadItems(request);

            // v2 protocol totals: only GetTotResults (query-wide item count)
            // and GetNumResults are valid under v2; the file/folder count
            // getters are v1-only (verified in the SDK source), so the type
            // breakdown is computed from the per-item types of this page.
            uint totalMatches = _native.GetTotResults();
            bool hasMore = (ulong)request.Offset + (ulong)items.Count < totalMatches;

            var breakdown = new ResultPageBreakdown(
                Files: (uint)items.Count(i => i.Type == ResultType.File),
                Folders: (uint)items.Count(i => i.Type == ResultType.Folder),
                Volumes: (uint)items.Count(i => i.Type == ResultType.Volume),
                Unknown: (uint)items.Count(i => i.Type == ResultType.Unknown));

            return new SearchResult(items, totalMatches, hasMore, breakdown);
        }
    }

    private IReadOnlyList<SearchItem> ReadItems(SearchRequest request)
    {
        uint count = _native.GetNumResults();
        var items = new List<SearchItem>((int)count);

        for (uint index = 0; index < count; index++)
        {
            ResultType type =
                _native.IsFileResult(index) ? ResultType.File :
                _native.IsFolderResult(index) ? ResultType.Folder :
                _native.IsVolumeResult(index) ? ResultType.Volume :
                ResultType.Unknown;

            var item = new SearchItem
            {
                Name = _native.GetResultFileName(index) ?? string.Empty,
                Path = _native.GetResultPath(index) ?? string.Empty,
                FullPath = ReadFullPath(index),
                Type = type,
            };

            if (request.Fields.Contains(MetadataField.Extension))
            {
                string? extension = _native.GetResultExtension(index);
                item.Extension = string.IsNullOrEmpty(extension) ? null : extension;
            }

            // The SDK reports negative sizes as Everything's "no size" sentinel
            // (folders/volumes): map it to unavailable (spec: result-metadata).
            // A real zero size is preserved.
            if (request.Fields.Contains(MetadataField.Size) &&
                _native.TryGetResultSize(index, out long size) &&
                size >= 0)
            {
                item.Size = size;
            }

            if (request.Fields.Contains(MetadataField.Created) &&
                _native.TryGetResultDateCreated(index, out long created))
            {
                item.DateCreated = DateMapper.ToUtcDateTime(created);
            }

            if (request.Fields.Contains(MetadataField.Modified) &&
                _native.TryGetResultDateModified(index, out long modified))
            {
                item.DateModified = DateMapper.ToUtcDateTime(modified);
            }

            if (request.Fields.Contains(MetadataField.Accessed) &&
                _native.TryGetResultDateAccessed(index, out long accessed))
            {
                item.DateAccessed = DateMapper.ToUtcDateTime(accessed);
            }

            if (request.Fields.Contains(MetadataField.Attributes))
            {
                item.Attributes = AttributeMapper.ToNames(_native.GetResultAttributes(index));
            }

            if (request.Fields.Contains(MetadataField.RunCount))
            {
                item.RunCount = _native.GetResultRunCount(index);
            }

            items.Add(item);
        }

        return items;
    }

    /// <summary>
    /// Reads the full path with the SDK two-pass buffer pattern: the native
    /// call returns the required buffer size when the buffer is too small.
    /// </summary>
    private string ReadFullPath(uint index)
    {
        int capacity = FullPathBufferInitialCapacity;

        for (int attempt = 0; attempt < FullPathBufferMaxRetries; attempt++)
        {
            var buffer = new StringBuilder(capacity);
            uint required = _native.GetResultFullPathName(index, buffer, (uint)buffer.Capacity);

            if (required <= (uint)buffer.Capacity)
            {
                return buffer.ToString();
            }

            capacity = (int)Math.Min(required, 1_048_576); // defensive upper bound
        }

        return string.Empty;
    }
}
