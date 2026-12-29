// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.SDK.OpenRGB.Enums;
using ChromaConnect.SDK.OpenRGB.Internal;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ChromaConnect.SDK.OpenRGB.Hosting;

/// <summary>
/// Supervises the OpenRGB engine. A missing or crashing engine never takes the host down with it.
/// </summary>
public partial class OpenRGBHostService : BackgroundService
{
    private static readonly TimeSpan s_minimumRetryDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan s_maximumRetryDelay = TimeSpan.FromMinutes(1);

    private readonly ILogger<OpenRGBHostService> _logger;
    private readonly OpenRGBService _openRGB;

    [LoggerMessage(EventId = 0, Level = LogLevel.Information, Message = "OpenRGB SDK is starting up...", EventName = "OpenRGBStarting")]
    private static partial void LogStartMessage(ILogger logger);

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "OpenRGB SDK is shutting down...", EventName = "OpenRGBStopping")]
    private static partial void LogStopMessage(ILogger logger);

    [LoggerMessage(EventId = 2, Level = LogLevel.Error, Message = "OpenRGB engine is unavailable, retrying in {DelaySeconds} seconds.", EventName = "OpenRGBUnavailable")]
    private static partial void LogUnavailable(ILogger logger, Exception exception, double delaySeconds);

    /// <summary>
    /// Creates a <see cref="OpenRGBHostService"/> instance.
    /// </summary>
    /// <param name="logger">The <see cref="ILogger{TCategoryName}"/>.</param>
    /// <param name="openRGB">The <see cref="IOpenRGBService"/>.</param>
    public OpenRGBHostService(ILogger<OpenRGBHostService> logger, IOpenRGBService openRGB)
    {
        _logger = logger;
        _openRGB = (OpenRGBService)openRGB;
    }

    /// <inheritdoc/>
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        LogStopMessage(_logger);

        await base.StopAsync(cancellationToken);
        await _openRGB.StopServiceAsync();
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Process start and file access below are synchronous, so leave the host startup path first.
        await Task.Yield();

        LogStartMessage(_logger);

        var retryDelay = s_minimumRetryDelay;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await _openRGB.RunEngineAsync(stoppingToken);

                // A requested restart returns normally and starts again without a delay.
                retryDelay = s_minimumRetryDelay;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                if (_openRGB.State == OpenRGBEngineState.Running)
                {
                    retryDelay = s_minimumRetryDelay;
                }

                _openRGB.MarkUnavailable(ex is OpenRGBEngineMissingException ? OpenRGBEngineState.Missing : OpenRGBEngineState.Failed, ex.Message);
                LogUnavailable(_logger, ex, retryDelay.TotalSeconds);

                await _openRGB.WaitForRestartAsync(retryDelay, stoppingToken);

                retryDelay = TimeSpan.FromTicks(Math.Min(retryDelay.Ticks * 2, s_maximumRetryDelay.Ticks));
            }
        }
    }
}
