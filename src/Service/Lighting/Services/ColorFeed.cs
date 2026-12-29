// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Drawing;

namespace ChromaConnect.Service.Lighting.Services;

/// <summary>
/// Holds the most recent colors received from Synapse.
/// </summary>
public class ColorFeed
{
    private volatile Color[] _latest = [];

    /// <summary>
    /// The most recent colors, or an empty array if none were received yet. Treat the array as read only.
    /// </summary>
    public Color[] Latest => _latest;

    /// <summary>
    /// Publishes a new set of colors.
    /// </summary>
    /// <param name="colors">The colors. The array must not be changed afterwards.</param>
    public void Publish(Color[] colors)
    {
        _latest = colors;
    }
}
