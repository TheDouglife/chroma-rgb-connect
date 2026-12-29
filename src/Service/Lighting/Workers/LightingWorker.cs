// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.SDK.OpenRGB;
using ChromaConnect.SDK.Synapse;
using ChromaConnect.SDK.Synapse.Enums;
using ChromaConnect.Service.Data;
using ChromaConnect.Service.Data.Extensions;
using ChromaConnect.Service.Lighting.Services;
using System.Drawing;
using System.Threading.Channels;

namespace ChromaConnect.Service.Lighting.Workers;

/// <summary>
/// The lighting worker.
/// </summary>
public partial class LightingWorker : IHostedService
{
    private const int ChannelCapacity = 8;
    private const long UnchangedFrameIntervalMilliseconds = 2000;

    private readonly ILogger<LightingWorker> _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly EventDispatcher _eventDispatcher;
    private readonly IOpenRGBService _openRGBService;
    private readonly ISynapseService _synapseService;
    private readonly ColorFeed _colorFeed;
    private readonly Lock _devicesLock = new();
    private readonly Channel<Color[]> _colorUpdates = Channel.CreateBounded<Color[]>(new BoundedChannelOptions(ChannelCapacity)
    {
        SingleReader = true,
        SingleWriter = false,
        FullMode = BoundedChannelFullMode.DropOldest
    });

    private CancellationTokenSource? _processingTokenSource;
    private Task? _processingTask;
    private bool _isRunning;
    private IReadOnlyList<ChromaConnect.SDK.OpenRGB.Structs.OpenRGBDevice> _devices = [];

    [LoggerMessage(0, LogLevel.Information, "Connected to Synapse...", EventName = "SynapseConnected")]
    private static partial void LogSynapseConnected(ILogger logger);

    [LoggerMessage(1, LogLevel.Information, "Disconnected from Synapse...", EventName = "SynapseDisconnected")]
    private static partial void LogSynapseDisconnected(ILogger logger);

    [LoggerMessage(2, LogLevel.Error, "Applying received color update failed.", EventName = "LightingColorUpdateFailed")]
    private static partial void LogLightingColorUpdateFailed(ILogger logger, Exception ex);

    [LoggerMessage(3, LogLevel.Warning, "Skipped color update because the worker queue is closed.", EventName = "LightingColorUpdateSkipped")]
    private static partial void LogLightingColorUpdateSkipped(ILogger logger);

    /// <summary>
    /// Creates a <see cref="LightingWorker"/> instance.
    /// </summary>
    /// <param name="logger">The <see cref="ILogger{TCategoryName}"/>.</param>
    /// <param name="serviceProvider">The <see cref="IServiceProvider"/>.</param>
    /// <param name="eventDispatcher">The <see cref="EventDispatcher"/>.</param>
    /// <param name="openRGBService">The <see cref="IOpenRGBService"/>.</param>
    /// <param name="synapseService">The <see cref="ISynapseService"/>.</param>
    /// <param name="colorFeed">The <see cref="ColorFeed"/>.</param>
    public LightingWorker(ILogger<LightingWorker> logger, IServiceProvider serviceProvider, EventDispatcher eventDispatcher, IOpenRGBService openRGBService, ISynapseService synapseService, ColorFeed colorFeed)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
        _eventDispatcher = eventDispatcher;
        _openRGBService = openRGBService;
        _synapseService = synapseService;
        _colorFeed = colorFeed;

        _openRGBService.DeviceListUpdated += DeviceListUpdated;
        _synapseService.StatusChanged += OnStatusChanged;
        _synapseService.ColorsReceived += OnColorsReceived;
    }

    /// <inheritdoc/>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _processingTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _processingTask = Task.Run(() => ProcessColorUpdatesAsync(_processingTokenSource.Token), _processingTokenSource.Token);
        _isRunning = true;

        await WriteConfiguration();
    }

    /// <inheritdoc/>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _isRunning = false;

        _openRGBService.DeviceListUpdated -= DeviceListUpdated;
        _synapseService.StatusChanged -= OnStatusChanged;
        _synapseService.ColorsReceived -= OnColorsReceived;

        _colorUpdates.Writer.TryComplete();

        _processingTokenSource?.Cancel();

        if (_processingTask != null)
        {
            try
            {
                await _processingTask;
            }
            catch (OperationCanceledException)
            {
            }
        }

        _processingTokenSource?.Dispose();
        _processingTokenSource = null;
    }

    private void DeviceListUpdated(object? sender, IReadOnlyList<ChromaConnect.SDK.OpenRGB.Structs.OpenRGBDevice> e)
    {
        lock (_devicesLock)
        {
            _devices = e;
        }

        _eventDispatcher.RaiseDevicesUpdated();
    }

    private async Task WriteConfiguration()
    {
        await using var scope = _serviceProvider.CreateAsyncScope();

        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var config = await context.GenerateConfig();

        _openRGBService.UpdateConfiguration(config);
    }

    private void OnStatusChanged(object? sender, SynapseStatus e)
    {
        if (e == SynapseStatus.Live)
        {
            LogSynapseConnected(_logger);
        }
        else if (e == SynapseStatus.NotLive)
        {
            LogSynapseDisconnected(_logger);
        }
    }

    private void OnColorsReceived(object? sender, Color[] e)
    {
        if (!_isRunning)
        {
            return;
        }

        var colors = (Color[])e.Clone();

        _colorFeed.Publish(colors);

        if (!_colorUpdates.Writer.TryWrite(colors))
        {
            LogLightingColorUpdateSkipped(_logger);
        }
    }

    private async Task ProcessColorUpdatesAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<ChromaConnect.SDK.OpenRGB.Structs.OpenRGBDevice>? previousDevices = null;
        Color[] previousColors = [];
        var previousAppliedAt = 0L;

        await foreach (var colors in _colorUpdates.Reader.ReadAllAsync(cancellationToken))
        {
            try
            {
                var latestColors = colors;

                while (_colorUpdates.Reader.TryRead(out var newerColors))
                {
                    latestColors = newerColors;
                }

                IReadOnlyList<ChromaConnect.SDK.OpenRGB.Structs.OpenRGBDevice> devices;

                lock (_devicesLock)
                {
                    devices = _devices;
                }

                // Synapse repeats static effects many times a second. Writing those again only costs CPU and USB or SMBus
                // time, so skip them, but still refresh now and then for devices that reset themselves.
                if (ReferenceEquals(devices, previousDevices) &&
                    latestColors.AsSpan().SequenceEqual(previousColors) &&
                    Environment.TickCount64 - previousAppliedAt < UnchangedFrameIntervalMilliseconds)
                {
                    continue;
                }

                await ApplyColorsAsync(devices, latestColors, cancellationToken);

                previousDevices = devices;
                previousColors = latestColors;
                previousAppliedAt = Environment.TickCount64;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                LogLightingColorUpdateFailed(_logger, ex);
            }
        }
    }

    private async Task ApplyColorsAsync(IReadOnlyList<ChromaConnect.SDK.OpenRGB.Structs.OpenRGBDevice> devices, Color[] colors, CancellationToken cancellationToken)
    {
        foreach (var device in devices)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var buffer = device.CreateColorBuffer();

            if (buffer.Length == 0)
            {
                continue;
            }

            for (var i = 0; i < buffer.Length; i++)
            {
                buffer[i] = colors.Length > 0 ? colors[i % colors.Length] : Color.Black;
            }

            try
            {
                await _openRGBService.UpdateLedsAsync(device, buffer, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // One failing device must not stop the others from updating.
                LogLightingColorUpdateFailed(_logger, ex);
            }
        }
    }
}
