// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Shell.Services;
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

    /// <summary>
    /// The <see cref="ThemeService"/>.
    /// </summary>
    [Inject]
    public required ThemeService ThemeService { get; set; }

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        _theme = await ThemeService.GetCurrentTheme();

        _loading = false;
    }

    private async Task ChooseTheme(ThemeService.Theme theme)
    {
        _theme = theme;

        await ThemeService.ChangeTheme(theme);
    }
}
