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
/// Gives everything inside it the live color of each LED, as the CSS variables --d(device)-(LED).
/// </summary>
public partial class LightField : IDisposable
{
    private readonly CancellationTokenSource _disposed = new();
    private string? _colorStyle;
    private Effect? _effect;

    /// <summary>
    /// The content that shows the lights.
    /// </summary>
    [Parameter, EditorRequired]
    public required RenderFragment ChildContent { get; set; }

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

        // Nobody can see the lights while the window is minimized, so do not spend time drawing it.
        if (Window.WindowState == WindowState.Minimized)
        {
            return;
        }

        var style = new StringBuilder();

        foreach (var device in frame.Devices)
        {
            for (var led = 0; led < device.Colors.Count; led++)
            {
                if (device.Colors[led] != 0)
                {
                    style.Append($"--d{device.Index}-{led}:{ToScreenColor(device.Colors[led])};");
                }
            }
        }

        _colorStyle = style.ToString();

        StateHasChanged();
    }
}
