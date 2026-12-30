// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using BlazorDesktop.Wpf;
using ChromaConnect.App.Shell.Services;
using Microsoft.AspNetCore.Components;
using System.Windows;

namespace ChromaConnect.App.Shell.Components;

/// <summary>
/// The window controls component.
/// </summary>
public partial class WindowControls : IDisposable
{
    /// <summary>
    /// The window.
    /// </summary>
    [Inject]
    public required BlazorDesktopWindow Window { get; set; }

    /// <summary>
    /// The <see cref="WindowSizeService"/>.
    /// </summary>
    [Inject]
    public required WindowSizeService WindowSizes { get; set; }

    /// <summary>
    /// If there is a button that turns the window into a widget.
    /// </summary>
    [Parameter]
    public bool CanShrink { get; set; }

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        Window.StateChanged += OnWindowStateChanged;
        Window.OnFullscreenChanged += OnFullscreenChanged;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Window.StateChanged -= OnWindowStateChanged;
        Window.OnFullscreenChanged -= OnFullscreenChanged;

        GC.SuppressFinalize(this);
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

    private void OnShrink()
    {
        WindowSizes.Change(WindowSize.Small);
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
