using System.Diagnostics;
using System.Text;
using System.Text.Json;
using EverythingMcp.Integration;
using EverythingMcp.Integration.Models;

namespace EverythingMcp.Tests;

/// <summary>
/// End-to-end stdio tests (task 8.1) launching the built server executable:
/// MCP handshake, tools/list, tools/call, stdout purity (every stdout line is
/// valid JSON-RPC) and clean shutdown on stdin close. Also covers V1
/// (task 7.3): two concurrent server processes querying the same Everything.
/// Skips vacuously when the server exe is not built in this configuration.
/// </summary>
[Collection("EverythingNative")]
public class ServerStdioTests
{
    private const string InitializeRequest =
        "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2025-11-25\",\"capabilities\":{},\"clientInfo\":{\"name\":\"stdio-test\",\"version\":\"1.0\"}}}";

    private const string InitializedNotification =
        "{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}";

    private static readonly string[] KnownErrorStatuses =
    {
        "not_running", "version_too_old", "version_unsupported", "dll_missing",
        "architecture_mismatch", "version_unknown", "operation_timeout", "query_error",
    };

    private static string? FindServerExe()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "EverythingMcp.slnx")))
        {
            dir = dir.Parent;
        }

        if (dir == null)
        {
            return null;
        }

        string exe = Path.Combine(
            dir.FullName, "src", "EverythingMcp.Server", "bin", "Debug", "net10.0", "win-x64",
            "EverythingMcp.Server.exe");

        return File.Exists(exe) ? exe : null;
    }

    private static bool EverythingReachable()
    {
        try
        {
            EverythingVersionInfo info = new EverythingClient().GetVersionInfo();
            return info.IsProbeReadable && info.Major >= 1;
        }
        catch (DllNotFoundException)
        {
            return false;
        }
        catch (BadImageFormatException)
        {
            return false;
        }
    }

    /// <summary>Parses a tools/call response and returns the tool payload JSON.</summary>
    private static JsonDocument ParseToolPayload(string callResponse)
    {
        using JsonDocument call = JsonDocument.Parse(callResponse);
        Assert.Equal(JsonValueKind.Object, call.RootElement.GetProperty("result").ValueKind);
        string text = call.RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;
        return JsonDocument.Parse(text); // throws if stdout purity / JSON contract broken
    }

    private static void AssertPayloadSane(JsonDocument payload)
    {
        JsonElement root = payload.RootElement;
        if (root.TryGetProperty("status", out JsonElement status))
        {
            Assert.Contains(status.GetString()!, KnownErrorStatuses);
        }
        else
        {
            Assert.True(root.TryGetProperty("totalMatches", out _));
            Assert.True(root.TryGetProperty("items", out _));
        }
    }

    [Fact]
    public void Server_Handshake_PurityAndCleanShutdown()
    {
        string? exe = FindServerExe();
        if (exe == null) return; // Server not built in this configuration: nothing to verify.

        using var server = ServerProcess.Start(exe);

        string initResponse = server.Exchange(InitializeRequest);
        using (JsonDocument doc = JsonDocument.Parse(initResponse)) // stdout purity: valid JSON-RPC
        {
            JsonElement result = doc.RootElement.GetProperty("result");
            Assert.True(result.TryGetProperty("protocolVersion", out _));
            Assert.True(result.TryGetProperty("serverInfo", out _));
        }

        server.Send(InitializedNotification);
        server.CloseStdin();

        Assert.True(server.Process.WaitForExit(5000), "El servidor no terminó limpiamente al cerrar stdin.");
    }

    [Fact]
    public void Server_ToolsList_And_SearchCall()
    {
        string? exe = FindServerExe();
        if (exe == null) return;

        bool reachable = EverythingReachable();

        using var server = ServerProcess.Start(exe);
        server.Exchange(InitializeRequest);
        server.Send(InitializedNotification);

        string toolsJson = server.Exchange("{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/list\"}");
        using (JsonDocument tools = JsonDocument.Parse(toolsJson))
        {
            List<string> names = tools.RootElement.GetProperty("result").GetProperty("tools")
                .EnumerateArray()
                .Select(t => t.GetProperty("name").GetString()!)
                .ToList();
            Assert.Contains("search", names);
            Assert.Contains("index_info", names);
        }

        string searchJson = server.Exchange(
            "{\"jsonrpc\":\"2.0\",\"id\":3,\"method\":\"tools/call\",\"params\":{\"name\":\"search\",\"arguments\":{\"query\":\"\",\"maxResults\":2}}}");

        using (JsonDocument payload = ParseToolPayload(searchJson))
        {
            AssertPayloadSane(payload);

            if (reachable)
            {
                // Everything is reachable: the payload must be a success result.
                Assert.False(payload.RootElement.TryGetProperty("status", out _));
                Assert.True(payload.RootElement.GetProperty("items").GetArrayLength() <= 2);
            }
        }

        string indexJson = server.Exchange(
            "{\"jsonrpc\":\"2.0\",\"id\":4,\"method\":\"tools/call\",\"params\":{\"name\":\"index_info\",\"arguments\":{}}}");

        using (JsonDocument indexPayload = ParseToolPayload(indexJson))
        {
            if (reachable)
            {
                Assert.True(indexPayload.RootElement.GetProperty("version").GetString()!.Length > 0);
                Assert.True(indexPayload.RootElement.TryGetProperty("databaseLoaded", out _));
            }
            else
            {
                Assert.True(indexPayload.RootElement.TryGetProperty("status", out _));
            }
        }

        server.CloseStdin();
        Assert.True(server.Process.WaitForExit(5000));
    }

    [Fact]
    public void Server_TwoConcurrentProcesses_BothServeConsistently()
    {
        string? exe = FindServerExe();
        if (exe == null) return;

        bool reachable = EverythingReachable();

        using var first = ServerProcess.Start(exe);
        using var second = ServerProcess.Start(exe);

        first.Exchange(InitializeRequest);
        second.Exchange(InitializeRequest);
        first.Send(InitializedNotification);
        second.Send(InitializedNotification);

        const string search =
            "{\"jsonrpc\":\"2.0\",\"id\":9,\"method\":\"tools/call\",\"params\":{\"name\":\"search\",\"arguments\":{\"query\":\"\",\"maxResults\":1}}}";

        // Send to both processes before reading: both query the same Everything concurrently.
        first.Send(search);
        second.Send(search);

        string firstResponse = first.Receive();
        string secondResponse = second.Receive();

        using (JsonDocument firstPayload = ParseToolPayload(firstResponse))
        {
            AssertPayloadSane(firstPayload);
        }

        using (JsonDocument secondPayload = ParseToolPayload(secondResponse))
        {
            AssertPayloadSane(secondPayload);
        }

        if (reachable)
        {
            // Both must succeed concurrently against the shared Everything instance.
            using JsonDocument f = ParseToolPayload(firstResponse);
            using JsonDocument s = ParseToolPayload(secondResponse);
            Assert.False(f.RootElement.TryGetProperty("status", out _));
            Assert.False(s.RootElement.TryGetProperty("status", out _));
        }

        first.CloseStdin();
        second.CloseStdin();
        Assert.True(first.Process.WaitForExit(5000));
        Assert.True(second.Process.WaitForExit(5000));
    }

    /// <summary>Server process wrapper with stdout/stderr handling and JSON-RPC exchange.</summary>
    private sealed class ServerProcess : IDisposable
    {
        private readonly object _gate = new();

        public Process Process { get; }

        private readonly StringBuilder _stderr = new();

        private ServerProcess(Process process) => Process = process;

        public static ServerProcess Start(string exePath)
        {
            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            Process process = Process.Start(psi) ?? throw new InvalidOperationException("No se pudo iniciar el servidor.");

            var server = new ServerProcess(process);

            // Drain stderr continuously so the pipe never blocks the server.
            _ = Task.Run(async () =>
            {
                string? line;
                while ((line = await process.StandardError.ReadLineAsync().ConfigureAwait(false)) != null)
                {
                    lock (server._gate)
                    {
                        server._stderr.AppendLine(line);
                    }
                }
            });

            return server;
        }

        public void Send(string json)
        {
            Process.StandardInput.WriteLine(json);
            Process.StandardInput.Flush();
        }

        public string Receive(int timeoutMs = 15000)
        {
            Task<string?> read = Process.StandardOutput.ReadLineAsync();
            if (!read.Wait(timeoutMs))
            {
                throw new TimeoutException($"El servidor no respondió en {timeoutMs} ms.");
            }

            return read.Result ?? throw new InvalidOperationException("El servidor cerró stdout.");
        }

        public string Exchange(string json, int timeoutMs = 15000)
        {
            Send(json);
            return Receive(timeoutMs);
        }

        public void CloseStdin()
        {
            try
            {
                Process.StandardInput.Close();
            }
            catch (InvalidOperationException)
            {
                // Already closed.
            }
        }

        public string Stderr
        {
            get
            {
                lock (_gate)
                {
                    return _stderr.ToString();
                }
            }
        }

        public void Dispose()
        {
            try
            {
                if (!Process.HasExited)
                {
                    Process.Kill(entireProcessTree: true);
                }
            }
            catch (InvalidOperationException)
            {
                // Already exited.
            }

            Process.Dispose();
        }
    }
}
