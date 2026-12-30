// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Common.Protos.Lighting;

namespace ChromaConnect.App.Lighting.Services;

/// <summary>
/// The event service.
/// </summary>
public class EventService
{
    /// <summary>
    /// Occurs when the devices are updated.
    /// </summary>
    public event Action? DevicesUpdated;

    /// <summary>
    /// Occurs when another part of the app wants to show a device. The value is its name.
    /// </summary>
    public event Action<string>? DeviceRequested;

    /// <summary>
    /// Asks the main view to show a device.
    /// </summary>
    /// <param name="name">The name of the device.</param>
    public void RequestDevice(string name)
    {
        DeviceRequested?.Invoke(name);
    }

    /// <summary>
    /// Raises an event.
    /// </summary>
    public void RaiseEvent(EventType type)
    {
        switch (type)
        {
            case EventType.DevicesUpdated:
                DevicesUpdated?.Invoke();
                break;
            default:
                break;
        }
    }
}
