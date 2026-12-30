// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Common.Protos.Effects;
using ChromaConnect.Service.Lighting.Services;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using System.Runtime.InteropServices;

namespace ChromaConnect.Service.Lighting.Workers;

/// <summary>
/// Listens to what this PC plays, but only while the music effect is on. It never uses the microphone.
/// </summary>
public sealed partial class MusicListener : BackgroundService
{
    // How soon the lights follow after the user switches from speakers to a headset.
    private static readonly TimeSpan s_checkInterval = TimeSpan.FromSeconds(2);

    private readonly ILogger<MusicListener> _logger;
    private readonly EffectStore _effectStore;
    private readonly MusicAnalyzer _analyzer;
    private readonly SemaphoreSlim _changed = new(0);
    private WasapiRecorder? _recorder;
    private volatile bool _stopped;
    private bool _failed;

    [LoggerMessage(0, LogLevel.Information, "The music effect listens to {device}.", EventName = "MusicStarted")]
    private static partial void LogStarted(ILogger logger, string? device);

    [LoggerMessage(1, LogLevel.Warning, "The music effect cannot listen to the sound of this PC. It keeps trying.", EventName = "MusicFailed")]
    private static partial void LogFailed(ILogger logger, Exception? ex);

    /// <summary>
    /// Creates a <see cref="MusicListener"/> instance.
    /// </summary>
    /// <param name="logger">The <see cref="ILogger{TCategoryName}"/>.</param>
    /// <param name="effectStore">The <see cref="EffectStore"/>.</param>
    /// <param name="analyzer">The <see cref="MusicAnalyzer"/>.</param>
    public MusicListener(ILogger<MusicListener> logger, EffectStore effectStore, MusicAnalyzer analyzer)
    {
        _logger = logger;
        _effectStore = effectStore;
        _analyzer = analyzer;
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _effectStore.Changed += SignalChange;

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var isOn = _effectStore.Current.Kind == EffectKind.Music;

                try
                {
                    if (isOn)
                    {
                        Follow();
                    }
                    else
                    {
                        Stop();
                    }
                }
                catch (Exception ex)
                {
                    // Sound devices can disappear at any moment, and the lights must keep running without them.
                    Stop();
                    ReportFailure(ex);
                }

                await _changed.WaitAsync(isOn ? s_checkInterval : Timeout.InfiniteTimeSpan, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            _effectStore.Changed -= SignalChange;
            Stop();
        }
    }

    /// <inheritdoc/>
    public override void Dispose()
    {
        base.Dispose();
        _changed.Dispose();
    }

    private void Follow()
    {
        using var enumerator = new MMDeviceEnumerator();

        if (!enumerator.TryGetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia, out var device))
        {
            Stop();
            ReportFailure(null);

            return;
        }

        using (device)
        {
            if (_recorder != null && !_stopped && _recorder.DeviceId == device.ID)
            {
                return;
            }

            Stop();

            _stopped = false;
            _recorder = new WasapiRecorderBuilder()
                .WithDevice(device)
                .WithLoopbackCapture()
                .WithFormat(WaveFormat.CreateIeeeFloatWaveFormat(MusicAnalyzer.SampleRate, 2))
                .Build();
            _recorder.DataAvailable += (buffer, flags, _, _) =>
            {
                if (!flags.HasFlag(AudioClientBufferFlags.Silent))
                {
                    _analyzer.Add(MemoryMarshal.Cast<byte, float>(buffer));
                }
            };
            _recorder.RecordingStopped += (_, _) => _stopped = true;
            _recorder.StartRecording();
            _failed = false;

            LogStarted(_logger, _recorder.DeviceFriendlyName);
        }
    }

    private void Stop()
    {
        var recorder = _recorder;
        _recorder = null;
        recorder?.Dispose();
    }

    private void ReportFailure(Exception? ex)
    {
        // Once is enough, because this is tried again every few seconds.
        if (!_failed)
        {
            _failed = true;
            LogFailed(_logger, ex);
        }
    }

    private void SignalChange()
    {
        if (_changed.CurrentCount == 0)
        {
            _changed.Release();
        }
    }
}
