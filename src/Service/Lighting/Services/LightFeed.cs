// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Common.Protos.Effects;

namespace ChromaConnect.Service.Lighting.Services;

/// <summary>
/// Holds what every light is showing.
/// </summary>
public class LightFeed
{
    private volatile LightsFrame _latest = new();

    /// <summary>
    /// The latest frame. Treat it as read only.
    /// </summary>
    public LightsFrame Latest => _latest;

    /// <summary>
    /// Publishes a new frame.
    /// </summary>
    /// <param name="frame">The frame. It must not be changed afterwards.</param>
    public void Publish(LightsFrame frame)
    {
        _latest = frame;
    }
}
