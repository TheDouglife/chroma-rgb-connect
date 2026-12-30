// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace ChromaConnect.App.Lighting.Components;

/// <summary>
/// A part of a device with its own LEDs.
/// </summary>
/// <param name="Name">The name to show.</param>
/// <param name="Offset">The number of LEDs on the device before this part.</param>
/// <param name="Count">The number of LEDs.</param>
/// <param name="Resizable">If the user sets the number of LEDs, as for a header that fans or strips plug into.</param>
public sealed record LightZone(string Name, int Offset, int Count, bool Resizable);

/// <summary>
/// One device.
/// </summary>
/// <param name="Index">The index of the device.</param>
/// <param name="Name">The name.</param>
/// <param name="Zones">The parts.</param>
public sealed record LightUnit(int Index, string Name, IReadOnlyList<LightZone> Zones);

/// <summary>
/// One or more identical devices, such as a pair of memory modules.
/// </summary>
/// <param name="Name">The name.</param>
/// <param name="Type">The type.</param>
/// <param name="Vendor">The vendor, or an empty string.</param>
/// <param name="Units">The devices.</param>
public sealed record LightGroup(string Name, string Type, string Vendor, IReadOnlyList<LightUnit> Units)
{
    /// <summary>
    /// The number of LEDs on all devices together.
    /// </summary>
    public int LedCount => Units.Sum(unit => unit.Zones.Sum(zone => zone.Count));
}
