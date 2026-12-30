// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Common.Lighting;
using Microsoft.AspNetCore.Components;
using System.Globalization;

namespace ChromaConnect.App.Lighting.Components;

/// <summary>
/// Picks a color from a rainbow, or an exact one.
/// </summary>
public partial class ColorSlider
{
    // The start of the slider is white, and the rest goes around the color wheel.
    private const int MinimumHue = -30;

    private int Hue
    {
        get
        {
            var color = System.Drawing.Color.FromArgb((int)Color);

            return Math.Max(color.R, Math.Max(color.G, color.B)) - Math.Min(color.R, Math.Min(color.G, color.B)) < 24 ? MinimumHue : (int)color.GetHue();
        }
    }

    /// <summary>
    /// What the color is for.
    /// </summary>
    [Parameter, EditorRequired]
    public required string Label { get; set; }

    /// <summary>
    /// The color, packed as 0xRRGGBB.
    /// </summary>
    [Parameter, EditorRequired]
    public uint Color { get; set; }

    /// <summary>
    /// Occurs when the user picks a color.
    /// </summary>
    [Parameter]
    public EventCallback<uint> ColorChanged { get; set; }

    private Task OnHueChanged(ChangeEventArgs e)
    {
        return int.TryParse(e.Value as string, NumberStyles.Integer, CultureInfo.InvariantCulture, out var hue)
            ? ColorChanged.InvokeAsync(hue < 0 ? 0xFFFFFF : EffectRenderer.FromHue(hue / 360.0))
            : Task.CompletedTask;
    }

    private Task OnColorPicked(ChangeEventArgs e)
    {
        return uint.TryParse((e.Value as string)?.TrimStart('#'), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var color)
            ? ColorChanged.InvokeAsync(color)
            : Task.CompletedTask;
    }
}
