// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Common.Protos.Status;
using Grpc.Core;

namespace ChromaConnect.App.Core.Services;

/// <summary>
/// Polls the lighting service so the UI can always say what is happening.
/// </summary>
public class StatusMonitor : BackgroundService
{
    private static readonly TimeSpan s_startingInterval = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan s_steadyInterval = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan s_callTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan s_startupGracePeriod = TimeSpan.FromSeconds(20);

    private readonly StatusGrpc.StatusGrpcClient _client;
    private readonly long _startedAt = Environment.TickCount64;
    private bool _everConnected;

    /// <summary>
    /// Occurs when the status changes.
    /// </summary>
    public event Action? StatusChanged;

    /// <summary>
    /// The latest status, or <see langword="null"/> while the service cannot be reached.
    /// </summary>
    public StatusResponse? Current { get; private set; }

    /// <summary>
    /// If the service cannot be reached and has had enough time to start.
    /// </summary>
    public bool ServiceUnavailable { get; private set; }

    /// <summary>
    /// Creates a <see cref="StatusMonitor"/> instance.
    /// </summary>
    /// <param name="client">The <see cref="StatusGrpc.StatusGrpcClient"/>.</param>
    public StatusMonitor(StatusGrpc.StatusGrpcClient client)
    {
        _client = client;
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            StatusResponse? status = null;

            try
            {
                status = await _client.GetStatusAsync(new(), deadline: DateTime.UtcNow + s_callTimeout, cancellationToken: stoppingToken);
                _everConnected = true;
            }
            catch (Exception ex) when (ex is RpcException or InvalidOperationException or OperationCanceledException)
            {
                // Not reachable right now. The UI shows this state, and the next poll tries again.
            }

            var unavailable = status == null && (_everConnected || Environment.TickCount64 - _startedAt > s_startupGracePeriod.TotalMilliseconds);

            if (!Equals(status, Current) || unavailable != ServiceUnavailable)
            {
                Current = status;
                ServiceUnavailable = unavailable;
                StatusChanged?.Invoke();
            }

            try
            {
                await Task.Delay(status?.Engine == EngineState.Running ? s_steadyInterval : s_startingInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
