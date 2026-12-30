namespace EverythingMcp.Server;

/// <summary>
/// Minimal diagnostics logger. stdout is reserved exclusively for the MCP
/// protocol (spec: server-runtime), so every log line goes to stderr.
/// No external logging library is used on purpose (dependency discipline).
/// </summary>
public static class ServerLog
{
    public static void Info(string component, string message) =>
        Console.Error.WriteLine($"[{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}] [{component}] INFO: {message}");

    public static void Error(string component, string message) =>
        Console.Error.WriteLine($"[{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}] [{component}] ERROR: {message}");
}
