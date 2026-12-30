namespace EverythingMcp.Integration.Errors;

/// <summary>
/// Everything SDK error codes, as documented in sdk/include/Everything.h
/// (EVERYTHING_ERROR_* constants, verified against the vendored header).
/// </summary>
public enum EverythingErrorCode : uint
{
    Ok = 0,
    Memory = 1,
    Ipc = 2,
    RegisterClassEx = 3,
    CreateWindow = 4,
    CreateThread = 5,
    InvalidIndex = 6,
    InvalidCall = 7,
    InvalidRequest = 8,
    InvalidParameter = 9,
}

/// <summary>
/// Typed exception carrying the SDK error code and a description derived
/// from the official header comments. Server-phase diagnostics add the
/// actionable guidance on top (start Everything, check packaging, etc.).
/// </summary>
public sealed class EverythingException : Exception
{
    public EverythingErrorCode ErrorCode { get; }

    public EverythingException(EverythingErrorCode errorCode, string message)
        : base(message)
    {
        ErrorCode = errorCode;
    }

    /// <summary>Creates the exception from a raw SDK error code.</summary>
    public static EverythingException FromLastError(uint code)
    {
        var parsed = (EverythingErrorCode)code;
        return new EverythingException(parsed, Describe(parsed, code));
    }

    private static string Describe(EverythingErrorCode code, uint raw) => code switch
    {
        EverythingErrorCode.Ok => "Everything SDK reported success (unexpected failure path).",
        EverythingErrorCode.Memory => "Everything SDK ran out of memory.",
        EverythingErrorCode.Ipc => "Everything search client is not running (IPC unavailable).",
        EverythingErrorCode.RegisterClassEx => "Unable to register the SDK listening window class.",
        EverythingErrorCode.CreateWindow => "Unable to create the SDK listening window.",
        EverythingErrorCode.CreateThread => "Unable to create the SDK listening thread.",
        EverythingErrorCode.InvalidIndex => "Invalid result index.",
        EverythingErrorCode.InvalidCall => "Invalid SDK call.",
        EverythingErrorCode.InvalidRequest => "Invalid request data for the SDK.",
        EverythingErrorCode.InvalidParameter => "Bad parameter passed to the SDK.",
        _ => $"Unknown Everything SDK error code {raw}.",
    };
}
