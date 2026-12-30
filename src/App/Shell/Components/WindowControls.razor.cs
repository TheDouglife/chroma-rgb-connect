// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using BlazorDesktop.Wpf;
using ChromaConnect.App.Shell.Services;
using ChromaConnect.App.Shell.Tray;
using Microsoft.AspNetCore.Components;
using System.Windows;

namespace ChromaConnect.App.Shell.Components;

/// <summary>
/// The window controls component.
/// </summary>
public partial class WindowControls
{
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

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        Window.StateChanged += OnWindowStateChanged;
        Window.OnFullscreenChanged += OnFullscreenChanged;
        WindowAppearance.RoundWindowCorners(Window);
        TrayService.Attach(Window);
    }

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        StateHasChanged();
    }

    private void OnFullscreenChanged(object? sender, bool e)
    {
        StateHasChanged();
    }

    private void OnExitFullscreen()
    {
        Window.ToggleFullScreen();
    }

    private void OnMinimize()
    {
        Window.WindowState = WindowState.Minimized;
    }

    private void OnRestore()
    {
        Window.WindowState = WindowState.Normal;
    }

    private void OnMaximize()
    {
        Window.WindowState = WindowState.Maximized;
    }

    private void OnClose()
    {
        Window.Close();
    }
}
