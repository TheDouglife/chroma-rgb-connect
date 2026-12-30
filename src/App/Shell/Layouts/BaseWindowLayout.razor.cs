// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using BlazorDesktop.Wpf;
using ChromaConnect.App.Shell.Extensions;
using ChromaConnect.App.Shell.Services;
using ChromaConnect.App.Shell.Tray;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace ChromaConnect.App.Shell.Layouts;

/// <summary>
/// The base window layout.
/// </summary>
public partial class BaseWindowLayout
{
    private ThemeService.Theme _currentTheme;

    private string ThemeName => _currentTheme.ToString().ToLower();

    /// <summary>
    /// The <see cref="ThemeService"/>.
    /// </summary>
    [Inject]
    public required ThemeService ThemeService { get; set; }

    /// <summary>
    /// The <see cref="IJSRuntime"/>.
    /// </summary>
    [Inject]
    public required IJSRuntime JSRuntime { get; set; }

    /// <summary>
    /// The window.
    /// </summary>
    [Inject]
    public required BlazorDesktopWindow Window { get; set; }

    /// <summary>
    /// The <see cref="Tray.TrayService"/>.
    /// </summary>
    [Inject]
    public required TrayService TrayService { get; set; }

    /// <summary>
    /// The <see cref="WindowSizeService"/>.
    /// </summary>
    [Inject]
    public required WindowSizeService WindowSizes { get; set; }

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        WindowAppearance.RoundWindowCorners(Window);
        TrayService.Attach(Window);
        WindowSizes.Attach(Window);

        ThemeService.ThemeChanged += OnThemeChanged;

        var cachedTheme = await JSRuntime.LocalStorageGetItem("shell.theme");

        if (!string.IsNullOrWhiteSpace(cachedTheme))
        {
            Enum.TryParse(cachedTheme, true, out _currentTheme);
        }

        ThemeService.Initialize(_currentTheme);
    }

    private async void OnThemeChanged(ThemeService.Theme theme)
    {
        _currentTheme = theme;

        await JSRuntime.LocalStorageSetItem("shell.theme", ThemeName);

        await InvokeAsync(StateHasChanged);
    }
}
