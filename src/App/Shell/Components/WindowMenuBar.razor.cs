// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using BlazorDesktop.Wpf;
using ChromaConnect.App.Lighting.Components;
using ChromaConnect.App.Settings.Components;
using ChromaConnect.App.Shell.Services;
using ChromaConnect.App.Shell.Tray;
using ChromaConnect.Common.Extensions;
using Microsoft.AspNetCore.Components;
using Microsoft.Win32;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Input;

namespace ChromaConnect.App.Shell.Components;

/// <summary>
/// The window menu bar component.
/// </summary>
public partial class WindowMenuBar : IDisposable
{
    private const string SupportEmail = "doug@douglife.com";

    /// <summary>
    /// The window.
    /// </summary>
    [Inject]
    public required BlazorDesktopWindow Window { get; set; }

    /// <summary>
    /// The configuration.
    /// </summary>
    [Inject]
    public required IConfiguration Configuration { get; set; }

    /// <summary>
    /// The dialog service.
    /// </summary>
    [Inject]
    public required DialogService DialogService { get; set; }

    /// <summary>
    /// The <see cref="Tray.TraySettings"/>.
    /// </summary>
    [Inject]
    public required TraySettings TraySettings { get; set; }

    /// <summary>
    /// The <see cref="WindowSizeService"/>.
    /// </summary>
    [Inject]
    public required WindowSizeService WindowSizes { get; set; }

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        Window.KeyDown += OnKeyDown;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Window.KeyDown -= OnKeyDown;

        GC.SuppressFinalize(this);
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if ((Keyboard.IsKeyDown(Key.LeftCtrl) || Keyboard.IsKeyDown(Key.RightCtrl)) && e.Key == Key.OemComma)
        {
            ShowSettings();
        }
    }

    private void ShowSettings()
    {
        DialogService.Open<SettingsDialog>();
    }

    private static void Exit()
    {
        Application.Current.Shutdown();
    }

    private void ToggleFullScreen()
    {
        Window.ToggleFullScreen();
    }

    private Task ShowSmall()
    {
        return WindowSizes.ChangeAfterClick(WindowSize.Small);
    }

    private Task ShowMini()
    {
        return WindowSizes.ChangeAfterClick(WindowSize.Mini);
    }

    private void ShowSetupHelper()
    {
        DialogService.Open<SetupHelperDialog>();
    }

    private static void ReportIssue()
    {
        OpenUrlOrPath("https://github.com/TheDouglife/chroma-rgb-connect/issues/new/choose");
    }

    private void ContactSupport()
    {
        try
        {
            OpenUrlOrPath($"mailto:{SupportEmail}?subject=Chroma%20RGB%20Connect%20support");
        }
        catch (Win32Exception)
        {
            DialogService.ShowInfo($"No email app is set up on this PC. Write to {SupportEmail} instead.");
        }
    }

    private async Task CreateSupportBundle()
    {
        var (shouldSave, fileName) = await Task.Run<(bool result, string fileName)>(() =>
        {
            var dialog = new SaveFileDialog
            {
                FileName = $"SupportBundle-{DateTime.Now:yyyy-MM-dd_hh-mm-ss}",
                DefaultExt = ".zip",
                Filter = "Zip archives (.zip)|*.zip"
            };

            return (dialog.ShowDialog() ?? false, dialog.FileName);
        });

        if (shouldSave)
        {
            if (File.Exists(fileName))
            {
                File.Delete(fileName);
            }

            using var zipStream = new FileStream(fileName, FileMode.Create);
            using var zip = new ZipArchive(zipStream, ZipArchiveMode.Create);

            var dataPath = Configuration.GetChromaConnectPath("data");

            foreach (var file in Directory.EnumerateFiles(dataPath, "*.*", SearchOption.AllDirectories))
            {
                var entryName = file[dataPath.Length..].TrimStart(Path.DirectorySeparatorChar);
                var entry = zip.CreateEntry(entryName);

                entry.LastWriteTime = File.GetLastWriteTime(file);

                using var fileStream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var entryStream = entry.Open();

                await fileStream.CopyToAsync(entryStream);
            }

            DialogService.ShowInfo($"Support bundle saved to: {fileName}");
        }
    }

    private static void ShowUserGuides()
    {
        OpenUrlOrPath("https://thedouglife.github.io/chroma-rgb-connect/");
    }

    private void ShowLogs()
    {
        OpenUrlOrPath(Configuration.GetChromaConnectPath("logs"));
    }

    private void ShowAbout()
    {
        DialogService.Open<AboutDialog>();
    }

    private static void OpenUrlOrPath(string urlOrPath)
    {
        var startInfo = new ProcessStartInfo(urlOrPath)
        {
            UseShellExecute = true
        };

        Process.Start(startInfo);
    }
}
