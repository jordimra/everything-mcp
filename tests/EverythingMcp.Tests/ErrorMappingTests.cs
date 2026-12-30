using EverythingMcp.Integration.Errors;

namespace EverythingMcp.Tests;

/// <summary>
/// Unit tests of the SDK error-code mapping (task 3.3). Meanings come from
/// the comments of the EVERYTHING_ERROR_* constants in sdk/include/Everything.h.
/// </summary>
public class ErrorMappingTests
{
    [Theory]
    [InlineData(0u, EverythingErrorCode.Ok)]
    [InlineData(1u, EverythingErrorCode.Memory)]
    [InlineData(2u, EverythingErrorCode.Ipc)]
    [InlineData(3u, EverythingErrorCode.RegisterClassEx)]
    [InlineData(4u, EverythingErrorCode.CreateWindow)]
    [InlineData(5u, EverythingErrorCode.CreateThread)]
    [InlineData(6u, EverythingErrorCode.InvalidIndex)]
    [InlineData(7u, EverythingErrorCode.InvalidCall)]
    [InlineData(8u, EverythingErrorCode.InvalidRequest)]
    [InlineData(9u, EverythingErrorCode.InvalidParameter)]
    public void FromLastError_MapsKnownCodes(uint code, EverythingErrorCode expected)
    {
        var ex = EverythingException.FromLastError(code);
        Assert.Equal(expected, ex.ErrorCode);
        Assert.False(string.IsNullOrWhiteSpace(ex.Message));
    }

    [Fact]
    public void FromLastError_IpcMessageIsActionable()
    {
        var ex = EverythingException.FromLastError(2);
        Assert.Contains("not running", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void FromLastError_UnknownCodeIncludesRawValue()
    {
        var ex = EverythingException.FromLastError(42);
        Assert.Contains("42", ex.Message);
    }
}
