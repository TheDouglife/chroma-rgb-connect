// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using BlazorDesktop.Wpf;
using ChromaConnect.Common.Protos.Lighting;
using ChromaConnect.Common.Protos.Status;
using Grpc.Core;
using Microsoft.AspNetCore.Components;
using System.Windows;

namespace ChromaConnect.App.Lighting.Components;

/// <summary>
/// Shows the LEDs of a device in the colors Synapse is sending.
/// </summary>
public partial class LightPreview : IDisposable
{
    private const int ColorCount = 5;
    private const int MaximumLedsPerZone = 60;

    private readonly CancellationTokenSource _disposed = new();
    private readonly Dictionary<int, int> _offsets = [];
    private string? _colorStyle;
    private bool _lit;

    /// <summary>
    /// The zones to draw.
    /// </summary>
    [Parameter, EditorRequired]
    public required IReadOnlyList<DeviceZone> Zones { get; set; }

    /// <summary>
    /// The <see cref="StatusGrpc.StatusGrpcClient"/>.
    /// </summary>
    [Inject]
    public required StatusGrpc.StatusGrpcClient StatusClient { get; set; }

    /// <summary>
    /// The <see cref="BlazorDesktopWindow"/>.
    /// </summary>
    [Inject]
    public required BlazorDesktopWindow Window { get; set; }

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        _ = FollowColors(_disposed.Token);
    }

    /// <inheritdoc/>
    protected override void OnParametersSet()
    {
        // The service repeats the five colors over the whole device, not per zone.
        var offset = 0;

        foreach (var zone in Zones.OrderBy(zone => zone.Index))
        {
            _offsets[zone.Index] = offset % ColorCount;
            offset += zone.LedCount;
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _disposed.Cancel();
        _disposed.Dispose();

        GC.SuppressFinalize(this);
    }

    private async Task FollowColors(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                using var call = StatusClient.StreamColors(new(), cancellationToken: cancellationToken);

                await foreach (var frame in call.ResponseStream.ReadAllAsync(cancellationToken))
                {
                    await InvokeAsync(() => Show(frame));
                }

                await Task.Delay(1000, cancellationToken);
            }
            catch (Exception ex) when (ex is RpcException or InvalidOperationException or OperationCanceledException or ObjectDisposedException)
            {
                try
                {
                    await Task.Delay(1000, cancellationToken);
                }
                catch (Exception delayException) when (delayException is OperationCanceledException or ObjectDisposedException)
                {
                    return;
                }
            }
        }
    }

    private void Show(ColorFrame frame)
    {
        // Nobody can see the preview while the window is minimized, so do not spend time drawing it.
        if (Window.WindowState == WindowState.Minimized)
        {
            return;
        }

        _lit = frame.Colors.Any(color => color != 0);
        _colorStyle = string.Join(';', frame.Colors.Select((color, index) => $"--led-{index}:#{color:x6}"));

        StateHasChanged();
    }
}
