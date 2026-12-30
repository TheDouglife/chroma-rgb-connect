// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using BlazorDesktop.Wpf;
using ChromaConnect.Common.Protos.Effects;
using Grpc.Core;
using Microsoft.AspNetCore.Components;
using System.Text;
using System.Windows;

namespace ChromaConnect.App.Lighting.Components;

/// <summary>
/// A row of LEDs in the preview.
/// </summary>
/// <param name="Name">The name to show.</param>
/// <param name="Device">The index of the device.</param>
/// <param name="Offset">The number of LEDs on the device before this row.</param>
/// <param name="Count">The number of LEDs.</param>
public sealed record LightStrip(string Name, int Device, int Offset, int Count);

/// <summary>
/// Shows LEDs in the colors they have right now.
/// </summary>
public partial class LightPreview : IDisposable
{
    private const int MaximumLedsPerStrip = 60;

    private readonly CancellationTokenSource _disposed = new();
    private IReadOnlyList<LightStrip> _allDevices = [];
    private string? _colorStyle;
    private bool _lit;
    private Effect? _effect;

    /// <summary>
    /// The rows to draw, or <see langword="null"/> for one row for each device.
    /// </summary>
    [Parameter]
    public IReadOnlyList<LightStrip>? Strips { get; set; }

    /// <summary>
    /// If the rows should take little space.
    /// </summary>
    [Parameter]
    public bool Compact { get; set; }

    /// <summary>
    /// Occurs when the lights show a different effect than before.
    /// </summary>
    [Parameter]
    public EventCallback<Effect> EffectChanged { get; set; }

    /// <summary>
    /// The <see cref="EffectsGrpc.EffectsGrpcClient"/>.
    /// </summary>
    [Inject]
    public required EffectsGrpc.EffectsGrpcClient EffectsClient { get; set; }

    /// <summary>
    /// The <see cref="BlazorDesktopWindow"/>.
    /// </summary>
    [Inject]
    public required BlazorDesktopWindow Window { get; set; }

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        _ = FollowLights(_disposed.Token);
    }

    /// <summary>
    /// Makes sure that a faintly lit LED never looks darker than one that is off.
    /// </summary>
    /// <param name="color">The color, packed as 0xRRGGBB.</param>
    /// <returns>The CSS color.</returns>
    public static string ToScreenColor(uint color)
    {
        var red = (color >> 16) & 0xFF;
        var green = (color >> 8) & 0xFF;
        var blue = color & 0xFF;

        // The brighter the light, the less of the unlit grey shows, so that colors stay pure.
        var unlit = 255 - Math.Max(red, Math.Max(green, blue));

        return $"#{Math.Max(red, 0x26 * unlit / 255):x2}{Math.Max(green, 0x2A * unlit / 255):x2}{Math.Max(blue, 0x33 * unlit / 255):x2}";
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _disposed.Cancel();
        _disposed.Dispose();

        GC.SuppressFinalize(this);
    }

    private IReadOnlyList<LightStrip> GetVisibleStrips()
    {
        return Strips ?? _allDevices;
    }

    private async Task FollowLights(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                using var call = EffectsClient.StreamLights(new(), cancellationToken: cancellationToken);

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

    private async Task Show(LightsFrame frame)
    {
        if (frame.Effect != null && !frame.Effect.Equals(_effect))
        {
            _effect = frame.Effect;

            await EffectChanged.InvokeAsync(frame.Effect);
        }

        // Nobody can see the preview while the window is minimized, so do not spend time drawing it.
        if (Window.WindowState == WindowState.Minimized)
        {
            return;
        }

        _allDevices = [.. frame.Devices.Select(device => new LightStrip(device.Name, device.Index, 0, device.Colors.Count))];
        _lit = frame.Devices.Any(device => device.Colors.Any(color => color != 0));

        var style = new StringBuilder();

        foreach (var strip in GetVisibleStrips())
        {
            var colors = frame.Devices.FirstOrDefault(device => device.Index == strip.Device)?.Colors;
            var end = Math.Min(strip.Offset + Math.Min(strip.Count, MaximumLedsPerStrip), colors?.Count ?? 0);

            for (var led = strip.Offset; led < end; led++)
            {
                if (colors![led] != 0)
                {
                    style.Append($"--d{strip.Device}-{led}:{ToScreenColor(colors[led])};");
                }
            }
        }

        _colorStyle = style.ToString();

        StateHasChanged();
    }
}
