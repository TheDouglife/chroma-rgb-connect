// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Common.Protos.Lighting;
using ChromaConnect.Common.Protos.Status;
using ChromaConnect.Service.Lighting.Services;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.Extensions.DependencyInjection;

namespace ChromaConnect.Service.Tests;

public sealed class LightingStatusIntegrationTests : IClassFixture<ServiceWebApplicationFactory>
{
    private readonly ServiceWebApplicationFactory _factory;

    public LightingStatusIntegrationTests(ServiceWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public void EngineIsCopiedNextToTheService()
    {
        // The 1.0.7 installer shipped without this file, which left the app on a blank window.
        var enginePath = Path.Combine(AppContext.BaseDirectory, "runtimes", "win-x64", "native", "ChromaConnect.OpenRGB.exe");

        Assert.True(File.Exists(enginePath), $"Expected the lighting engine at '{enginePath}'.");
    }

    [Fact]
    public async Task StatusAndDevicesRespondWithoutARunningEngine()
    {
        using var channel = CreateChannel();

        var status = await new StatusGrpc.StatusGrpcClient(channel).GetStatusAsync(new());
        var groups = await new LightingGrpc.LightingGrpcClient(channel).GetDeviceGroupsAsync(new());

        Assert.Equal(EngineState.Starting, status.Engine);
        Assert.Equal(SynapseState.NotInstalled, status.Synapse);
        Assert.Equal(0, status.DeviceCount);
        Assert.Empty(groups.Groups);
    }

    [Fact]
    public async Task ColorStreamSendsPublishedColors()
    {
        using var channel = CreateChannel();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        _factory.Services.GetRequiredService<ColorFeed>().Publish([System.Drawing.Color.FromArgb(0x12, 0x34, 0x56)]);

        using var call = new StatusGrpc.StatusGrpcClient(channel).StreamColors(new(), cancellationToken: timeout.Token);

        Assert.True(await call.ResponseStream.MoveNext(timeout.Token));
        Assert.Equal([0x123456u], call.ResponseStream.Current.Colors);
    }

    [Fact]
    public async Task EventStreamKeepsWorkingAfterAClientDisconnects()
    {
        using var channel = CreateChannel();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        var client = new LightingGrpc.LightingGrpcClient(channel);
        var dispatcher = _factory.Services.GetRequiredService<EventDispatcher>();

        using (var disconnected = client.StreamEvents(new(), cancellationToken: timeout.Token))
        {
            await ReadOneEvent(disconnected, dispatcher, timeout.Token);
        }

        using var call = client.StreamEvents(new(), cancellationToken: timeout.Token);

        Assert.Equal(EventType.DevicesUpdated, await ReadOneEvent(call, dispatcher, timeout.Token));
    }

    private static async Task<EventType> ReadOneEvent(AsyncServerStreamingCall<Event> call, EventDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var next = call.ResponseStream.MoveNext(cancellationToken);

        while (!next.IsCompleted)
        {
            // The server subscribes a moment after the call starts, so repeat the event until it arrives.
            dispatcher.RaiseDevicesUpdated();
            await Task.WhenAny(next, Task.Delay(50, cancellationToken));
        }

        Assert.True(await next);

        return call.ResponseStream.Current.Type;
    }

    private GrpcChannel CreateChannel()
    {
        var httpClient = _factory.CreateDefaultClient();

        return GrpcChannel.ForAddress(httpClient.BaseAddress!, new GrpcChannelOptions { HttpClient = httpClient });
    }
}
