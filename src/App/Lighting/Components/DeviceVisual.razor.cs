// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using Microsoft.AspNetCore.Components;
using System.Globalization;

namespace ChromaConnect.App.Lighting.Components;

/// <summary>
/// Draws devices in the shape of the hardware. Must be inside a <see cref="LightField"/> to light up.
/// </summary>
public partial class DeviceVisual
{
    private const int MaximumRingLeds = 60;
    private const int MinimumRingLeds = 8;

    /// <summary>
    /// The type of the devices.
    /// </summary>
    [Parameter, EditorRequired]
    public required string Type { get; set; }

    /// <summary>
    /// The devices.
    /// </summary>
    [Parameter, EditorRequired]
    public required IReadOnlyList<LightUnit> Units { get; set; }

    private static bool IsRing(LightZone zone)
    {
        return zone.Resizable || zone.Count >= MinimumRingLeds;
    }

    private static string RingStyle(int device, LightZone zone, int led)
    {
        var count = Math.Min(zone.Count, MaximumRingLeds);

        // The length of a segment is given as a part of the radius, so that the ring can scale with its card.
        return string.Create(CultureInfo.InvariantCulture, $"--led:var(--d{device}-{zone.Offset + led});--turn:{(double)led / count:0.####}turn;--length:{Math.Min(0.5, Math.Tau / count * 0.74):0.####}");
    }

    private static RenderFragment Leds(int device, IEnumerable<LightZone> zones, int maximum)
    {
        return builder =>
        {
            foreach (var led in zones.SelectMany(zone => Enumerable.Range(zone.Offset, zone.Count)).Take(maximum))
            {
                builder.OpenElement(0, "i");
                builder.AddAttribute(1, "style", $"--led:var(--d{device}-{led})");
                builder.CloseElement();
            }
        };
    }
}
