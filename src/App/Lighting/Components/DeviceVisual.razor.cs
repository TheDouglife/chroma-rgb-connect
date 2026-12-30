// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using Microsoft.AspNetCore.Components;

namespace ChromaConnect.App.Lighting.Components;

/// <summary>
/// Draws devices in the shape of the hardware. Must be inside a <see cref="LightField"/> to light up.
/// </summary>
public partial class DeviceVisual
{
    private const int MaximumStops = 60;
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

    /// <summary>
    /// The picture that the user picked, or <see langword="null"/> to draw the device.
    /// </summary>
    [Parameter]
    public string? Picture { get; set; }

    private IEnumerable<string> AllLeds => Units.SelectMany(unit => Leds(unit, unit.Zones));

    private static bool IsRing(LightZone zone)
    {
        return zone.Resizable || zone.Count >= MinimumRingLeds;
    }

    private static IEnumerable<string> Leds(LightUnit unit, IEnumerable<LightZone> zones)
    {
        return zones.SelectMany(zone => Enumerable.Range(zone.Offset, zone.Count)).Select(led => $"var(--d{unit.Index}-{led},var(--unlit))");
    }

    // The gradient names the LEDs, not their colors, so it stays the same while the light moves.
    private static string Gradient(string start, IEnumerable<string> leds, bool closed = false)
    {
        var stops = leds.Take(MaximumStops).ToList();

        if (stops.Count == 0)
        {
            stops.Add("var(--unlit)");
        }

        if (closed || stops.Count == 1)
        {
            stops.Add(stops[0]);
        }

        return $"background:{start},{string.Join(',', stops)})";
    }
}
