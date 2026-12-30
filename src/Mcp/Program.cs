// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Common.Extensions;
using ChromaConnect.Common.Protos.Effects;
using ChromaConnect.Common.Protos.Settings;
using ChromaConnect.Common.Protos.Status;
using ChromaConnect.Mcp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

// An AI assistant starts this program and talks to it over standard input and output, so nothing else may write there.
// The empty builder has no console logging, and does not read settings from the folder that the assistant runs in.
var builder = Host.CreateEmptyApplicationBuilder(new() { Args = args });

builder.Services.AddChromaConnectGrpcClient<EffectsGrpc.EffectsGrpcClient>();
builder.Services.AddChromaConnectGrpcClient<SettingsGrpc.SettingsGrpcClient>();
builder.Services.AddChromaConnectGrpcClient<StatusGrpc.StatusGrpcClient>();

builder.Services.AddMcpServer(options =>
{
    options.ServerInfo = new() { Name = "chroma-rgb-connect", Version = typeof(LightingTools).Assembly.GetName().Version?.ToString(3) ?? "0.0.0" };
    options.ServerInstructions = "Controls the RGB lighting in this PC. One effect runs on all devices at the same time. Use check_setup when a light does not work.";
})
    .WithStdioServerTransport()
    .WithTools<LightingTools>();

await builder.Build().RunAsync();
