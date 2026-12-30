// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Shell.Services;
using Microsoft.AspNetCore.Components;

namespace ChromaConnect.App.Shell.Components;

/// <summary>
/// The notification outlet component.
/// </summary>
public partial class NotificationOutlet : IDisposable
{
    private readonly Dictionary<string, object> _rootAttributes = [];

    /// <summary>
    /// The <see cref="NotificationService"/>.
    /// </summary>
    [Inject]
    public required NotificationService NotificationService { get; set; }

    /// <summary>
    /// The <see cref="DialogService"/>.
    /// </summary>
    [Inject]
    public required DialogService DialogService { get; set; }

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        NotificationService.CurrentNotificationChanged += CurrentNotificationChanged;
        DialogService.DialogsChanged += DialogsChanged;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        NotificationService.CurrentNotificationChanged -= CurrentNotificationChanged;
        DialogService.DialogsChanged -= DialogsChanged;

        GC.SuppressFinalize(this);
    }

    private async void CurrentNotificationChanged()
    {
        await InvokeAsync(StateHasChanged);
    }

    private void DialogsChanged()
    {
        if (DialogService.Dialogs.Any())
        {
            if (_rootAttributes.Count == 0)
            {
                _rootAttributes.Add("inert", "");
            }
        }
        else
        {
            _rootAttributes.Clear();
        }

        StateHasChanged();
    }
}
