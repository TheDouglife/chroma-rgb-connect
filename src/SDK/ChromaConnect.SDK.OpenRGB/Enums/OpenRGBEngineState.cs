// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace ChromaConnect.SDK.OpenRGB.Enums;

/// <summary>
/// The state of the bundled OpenRGB engine.
/// </summary>
public enum OpenRGBEngineState
{
    /// <summary>
    /// The engine is starting or detecting devices.
    /// </summary>
    Starting,

    /// <summary>
    /// The engine is running and connected.
    /// </summary>
    Running,

    /// <summary>
    /// The engine executable is missing from the installation.
    /// </summary>
    Missing,

    /// <summary>
    /// The engine failed to start, or the connection to it was lost.
    /// </summary>
    Failed
}
