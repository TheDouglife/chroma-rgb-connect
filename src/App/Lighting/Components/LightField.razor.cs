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
    // As strong as an LED that is off.
    private const uint MinimumStrength = 26;

    private readonly CancellationTokenSource _disposed = new();
    private string? _colorStyle;
    private Effect? _effect;
    private TaskCompletionSource _inView = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private CancellationTokenSource? _stream;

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
        Window.StateChanged += OnWindowStateChanged;
        Window.IsVisibleChanged += OnWindowVisibleChanged;

        FollowWindow();

        _ = FollowLights(_disposed.Token);
    }

    /// <summary>
    /// Shows a dim light as a clear one, so that it looks like light on any background and never like black paint.
    /// </summary>
    /// <param name="color">The color, packed as 0xRRGGBB. It must not be black.</param>
    /// <returns>The CSS color.</returns>
    private static string ToLight(uint color)
    {
        var red = (color >> 16) & 0xFF;
        var green = (color >> 8) & 0xFF;
        var blue = color & 0xFF;
        var strength = Math.Max(red, Math.Max(green, blue));

        return $"#{red * 255 / strength:x2}{green * 255 / strength:x2}{blue * 255 / strength:x2}{Math.Max(strength, MinimumStrength):x2}";
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Window.StateChanged -= OnWindowStateChanged;
        Window.IsVisibleChanged -= OnWindowVisibleChanged;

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
                // The service sends the lights 20 times a second, so ask for them only while somebody can see them.
                await _inView.Task.WaitAsync(cancellationToken);

                using var stream = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                _stream = stream;

                // A new stream always begins with what the lights show now, also when they do not move.
                using var call = EffectsClient.StreamLights(new(), cancellationToken: stream.Token);

                await foreach (var frame in call.ResponseStream.ReadAllAsync(stream.Token))
                {
                    await InvokeAsync(() => Show(frame));
                }
            }
            catch (Exception ex) when (ex is RpcException or InvalidOperationException or OperationCanceledException or ObjectDisposedException)
            {
                // The service stopped, or the window is no longer in view.
            }
            finally
            {
                _stream = null;
            }

            if (!_inView.Task.IsCompleted)
            {
                continue;
            }

            try
            {
                await Task.Delay(1000, cancellationToken);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
            {
                return;
            }
        }
    }

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        FollowWindow();
    }

    private void OnWindowVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        FollowWindow();
    }

    /// <summary>
    /// Stops the lights in the window while it is minimized or in the system tray, and starts them again when it comes back.
    /// </summary>
    private void FollowWindow()
    {
        if (Window.WindowState != WindowState.Minimized && Window.IsVisible)
        {
            _inView.TrySetResult();
        }
        else if (_inView.Task.IsCompleted)
        {
            _inView = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _stream?.Cancel();
        }
    }

    private async Task Show(LightsFrame frame)
    {
        if (frame.Effect != null && !frame.Effect.Equals(_effect))
        {
            _effect = frame.Effect;

            await EffectChanged.InvokeAsync(frame.Effect);
        }

        var style = new StringBuilder();

        foreach (var device in frame.Devices)
        {
            for (var led = 0; led < device.Colors.Count; led++)
            {
                if (device.Colors[led] != 0)
                {
                    style.Append($"--d{device.Index}-{led}:{ToLight(device.Colors[led])};");
                }
            }
        }

        // Three samples of the device with the most lights color the window itself.
        var main = frame.Devices.MaxBy(device => device.Colors.Count)?.Colors;

        for (var i = 0; i < 3 && main?.Count > 0; i++)
        {
            var color = main[main.Count * ((2 * i) + 1) / 6];

            style.Append($"--ambient-{i + 1}:{(color == 0 ? "transparent" : ToLight(color))};");
        }

        _colorStyle = style.ToString();

        StateHasChanged();
    }
}
