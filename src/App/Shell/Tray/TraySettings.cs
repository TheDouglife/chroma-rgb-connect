// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Common.Protos.Settings;
using Grpc.Core;

namespace ChromaConnect.App.Shell.Tray;

/// <summary>
/// When the window hides in the system tray. The lighting service stores the choices.
/// </summary>
public class TraySettings
{
    private const string Module = "Shell";

    // A setting that was never saved reads as false, so this name is the opposite of the default.
    private const string MinimizeToTaskbarName = "MinimizeToTaskbar";
    private const string CloseToTrayName = "CloseToTray";
    private const string HintShownName = "TrayHintShown";

    private readonly SettingsGrpc.SettingsGrpcClient _client;

    /// <summary>
    /// If the saved choices are known.
    /// </summary>
    public bool Loaded { get; private set; }

    /// <summary>
    /// If minimizing the window hides it in the system tray.
    /// </summary>
    public bool MinimizeToTray { get; private set; } = true;

    /// <summary>
    /// If closing the window hides it in the system tray, instead of closing the app.
    /// </summary>
    public bool CloseToTray { get; private set; }

    /// <summary>
    /// If the user was told where the window went.
    /// </summary>
    public bool HintShown { get; private set; }

    /// <summary>
    /// Creates a <see cref="TraySettings"/> instance.
    /// </summary>
    /// <param name="client">The <see cref="SettingsGrpc.SettingsGrpcClient"/>.</param>
    public TraySettings(SettingsGrpc.SettingsGrpcClient client)
    {
        _client = client;
    }

    /// <summary>
    /// Loads the saved choices. Waits until the lighting service answers.
    /// </summary>
    /// <returns>A <see cref="Task"/>.</returns>
    public async Task Load()
    {
        while (!Loaded)
        {
            try
            {
                MinimizeToTray = !await Get(MinimizeToTaskbarName);
                CloseToTray = await Get(CloseToTrayName);
                HintShown = await Get(HintShownName);
                Loaded = true;
            }
            catch (Exception ex) when (ex is RpcException or InvalidOperationException)
            {
                await Task.Delay(1000);
            }
        }
    }

    /// <summary>
    /// Changes if minimizing the window hides it in the system tray.
    /// </summary>
    /// <param name="value">The new value.</param>
    /// <returns><see langword="true"/> if the choice was saved.</returns>
    public async Task<bool> SetMinimizeToTray(bool value)
    {
        var saved = await Set(MinimizeToTaskbarName, !value);

        if (saved)
        {
            MinimizeToTray = value;
        }

        return saved;
    }

    /// <summary>
    /// Changes if closing the window hides it in the system tray.
    /// </summary>
    /// <param name="value">The new value.</param>
    /// <returns><see langword="true"/> if the choice was saved.</returns>
    public async Task<bool> SetCloseToTray(bool value)
    {
        var saved = await Set(CloseToTrayName, value);

        if (saved)
        {
            CloseToTray = value;
        }

        return saved;
    }

    /// <summary>
    /// Remembers that the user was told where the window went.
    /// </summary>
    /// <returns>A <see cref="Task"/>.</returns>
    public Task RememberHint()
    {
        HintShown = true;

        return Set(HintShownName, true);
    }

    private async Task<bool> Get(string name)
    {
        return (await _client.GetBoolAsync(new() { Module = Module, Name = name })).Value;
    }

    private async Task<bool> Set(string name, bool value)
    {
        try
        {
            await _client.SetBoolAsync(new() { Module = Module, Name = name, Value = value });

            return true;
        }
        catch (Exception ex) when (ex is RpcException or InvalidOperationException)
        {
            return false;
        }
    }
}
