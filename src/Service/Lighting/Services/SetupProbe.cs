// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using Microsoft.Win32;
using System.Diagnostics;

namespace ChromaConnect.Service.Lighting.Services;

/// <summary>
/// Reads the parts of Windows that decide if lights can be reached.
/// </summary>
public interface ISetupProbe
{
    /// <summary>
    /// If the driver for memory lighting is installed.
    /// </summary>
    bool MemoryDriverInstalled { get; }

    /// <summary>
    /// If this service has administrator rights, which memory lighting needs.
    /// </summary>
    bool HasAdministratorRights { get; }

    /// <summary>
    /// Finds other apps that are running and also control lights.
    /// </summary>
    /// <returns>The names of the apps.</returns>
    IReadOnlyList<string> FindOtherLightingApps();
}

/// <summary>
/// Reads the parts of Windows that decide if lights can be reached.
/// </summary>
public sealed class SetupProbe : ISetupProbe
{
    // Razer Synapse is left out, because this app works together with it.
    private static readonly Dictionary<string, string> s_lightingApps = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ArmouryCrate"] = "ASUS Armoury Crate",
        ["iCUE"] = "Corsair iCUE",
        ["LEDKeeper2"] = "MSI Mystic Light",
        ["LightingService"] = "ASUS Aura",
        ["NZXT CAM"] = "NZXT CAM",
        ["OpenRGB"] = "OpenRGB",
        ["RGBFusion"] = "Gigabyte RGB Fusion",
        ["SignalRgb"] = "SignalRGB",
        ["SteelSeriesGG"] = "SteelSeries GG"
    };

    /// <inheritdoc/>
    public bool MemoryDriverInstalled
    {
        get
        {
            if (!OperatingSystem.IsWindows())
            {
                return false;
            }

            using var localMachine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = localMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO");

            return key != null;
        }
    }

    /// <inheritdoc/>
    public bool HasAdministratorRights => Environment.IsPrivilegedProcess;

    /// <inheritdoc/>
    public IReadOnlyList<string> FindOtherLightingApps()
    {
        var processes = Process.GetProcesses();

        try
        {
            return NameLightingApps(processes.Select(process => process.ProcessName));
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }
    }

    /// <summary>
    /// Picks the lighting apps out of a list of processes.
    /// </summary>
    /// <param name="processes">The names of the processes.</param>
    /// <returns>The names of the apps, without duplicates.</returns>
    internal static IReadOnlyList<string> NameLightingApps(IEnumerable<string> processes)
    {
        return [.. processes.Select(process => s_lightingApps.GetValueOrDefault(process)).OfType<string>().Distinct().Order()];
    }
}
