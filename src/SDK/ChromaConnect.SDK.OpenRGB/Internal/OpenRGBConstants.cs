// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace ChromaConnect.SDK.OpenRGB.Internal;

internal sealed class OpenRGBConstants
{
    public static readonly string DataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChromaConnect");

    // The engine loads plugins from its configuration folder. With administrator rights that must be a folder that only
    // administrators can write to, or any program could have its own code run as administrator.
    public static readonly string UserConfigPath = Path.Combine(DataPath, "config");
    public static readonly string ConfigPath = Environment.IsPrivilegedProcess ? Path.Combine(AppContext.BaseDirectory, "engine-config") : UserConfigPath;
    public static readonly int PortNumber = 22742;
    public static readonly uint ProtocolVersion = 4;
}
