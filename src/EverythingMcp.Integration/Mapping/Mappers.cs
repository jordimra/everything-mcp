using System.IO;
using EverythingMcp.Integration.Models;

namespace EverythingMcp.Integration.Mapping;

/// <summary>
/// Maps <see cref="SortField"/>/<see cref="SortDirection"/> to the SDK
/// EVERYTHING_SORT_* constants (values verified against sdk/include/Everything.h).
/// </summary>
public static class SortMapper
{
    public static uint ToNative(SortField field, SortDirection direction) => (field, direction) switch
    {
        (SortField.Name, SortDirection.Ascending) => 1,   // EVERYTHING_SORT_NAME_ASCENDING
        (SortField.Name, SortDirection.Descending) => 2,  // EVERYTHING_SORT_NAME_DESCENDING
        (SortField.Path, SortDirection.Ascending) => 3,   // EVERYTHING_SORT_PATH_ASCENDING
        (SortField.Path, SortDirection.Descending) => 4,  // EVERYTHING_SORT_PATH_DESCENDING
        (SortField.Size, SortDirection.Ascending) => 5,   // EVERYTHING_SORT_SIZE_ASCENDING
        (SortField.Size, SortDirection.Descending) => 6,  // EVERYTHING_SORT_SIZE_DESCENDING
        (SortField.Extension, SortDirection.Ascending) => 7,  // EVERYTHING_SORT_EXTENSION_ASCENDING
        (SortField.Extension, SortDirection.Descending) => 8, // EVERYTHING_SORT_EXTENSION_DESCENDING
        (SortField.Created, SortDirection.Ascending) => 11,  // EVERYTHING_SORT_DATE_CREATED_ASCENDING
        (SortField.Created, SortDirection.Descending) => 12, // EVERYTHING_SORT_DATE_CREATED_DESCENDING
        (SortField.Modified, SortDirection.Ascending) => 13, // EVERYTHING_SORT_DATE_MODIFIED_ASCENDING
        (SortField.Modified, SortDirection.Descending) => 14, // EVERYTHING_SORT_DATE_MODIFIED_DESCENDING
        (SortField.Accessed, SortDirection.Ascending) => 23, // EVERYTHING_SORT_DATE_ACCESSED_ASCENDING
        (SortField.Accessed, SortDirection.Descending) => 24, // EVERYTHING_SORT_DATE_ACCESSED_DESCENDING
        _ => throw new ArgumentOutOfRangeException(nameof(field), $"Unsupported sort field: {field}"),
    };
}

/// <summary>
/// Maps the requested metadata fields to SDK EVERYTHING_REQUEST_* flags
/// (values verified against sdk/include/Everything.h).
/// </summary>
public static class RequestFlagMapper
{
    public const uint FileName = 0x00000001;
    public const uint Path = 0x00000002;
    public const uint FullPathAndFileName = 0x00000004;
    public const uint Extension = 0x00000008;
    public const uint Size = 0x00000010;
    public const uint DateCreated = 0x00000020;
    public const uint DateModified = 0x00000040;
    public const uint DateAccessed = 0x00000080;
    public const uint Attributes = 0x00000100;
    public const uint FileListFileName = 0x00000200;
    public const uint RunCount = 0x00000400;

    /// <summary>
    /// Base fields (name, path, full path) are always requested so the base
    /// item fields are always provided; optional fields follow the request.
    /// </summary>
    public static uint Compute(IReadOnlyCollection<MetadataField> fields)
    {
        uint flags = FileName | Path | FullPathAndFileName;

        foreach (MetadataField field in fields)
        {
            flags |= field switch
            {
                MetadataField.Extension => Extension,
                MetadataField.Size => Size,
                MetadataField.Created => DateCreated,
                MetadataField.Modified => DateModified,
                MetadataField.Accessed => DateAccessed,
                MetadataField.Attributes => Attributes,
                MetadataField.RunCount => RunCount,
                _ => throw new ArgumentOutOfRangeException(nameof(fields), $"Unsupported metadata field: {field}"),
            };
        }

        return flags;
    }
}

/// <summary>Converts Win32 file attributes (FILE_ATTRIBUTE_*) to readable names.</summary>
public static class AttributeMapper
{
    public static IReadOnlyList<string> ToNames(uint attributes)
    {
        var flags = (FileAttributes)attributes;
        var names = new List<string>();

        if (flags.HasFlag(FileAttributes.ReadOnly)) names.Add("read-only");
        if (flags.HasFlag(FileAttributes.Hidden)) names.Add("hidden");
        if (flags.HasFlag(FileAttributes.System)) names.Add("system");
        if (flags.HasFlag(FileAttributes.Directory)) names.Add("directory");
        if (flags.HasFlag(FileAttributes.Archive)) names.Add("archive");
        if (flags.HasFlag(FileAttributes.Temporary)) names.Add("temporary");
        if (flags.HasFlag(FileAttributes.Compressed)) names.Add("compressed");
        if (flags.HasFlag(FileAttributes.Offline)) names.Add("offline");
        if (flags.HasFlag(FileAttributes.NotContentIndexed)) names.Add("not-content-indexed");
        if (flags.HasFlag(FileAttributes.Encrypted)) names.Add("encrypted");
        if (flags.HasFlag(FileAttributes.IntegrityStream)) names.Add("integrity-stream");
        if (flags.HasFlag(FileAttributes.ReparsePoint)) names.Add("reparse-point");
        if (flags.HasFlag(FileAttributes.SparseFile)) names.Add("sparse-file");

        return names;
    }
}

/// <summary>Converts SDK FILETIME values (100-ns ticks since 1601, UTC) to DateTime.</summary>
public static class DateMapper
{
    /// <summary>
    /// Returns null when Everything does not provide the date (zero) or the
    /// value is out of the representable range (sentinel values).
    /// </summary>
    public static DateTime? ToUtcDateTime(long fileTime)
    {
        if (fileTime <= 0)
        {
            return null;
        }

        try
        {
            return DateTime.FromFileTimeUtc(fileTime);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
