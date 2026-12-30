// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Common.Protos.Status;
using ChromaConnect.SDK.OpenRGB;
using ChromaConnect.SDK.OpenRGB.Enums;
using ChromaConnect.SDK.Synapse;
using ChromaConnect.SDK.Synapse.Enums;
using Grpc.Core;

namespace ChromaConnect.Service.Lighting.Services;

/// <summary>
/// Reports what the lighting service is doing, so the app never has to guess.
/// </summary>
public class StatusService : StatusGrpc.StatusGrpcBase
{
    private static readonly TimeSpan s_frameInterval = TimeSpan.FromMilliseconds(80);

    private readonly IOpenRGBService _openRGBService;
    private readonly ISynapseService _synapseService;
    private readonly ColorFeed _colorFeed;
    private readonly IHardwareBrandFinder _brandFinder;

    /// <summary>
    /// Creates a <see cref="StatusService"/> instance.
    /// </summary>
    /// <param name="openRGBService">The <see cref="IOpenRGBService"/>.</param>
    /// <param name="synapseService">The <see cref="ISynapseService"/>.</param>
    /// <param name="colorFeed">The <see cref="ColorFeed"/>.</param>
    /// <param name="brandFinder">The <see cref="IHardwareBrandFinder"/>.</param>
    public StatusService(IOpenRGBService openRGBService, ISynapseService synapseService, ColorFeed colorFeed, IHardwareBrandFinder brandFinder)
    {
        _openRGBService = openRGBService;
        _synapseService = synapseService;
        _colorFeed = colorFeed;
        _brandFinder = brandFinder;
    }

    /// <summary>
    /// Gets the current status.
    /// </summary>
    /// <param name="request">The <see cref="StatusRequest"/>.</param>
    /// <param name="context">The <see cref="ServerCallContext"/>.</param>
    /// <returns>A <see cref="StatusResponse"/>.</returns>
    public override async Task<StatusResponse> GetStatus(StatusRequest request, ServerCallContext context)
    {
        // Devices are only listed once detection has finished, so report the engine as starting until then.
        var ready = _openRGBService.State == OpenRGBEngineState.Running && _openRGBService.Started;
        var devices = ready ? await _openRGBService.GetDeviceListAsync(context.CancellationToken) : [];

        return new()
        {
            Engine = _openRGBService.State switch
            {
                OpenRGBEngineState.Starting => EngineState.Starting,
                OpenRGBEngineState.Running => ready ? EngineState.Running : EngineState.Starting,
                OpenRGBEngineState.Missing => EngineState.Missing,
                OpenRGBEngineState.Failed => EngineState.Failed,
                _ => EngineState.Failed
            },
            EngineMessage = _openRGBService.LastError ?? string.Empty,
            Synapse = !_synapseService.Installed
                ? SynapseState.NotInstalled
                : _synapseService.CurrentStatus == SynapseStatus.Live ? SynapseState.Connected : SynapseState.Waiting,
            DeviceCount = devices.Count
        };
    }

    /// <summary>
    /// Gets the brands that were recognized in this PC.
    /// </summary>
    /// <param name="request">The <see cref="StatusRequest"/>.</param>
    /// <param name="context">The <see cref="ServerCallContext"/>.</param>
    /// <returns>A <see cref="BrandsFoundResponse"/>.</returns>
    public override Task<BrandsFoundResponse> GetBrandsFound(StatusRequest request, ServerCallContext context)
    {
        var response = new BrandsFoundResponse();

        response.Names.AddRange(_brandFinder.Find().Select(brand => brand.Name));

        return Task.FromResult(response);
    }

    /// <summary>
    /// Streams the colors that Synapse is sending. Frames are only written when they change.
    /// </summary>
    /// <param name="request">The <see cref="StatusRequest"/>.</param>
    /// <param name="responseStream">The <see cref="IServerStreamWriter{T}"/>.</param>
    /// <param name="context">The <see cref="ServerCallContext"/>.</param>
    /// <returns>A <see cref="Task"/>.</returns>
    public override async Task StreamColors(StatusRequest request, IServerStreamWriter<ColorFrame> responseStream, ServerCallContext context)
    {
        using var timer = new PeriodicTimer(s_frameInterval);
        System.Drawing.Color[] previous = [];

        try
        {
            do
            {
                var latest = _colorFeed.Latest;

                if (ReferenceEquals(latest, previous) || latest.AsSpan().SequenceEqual(previous))
                {
                    continue;
                }

                previous = latest;

                var frame = new ColorFrame();
                frame.Colors.AddRange(latest.Select(color => (uint)(color.ToArgb() & 0xFFFFFF)));

                await responseStream.WriteAsync(frame, context.CancellationToken);
            }
            while (await timer.WaitForNextTickAsync(context.CancellationToken));
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            // The client disconnected.
        }
    }
}
