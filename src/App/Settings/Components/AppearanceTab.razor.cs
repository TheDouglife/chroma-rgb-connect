// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Shell.Services;
using ChromaConnect.App.Shell.Tray;
using Microsoft.AspNetCore.Components;

namespace ChromaConnect.App.Settings.Components;

/// <summary>
/// The appearance tab.
/// </summary>
public partial class AppearanceTab
{
    private static readonly (ThemeService.Theme Theme, string Label)[] s_themes =
    [
        (ThemeService.Theme.System, "Match Windows"),
        (ThemeService.Theme.Light, "Light"),
        (ThemeService.Theme.Dark, "Dark")
    ];

    private ThemeService.Theme _theme;
    private bool _loading = true;
    private bool _minimizeToTray;
    private bool _closeToTray;

    /// <summary>
    /// The <see cref="ThemeService"/>.
    /// </summary>
    [Inject]
    public required ThemeService ThemeService { get; set; }

    /// <summary>
    /// The <see cref="Shell.Tray.TraySettings"/>.
    /// </summary>
    [Inject]
    public required TraySettings TraySettings { get; set; }

    /// <summary>
    /// The <see cref="WindowSizeService"/>.
    /// </summary>
    [Inject]
    public required WindowSizeService WindowSizes { get; set; }

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        _minimizeToTray = TraySettings.MinimizeToTray;
        _closeToTray = TraySettings.CloseToTray;
        _theme = await ThemeService.GetCurrentTheme();

        _loading = false;
    }

    private async Task ChangeMinimizeToTray(ChangeEventArgs e)
    {
        // Show the new state first, so that a failure puts the switch back.
        _minimizeToTray = e.Value is true;

        await TraySettings.SetMinimizeToTray(_minimizeToTray);

        _minimizeToTray = TraySettings.MinimizeToTray;
    }

    private async Task ChangeCloseToTray(ChangeEventArgs e)
    {
        _closeToTray = e.Value is true;

        await TraySettings.SetCloseToTray(_closeToTray);

        _closeToTray = TraySettings.CloseToTray;
    }

    private async Task ChooseTheme(ThemeService.Theme theme)
    {
        _theme = theme;

        await ThemeService.ChangeTheme(theme);
    }
}
