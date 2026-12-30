// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Common.Protos.Effects;
using ChromaConnect.Common.Protos.Lighting;
using ChromaConnect.Common.Protos.Settings;
using ChromaConnect.Common.Protos.Status;
using ChromaConnect.Mcp;
using ChromaConnect.Service.Lighting.Services;
using ChromaConnect.Service.Lighting.Workers;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol;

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
    public async Task LightStreamSendsPublishedLights()
    {
        using var channel = CreateChannel();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        var lights = new DeviceLights { Index = 3, Name = "Fans" };
        lights.Colors.Add(0x123456u);

        var frame = new LightsFrame();
        frame.Devices.Add(lights);

        _factory.Services.GetRequiredService<LightFeed>().Publish(frame);

        using var call = new EffectsGrpc.EffectsGrpcClient(channel).StreamLights(new(), cancellationToken: timeout.Token);

        Assert.True(await call.ResponseStream.MoveNext(timeout.Token));
        Assert.Equal(frame, call.ResponseStream.Current);
    }

    [Fact]
    public async Task ChangedEffectIsBroughtIntoRangeAndRemembered()
    {
        using var channel = CreateChannel();

        var client = new EffectsGrpc.EffectsGrpcClient(channel);
        var expected = new Effect { Kind = EffectKind.Gradient, Color = 0xFF8800, SecondColor = 0x0088FF, Speed = 100, Brightness = 1 };

        Assert.Equal(expected, await client.SetEffectAsync(new() { Kind = EffectKind.Gradient, Color = 0xFF8800, SecondColor = 0x0088FF, Speed = 900, Brightness = 0 }));
        Assert.Equal(expected, await client.GetEffectAsync(new()));

        using var restarted = new EffectStore(_factory.Services.GetRequiredService<IServiceScopeFactory>());
        await restarted.LoadAsync(CancellationToken.None);

        Assert.Equal(expected, restarted.Current);
    }

    [Fact]
    public async Task AssistantsCanOnlyChangeTheEffectWhenAllowed()
    {
        using var channel = CreateChannel();

        var settings = new SettingsGrpc.SettingsGrpcClient(channel);
        var tools = new LightingTools(new(channel), settings, new(channel));

        var refused = await Assert.ThrowsAsync<McpException>(() => tools.SetEffect(LightingTools.EffectName.Fire));
        Assert.Contains("turned off", refused.Message);

        await Assert.ThrowsAsync<McpException>(() => tools.CheckSetup(CancellationToken.None));

        await settings.SetBoolAsync(new() { Module = "Ai", Name = "Allowed", Value = true });

        // The engine does not run in this test, and that is what the check must report.
        Assert.Contains(await tools.CheckSetup(CancellationToken.None), finding => finding.Title == "Still looking for your devices");

        var expected = new LightingTools.EffectDescription(LightingTools.EffectName.Gradient, "#00AAFF", "#FF5500", 20, 60);

        Assert.Equal(expected, await tools.SetEffect(LightingTools.EffectName.Gradient, "#00aaff", 20, 60, "#ff5500"));
        Assert.Equal(expected with { Brightness = 30 }, await tools.SetEffect(LightingTools.EffectName.Gradient, brightness: 30));
        Assert.Equal(expected with { Brightness = 30 }, await tools.GetEffect(CancellationToken.None));

        await Assert.ThrowsAsync<McpException>(() => tools.SetEffect(LightingTools.EffectName.Static, "blue"));
    }

    [Fact]
    public void AssistantsCanChooseEveryEffect()
    {
        Assert.Equal(
            Enum.GetNames<EffectKind>().Select(name => name == nameof(EffectKind.Synapse) ? nameof(LightingTools.EffectName.RazerSynapse) : name).Order(),
            Enum.GetNames<LightingTools.EffectName>().Order());
    }

    [Fact]
    public async Task MusicListenerSurvivesAPcWithoutSound()
    {
        // Build machines have no speakers, which must not stop the service.
        using var store = new EffectStore(_factory.Services.GetRequiredService<IServiceScopeFactory>());
        using var listener = new MusicListener(NullLogger<MusicListener>.Instance, store, new MusicAnalyzer());

        await store.SetAsync(new() { Kind = EffectKind.Music }, CancellationToken.None);
        await listener.StartAsync(CancellationToken.None);
        await Task.Delay(500);
        await store.SetAsync(new() { Kind = EffectKind.Fire }, CancellationToken.None);
        await Task.Delay(200);

        Assert.False(listener.ExecuteTask!.IsCompleted);

        await listener.StopAsync(CancellationToken.None);

        Assert.True(listener.ExecuteTask.IsCompletedSuccessfully);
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
