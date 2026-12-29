// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace ChromaConnect.App.Shell.Services;

/// <summary>
/// Makes the borderless window look native on Windows 11.
/// </summary>
internal static partial class WindowAppearance
{
    private const int WindowCornerPreferenceAttribute = 33;
    private const int RoundCorners = 2;

    /// <summary>
    /// Sets the color WebView2 shows before the first page paint, which is white by default.
    /// </summary>
    public static void SetInitialBackground()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");

        var useLightTheme = key?.GetValue("AppsUseLightTheme") is not 0;

        // The format is 0xAARRGGBB and must match --background-color-default in app.css.
        Environment.SetEnvironmentVariable("WEBVIEW2_DEFAULT_BACKGROUND_COLOR", useLightTheme ? "0xFFE9ECF1" : "0xFF1F2329");
    }

    /// <summary>
    /// Rounds the window corners. Windows 10 does not know the attribute and ignores the call.
    /// </summary>
    /// <param name="window">The window.</param>
    public static void RoundWindowCorners(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;

        if (handle != nint.Zero)
        {
            _ = DwmSetWindowAttribute(handle, WindowCornerPreferenceAttribute, RoundCorners, sizeof(int));
        }
    }

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(nint window, int attribute, in int value, int size);
}
