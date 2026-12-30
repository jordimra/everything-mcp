using EverythingMcp.Integration.Mapping;
using EverythingMcp.Integration.Models;

namespace EverythingMcp.Tests;

/// <summary>
/// Unit tests of the pure mapping helpers (task 3.3): SDK sort constants,
/// request flags, attribute names and FILETIME conversion. Constants are
/// the ones verified against sdk/include/Everything.h.
/// </summary>
public class MappingTests
{
    [Theory]
    [InlineData(SortField.Name, SortDirection.Ascending, 1u)]
    [InlineData(SortField.Name, SortDirection.Descending, 2u)]
    [InlineData(SortField.Path, SortDirection.Ascending, 3u)]
    [InlineData(SortField.Path, SortDirection.Descending, 4u)]
    [InlineData(SortField.Size, SortDirection.Ascending, 5u)]
    [InlineData(SortField.Size, SortDirection.Descending, 6u)]
    [InlineData(SortField.Extension, SortDirection.Ascending, 7u)]
    [InlineData(SortField.Extension, SortDirection.Descending, 8u)]
    [InlineData(SortField.Created, SortDirection.Ascending, 11u)]
    [InlineData(SortField.Created, SortDirection.Descending, 12u)]
    [InlineData(SortField.Modified, SortDirection.Ascending, 13u)]
    [InlineData(SortField.Modified, SortDirection.Descending, 14u)]
    [InlineData(SortField.Accessed, SortDirection.Ascending, 23u)]
    [InlineData(SortField.Accessed, SortDirection.Descending, 24u)]
    public void SortMapper_MapsVerifiedSdkConstants(SortField field, SortDirection direction, uint expected)
    {
        Assert.Equal(expected, SortMapper.ToNative(field, direction));
    }

    [Fact]
    public void RequestFlagMapper_AlwaysRequestsBaseFields()
    {
        // FILE_NAME (1) | PATH (2) | FULL_PATH_AND_FILE_NAME (4)
        Assert.Equal(7u, RequestFlagMapper.Compute(Array.Empty<MetadataField>()));
    }

    [Fact]
    public void RequestFlagMapper_AddsOnlyRequestedFields()
    {
        uint flags = RequestFlagMapper.Compute(new[] { MetadataField.Extension, MetadataField.RunCount });
        Assert.Equal(7u | 8u | 1024u, flags);
    }

    [Fact]
    public void RequestFlagMapper_AllFields()
    {
        uint flags = RequestFlagMapper.Compute(
            new[]
            {
                MetadataField.Extension, MetadataField.Size, MetadataField.Created,
                MetadataField.Modified, MetadataField.Accessed, MetadataField.Attributes,
                MetadataField.RunCount,
            });

        Assert.Equal(7u | 8u | 16u | 32u | 64u | 128u | 256u | 1024u, flags);
    }

    [Fact]
    public void AttributeMapper_MapsKnownFlags()
    {
        Assert.Empty(AttributeMapper.ToNames(0));
        Assert.Equal(new[] { "read-only", "hidden" }, AttributeMapper.ToNames(1u | 2u));
        Assert.Equal(new[] { "directory" }, AttributeMapper.ToNames(16u));
        Assert.Equal(new[] { "archive" }, AttributeMapper.ToNames(32u));
    }

    [Fact]
    public void DateMapper_ConvertsValidFileTime()
    {
        DateTime expected = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        DateTime? actual = DateMapper.ToUtcDateTime(expected.ToFileTimeUtc());

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    [InlineData(long.MaxValue)]
    public void DateMapper_ReturnsNullForUnavailableOrOutOfRange(long fileTime)
    {
        Assert.Null(DateMapper.ToUtcDateTime(fileTime));
    }
}
