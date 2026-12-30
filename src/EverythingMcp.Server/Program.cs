using EverythingMcp.Integration;
using EverythingMcp.Server;
using EverythingMcp.Server.Tools;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var builder = Host.CreateApplicationBuilder(args);

// stdout is reserved for the MCP protocol: remove the default console logger
// (diagnostics go to stderr via ServerLog; verified in spike V-P1 that the
// default logger pollutes stdout otherwise).
builder.Logging.ClearProviders();

builder.Services.AddSingleton<IEverythingClient>(_ => new EverythingClient());
builder.Services.AddSingleton<EverythingDiagnostics>();
builder.Services.AddSingleton<SearchStatsTracker>();

builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithTools<EverythingSearchTool>()
    .WithTools<EverythingIndexInfoTool>();

var host = builder.Build();
await host.RunAsync();
