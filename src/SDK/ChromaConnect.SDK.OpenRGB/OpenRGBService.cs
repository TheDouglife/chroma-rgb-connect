// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.SDK.OpenRGB.Enums;
using ChromaConnect.SDK.OpenRGB.Internal;
using ChromaConnect.SDK.OpenRGB.Structs;
using System.Drawing;
using System.Net.Sockets;
using System.Text.Json.Nodes;

namespace ChromaConnect.SDK.OpenRGB;

/// <inheritdoc/>
public class OpenRGBService : IOpenRGBService, IAsyncDisposable
{
    private static readonly TimeSpan s_connectTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan s_connectRetryDelay = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// How long an empty device list is taken to mean that detection is still running. The engine does not report when it is done.
    /// </summary>
    private static readonly TimeSpan s_scanTimeout = TimeSpan.FromSeconds(15);

    private readonly SemaphoreSlim _requestLock = new(1, 1);
    private readonly Lock _stateLock = new();
    private TaskCompletionSource _restartRequested = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile IReadOnlyList<OpenRGBDevice>? _cachedDevices;
    private NativeOpenRGBService _service;
    private readonly OpenRGBManager _manager;
    private bool _anyDetectorEnabled = true;
    private long _scanStartedAt;

    /// <inheritdoc/>
    public bool Started { get; internal set; }

    /// <inheritdoc/>
    public OpenRGBEngineState State { get; private set; } = OpenRGBEngineState.Starting;

    /// <inheritdoc/>
    public string? LastError { get; private set; }

    /// <inheritdoc/>
    public event EventHandler<bool>? StartedChanged;

    /// <inheritdoc/>
    public event EventHandler<IReadOnlyList<OpenRGBDevice>>? DeviceListUpdated;

    /// <summary>
    /// Creates a <see cref="OpenRGBService"/> instance.
    /// </summary>
    public OpenRGBService()
    {
        _manager = new();
        _service = new();

        _service.DeviceListUpdated += OnDeviceListUpdated;
    }

    /// <inheritdoc/>
    public void UpdateConfiguration(JsonNode config)
    {
        _anyDetectorEnabled = config["Detectors"]?["detectors"] is not JsonObject detectors || detectors.Any(detector => detector.Value?.GetValue<bool>() == true);
        _manager.UpdateConfigFile(config);
    }

    /// <inheritdoc/>
    public Task Restart(CancellationToken cancellationToken = default)
    {
        // Leave the running state right away so callers do not see the old engine as ready.
        SetState(OpenRGBEngineState.Starting, null);

        lock (_stateLock)
        {
            _restartRequested.TrySetResult();
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<OpenRGBDevice>> GetDeviceListAsync(CancellationToken cancellationToken = default)
    {
        if (_cachedDevices is { } cachedDevices)
        {
            return cachedDevices;
        }

        if (State != OpenRGBEngineState.Running)
        {
            return [];
        }

        // Replies are matched by packet type only, so two overlapping enumerations would steal each other's packets.
        await _requestLock.WaitAsync(cancellationToken);

        try
        {
            if (_cachedDevices is { } devices)
            {
                return devices;
            }

            var service = _service;
            var result = new List<OpenRGBDevice>();
            var controllerCountResult = await service.RequestControllerCountAsync(cancellationToken);

            for (uint i = 0; i < controllerCountResult.Count; i++)
            {
                var controllerDataResult = await service.RequestControllerDataAsync(i, cancellationToken);

                result.Add(controllerDataResult.Device);
            }

            _cachedDevices = result;

            return result;
        }
        finally
        {
            _requestLock.Release();
        }
    }

    /// <inheritdoc/>
    public async Task ResizeZoneAsync(int deviceIndex, int zoneIndex, int size, CancellationToken cancellationToken = default)
    {
        if (!Started)
        {
            return;
        }

        await _service.ResizeZoneAsync((uint)deviceIndex, (uint)zoneIndex, (uint)size, cancellationToken);

        _cachedDevices = null;

        _service.OnDeviceListUpdated(_service, new());
    }

    /// <inheritdoc/>
    public Task ResizeZoneAsync(OpenRGBDevice device, int zoneIndex, int size, CancellationToken cancellationToken = default)
    {
        if (!Started)
        {
            return Task.CompletedTask;
        }

        return ResizeZoneAsync(device.Index, zoneIndex, size, cancellationToken);
    }

    /// <inheritdoc/>
    public Task ResizeZoneAsync(OpenRGBDevice device, OpenRGBZone zone, int size, CancellationToken cancellationToken = default)
    {
        if (!Started)
        {
            return Task.CompletedTask;
        }

        return ResizeZoneAsync(device.Index, zone.Index, size, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task UpdateLedsAsync(int deviceIndex, Color[] colors, CancellationToken cancellationToken = default)
    {
        if (!Started)
        {
            return;
        }

        await _service.UpdateLedsAsync((uint)deviceIndex, colors, cancellationToken);
    }

    /// <inheritdoc/>
    public Task UpdateLedsAsync(OpenRGBDevice device, Color[] colors, CancellationToken cancellationToken = default)
    {
        if (!Started)
        {
            return Task.CompletedTask;
        }

        return UpdateLedsAsync(device.Index, colors, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task UpdateZoneLedsAsync(int deviceIndex, int zoneIndex, Color[] colors, CancellationToken cancellationToken = default)
    {
        if (!Started)
        {
            return;
        }

        await _service.UpdateZoneLedsAsync((uint)deviceIndex, (uint)zoneIndex, colors, cancellationToken);
    }

    /// <inheritdoc/>
    public Task UpdateZoneLedsAsync(OpenRGBDevice device, int zoneIndex, Color[] colors, CancellationToken cancellationToken = default)
    {
        if (!Started)
        {
            return Task.CompletedTask;
        }

        return UpdateZoneLedsAsync(device.Index, zoneIndex, colors, cancellationToken);
    }

    /// <inheritdoc/>
    public Task UpdateZoneLedsAsync(OpenRGBDevice device, OpenRGBZone zone, Color[] colors, CancellationToken cancellationToken = default)
    {
        if (!Started)
        {
            return Task.CompletedTask;
        }

        return UpdateZoneLedsAsync(device.Index, zone.Index, colors, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task UpdateSingleLedAsync(int deviceIndex, int ledIndex, Color color, CancellationToken cancellationToken = default)
    {
        if (!Started)
        {
            return;
        }

        await _service.UpdateSingleLedAsync((uint)deviceIndex, (uint)ledIndex, color, cancellationToken);
    }

    /// <inheritdoc/>
    public Task UpdateSingleLedAsync(OpenRGBDevice device, int ledIndex, Color color, CancellationToken cancellationToken = default)
    {
        if (!Started)
        {
            return Task.CompletedTask;
        }

        return UpdateSingleLedAsync(device.Index, ledIndex, color, cancellationToken);
    }

    /// <inheritdoc/>
    public Task UpdateSingleLedAsync(OpenRGBDevice device, OpenRGBLed led, Color color, CancellationToken cancellationToken = default)
    {
        if (!Started)
        {
            return Task.CompletedTask;
        }

        return UpdateSingleLedAsync(device.Index, led.Index, color, cancellationToken);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _service.DisposeAsync();

        _manager.Dispose();

        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Starts the engine and runs it until a restart is requested. Throws if it cannot start or its connection drops.
    /// </summary>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>A <see cref="Task"/>.</returns>
    internal async Task RunEngineAsync(CancellationToken cancellationToken)
    {
        SetState(OpenRGBEngineState.Starting, null);

        Task restartRequested;

        lock (_stateLock)
        {
            _restartRequested = new(TaskCreationOptions.RunContinuationsAsynchronously);
            restartRequested = _restartRequested.Task;
        }

        try
        {
            _manager.Start();

            await ConnectWithRetryAsync(cancellationToken);

            await _service.SetClientNameAsync("Chroma RGB Connect", cancellationToken);
            await _service.RequestProtocolVersionAsync(cancellationToken);

            _scanStartedAt = Environment.TickCount64;
            SetState(OpenRGBEngineState.Running, null);

            _service.OnDeviceListUpdated(_service, new());

            var completed = await Task.WhenAny(_service.Closed, restartRequested).WaitAsync(cancellationToken);

            if (completed != restartRequested)
            {
                await completed;
                throw new IOException("The connection to the OpenRGB engine was lost.");
            }
        }
        finally
        {
            await ResetEngineAsync();
        }
    }

    internal void MarkUnavailable(OpenRGBEngineState state, string message)
    {
        SetState(state, message);

        DeviceListUpdated?.Invoke(this, []);
    }

    internal async Task WaitForRestartAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        Task restartRequested;

        lock (_stateLock)
        {
            restartRequested = _restartRequested.Task;
        }

        await Task.WhenAny(restartRequested, Task.Delay(delay, cancellationToken));
    }

    internal async Task StopServiceAsync()
    {
        await _service.DisposeAsync();

        _manager.Dispose();
    }

    private async Task ConnectWithRetryAsync(CancellationToken cancellationToken)
    {
        var startedAt = Environment.TickCount64;

        while (true)
        {
            try
            {
                await _service.ConnectAsync(cancellationToken);
                return;
            }
            catch (SocketException) when (Environment.TickCount64 - startedAt < s_connectTimeout.TotalMilliseconds)
            {
                await Task.Delay(s_connectRetryDelay, cancellationToken);
            }
        }
    }

    private async Task ResetEngineAsync()
    {
        _cachedDevices = null;

        if (Started)
        {
            Started = false;
            StartedChanged?.Invoke(this, Started);
        }

        var oldService = _service;
        oldService.DeviceListUpdated -= OnDeviceListUpdated;

        _service = new();
        _service.DeviceListUpdated += OnDeviceListUpdated;

        try
        {
            await oldService.DisposeAsync();
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException or InvalidOperationException)
        {
            // The connection may already be broken, which is why the engine is being reset.
        }

        _manager.Stop();
    }

    private void SetState(OpenRGBEngineState state, string? error)
    {
        State = state;
        LastError = error;
    }

    private async void OnDeviceListUpdated(object? sender, EventArgs e)
    {
        try
        {
            _cachedDevices = null;

            var devices = await GetDeviceListAsync();

            if (State != OpenRGBEngineState.Running)
            {
                return;
            }

            if (devices.Count == 0 && !Started && _anyDetectorEnabled)
            {
                var service = _service;
                var remaining = s_scanTimeout.TotalMilliseconds - (Environment.TickCount64 - _scanStartedAt);

                if (remaining > 0)
                {
                    // Stay in the starting state, so nobody is told that there are no devices while the engine still looks for them.
                    await Task.Delay(TimeSpan.FromMilliseconds(remaining));

                    if (Started || service != _service || State != OpenRGBEngineState.Running)
                    {
                        return;
                    }

                    _cachedDevices = null;
                    devices = await GetDeviceListAsync();
                }
            }

            Started = true;

            DeviceListUpdated?.Invoke(this, devices);
            StartedChanged?.Invoke(this, Started);
        }
        catch (Exception ex)
        {
            // This is an event handler, so an escaped exception would end the whole process.
            LastError = ex.Message;
        }
    }
}
