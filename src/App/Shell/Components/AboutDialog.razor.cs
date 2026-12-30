// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Shell.Services;
using ChromaConnect.App.Updater.Services;
using Microsoft.AspNetCore.Components;

namespace ChromaConnect.App.Shell.Components;

/// <summary>
/// The about dialog.
/// </summary>
public partial class AboutDialog : IDisposable
{
    private UpdateState _status = new("neutral", string.Empty, null, UpdateAction.None);

    /// <summary>
    /// The <see cref="UpdateService"/>.
    /// </summary>
    [Inject]
    public required UpdateService UpdateService { get; set; }

    /// <summary>
    /// The <see cref="DialogService"/>.
    /// </summary>
    [Inject]
    public required DialogService DialogService { get; set; }

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        _status = GetStatus();

        UpdateService.StateChanged += UpdateServiceStateChanged;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        UpdateService.StateChanged -= UpdateServiceStateChanged;

        GC.SuppressFinalize(this);
    }

    private void UpdateServiceStateChanged()
    {
        InvokeAsync(() =>
        {
            _status = GetStatus();

            StateHasChanged();
        });
    }

    private UpdateState GetStatus()
    {
        if (UpdateService.IsDevelopmentMode())
        {
            return new("neutral", "Development build", "Updates are turned off.", UpdateAction.None);
        }

        if (UpdateService.IsCheckingForUpdate())
        {
            return new("busy", "Checking for updates...", null, UpdateAction.None);
        }

        if (UpdateService.IsDownloadingUpdate())
        {
            return new("busy", "Downloading update...", $"Version {UpdateService.GetLatestVersion()}", UpdateAction.None);
        }

        if (UpdateService.GetLatestVersion() is { } latestVersion)
        {
            return new("good", "Update ready", $"Version {latestVersion}", UpdateAction.Install);
        }

        if (UpdateService.DidLastCheckFail())
        {
            return new("busy", "Couldn't check for updates", "Check your internet connection.", UpdateAction.Check);
        }

        return new("good", "You have the latest version", null, UpdateAction.Check);
    }

    private void OpenLicense()
    {
        DialogService.Open<LicenseDialog>();
    }

    private async Task CheckForUpdates()
    {
        await UpdateService.CheckForUpdates();

        await Task.Delay(500);
    }

    private enum UpdateAction
    {
        None,
        Check,
        Install
    }

    private sealed record UpdateState(string Dot, string Title, string? Detail, UpdateAction Action);
}
