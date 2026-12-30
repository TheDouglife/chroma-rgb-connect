// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Common.Lighting;
using ChromaConnect.Common.Protos.Effects;
using ChromaConnect.SDK.OpenRGB;
using ChromaConnect.SDK.OpenRGB.Structs;
using ChromaConnect.SDK.Synapse;
using ChromaConnect.SDK.Synapse.Enums;
using ChromaConnect.Service.Data;
using ChromaConnect.Service.Data.Extensions;
using ChromaConnect.Service.Lighting.Services;
using System.Diagnostics;
using System.Drawing;

namespace ChromaConnect.Service.Lighting.Workers;

/// <summary>
/// The lighting worker.
/// </summary>
public partial class LightingWorker : IHostedService, IDisposable
{
    private const long UnchangedFrameIntervalMilliseconds = 2000;
    private static readonly TimeSpan s_animationInterval = TimeSpan.FromMilliseconds(40);

    private readonly ILogger<LightingWorker> _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly EventDispatcher _eventDispatcher;
    private readonly IOpenRGBService _openRGBService;
    private readonly ISynapseService _synapseService;
    private readonly EffectStore _effectStore;
    private readonly LightFeed _lightFeed;
    private readonly HeaderSizes _headerSizes;
    private readonly MusicAnalyzer _music;
    private readonly Lock _devicesLock = new();
    private readonly SemaphoreSlim _changed = new(0);
    private volatile Color[] _synapseColors = [];

    private CancellationTokenSource? _processingTokenSource;
    private Task? _processingTask;
    private bool _isRunning;
    private IReadOnlyList<OpenRGBDevice> _devices = [];

    [LoggerMessage(0, LogLevel.Information, "Connected to Synapse...", EventName = "SynapseConnected")]
    private static partial void LogSynapseConnected(ILogger logger);

    [LoggerMessage(1, LogLevel.Information, "Disconnected from Synapse...", EventName = "SynapseDisconnected")]
    private static partial void LogSynapseDisconnected(ILogger logger);

    [LoggerMessage(2, LogLevel.Error, "Applying received color update failed.", EventName = "LightingColorUpdateFailed")]
    private static partial void LogLightingColorUpdateFailed(ILogger logger, Exception ex);

    /// <summary>
    /// Creates a <see cref="LightingWorker"/> instance.
    /// </summary>
    /// <param name="logger">The <see cref="ILogger{TCategoryName}"/>.</param>
    /// <param name="serviceProvider">The <see cref="IServiceProvider"/>.</param>
    /// <param name="eventDispatcher">The <see cref="EventDispatcher"/>.</param>
    /// <param name="openRGBService">The <see cref="IOpenRGBService"/>.</param>
    /// <param name="synapseService">The <see cref="ISynapseService"/>.</param>
    /// <param name="effectStore">The <see cref="EffectStore"/>.</param>
    /// <param name="lightFeed">The <see cref="LightFeed"/>.</param>
    /// <param name="headerSizes">The <see cref="HeaderSizes"/>.</param>
    /// <param name="music">The <see cref="MusicAnalyzer"/>.</param>
    public LightingWorker(ILogger<LightingWorker> logger, IServiceProvider serviceProvider, EventDispatcher eventDispatcher, IOpenRGBService openRGBService, ISynapseService synapseService, EffectStore effectStore, LightFeed lightFeed, HeaderSizes headerSizes, MusicAnalyzer music)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
        _eventDispatcher = eventDispatcher;
        _openRGBService = openRGBService;
        _synapseService = synapseService;
        _effectStore = effectStore;
        _lightFeed = lightFeed;
        _headerSizes = headerSizes;
        _music = music;

        _openRGBService.DeviceListUpdated += DeviceListUpdated;
        _synapseService.StatusChanged += OnStatusChanged;
        _synapseService.ColorsReceived += OnColorsReceived;
        _effectStore.Changed += SignalChange;
    }

    /// <inheritdoc/>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await _effectStore.LoadAsync(cancellationToken);

        _processingTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _processingTask = Task.Run(() => RunEffectsAsync(_processingTokenSource.Token), _processingTokenSource.Token);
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
        _effectStore.Changed -= SignalChange;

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

    /// <inheritdoc/>
    public void Dispose()
    {
        _processingTokenSource?.Dispose();
        _changed.Dispose();

        GC.SuppressFinalize(this);
    }

    private void DeviceListUpdated(object? sender, IReadOnlyList<OpenRGBDevice> e)
    {
        lock (_devicesLock)
        {
            _devices = e;
        }

        SignalChange();

        _eventDispatcher.RaiseDevicesUpdated();

        // It handles its own errors, and it raises this event again when it changes something.
        _ = _headerSizes.FillAsync(e);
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

        _synapseColors = (Color[])e.Clone();

        if (_effectStore.Current.Kind == EffectKind.Synapse)
        {
            SignalChange();
        }
    }

    private void SignalChange()
    {
        // One waiting signal is enough, because the loop always takes the latest state.
        if (_changed.CurrentCount == 0)
        {
            _changed.Release();
        }
    }

    private async Task RunEffectsAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<OpenRGBDevice> previousDevices = [];
        LightsFrame previousFrame = new();
        double[][] positions = [];
        var previousAppliedAt = 0L;
        var previousTick = Stopwatch.GetTimestamp();
        var time = 0.0;

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await _changed.WaitAsync(GetInterval(_effectStore.Current.Kind), cancellationToken);

                var effect = _effectStore.Current;
                IReadOnlyList<OpenRGBDevice> devices;

                lock (_devicesLock)
                {
                    devices = _devices;
                }

                var devicesChanged = !ReferenceEquals(devices, previousDevices);

                if (devicesChanged)
                {
                    positions = [.. devices.Select(GetPositions)];
                    previousDevices = devices;
                }

                // Adding up small steps keeps an effect from jumping when its speed changes.
                var elapsed = Stopwatch.GetElapsedTime(previousTick).TotalSeconds;
                previousTick = Stopwatch.GetTimestamp();
                time += elapsed * EffectRenderer.GetRate(effect);

                var synapseColors = _synapseColors;
                var waitingForSynapse = effect.Kind == EffectKind.Synapse && synapseColors.Length == 0;
                var music = effect.Kind == EffectKind.Music ? _music.GetLevels(elapsed) : [];
                var frame = Render(effect, time, devices, positions, synapseColors, music);

                // Synapse repeats static effects many times a second. Writing those again only costs CPU and USB or SMBus
                // time, so skip them, but still refresh now and then for devices that reset themselves.
                if (!devicesChanged && frame.Equals(previousFrame) && Environment.TickCount64 - previousAppliedAt < UnchangedFrameIntervalMilliseconds)
                {
                    continue;
                }

                _lightFeed.Publish(frame);
                previousFrame = frame;
                previousAppliedAt = Environment.TickCount64;

                // Until Synapse sends something, leave the devices as they are.
                if (!waitingForSynapse)
                {
                    await ApplyAsync(devices, frame, cancellationToken);
                }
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

    private static TimeSpan GetInterval(EffectKind kind)
    {
        if (EffectRenderer.IsAnimated(kind))
        {
            return s_animationInterval;
        }

        return kind == EffectKind.Synapse ? Timeout.InfiniteTimeSpan : TimeSpan.FromMilliseconds(UnchangedFrameIntervalMilliseconds);
    }

    private static double[] GetPositions(OpenRGBDevice device)
    {
        var positions = EffectRenderer.GetPositions([.. device.Zones.Select(zone => zone.LedCount)]);

        // The zones of some devices do not add up to their LEDs, and every LED needs a position.
        Array.Resize(ref positions, device.Leds.Length);

        return positions;
    }

    private static LightsFrame Render(Effect effect, double time, IReadOnlyList<OpenRGBDevice> devices, double[][] positions, Color[] synapseColors, double[] music)
    {
        var frame = new LightsFrame { Effect = effect };

        for (var i = 0; i < devices.Count; i++)
        {
            var lights = new DeviceLights { Index = devices[i].Index, Name = devices[i].Name };

            if (effect.Kind != EffectKind.Synapse)
            {
                lights.Colors.AddRange(EffectRenderer.Render(effect, time, positions[i], devices[i].Index, music));
            }
            else
            {
                for (var led = 0; led < positions[i].Length; led++)
                {
                    lights.Colors.Add(synapseColors.Length > 0 ? (uint)(synapseColors[led % synapseColors.Length].ToArgb() & 0xFFFFFF) : 0);
                }
            }

            frame.Devices.Add(lights);
        }

        return frame;
    }

    private async Task ApplyAsync(IReadOnlyList<OpenRGBDevice> devices, LightsFrame frame, CancellationToken cancellationToken)
    {
        for (var i = 0; i < devices.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var colors = frame.Devices[i].Colors;

            if (colors.Count == 0)
            {
                continue;
            }

            try
            {
                await _openRGBService.UpdateLedsAsync(devices[i], [.. colors.Select(color => Color.FromArgb(unchecked((int)(0xFF000000 | color))))], cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // One failing device must not stop the others from updating.
                LogLightingColorUpdateFailed(_logger, ex);
            }
        }
    }
}
