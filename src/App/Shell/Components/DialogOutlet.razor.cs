// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Shell.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace ChromaConnect.App.Shell.Components;

/// <summary>
/// The dialog outlet component.
/// </summary>
public partial class DialogOutlet
{
    /// <summary>
    /// The <see cref="DialogService"/>.
    /// </summary>
    [Inject]
    public required DialogService DialogService { get; set; }

    private ElementReference _container;
    private Guid _focusedDialog;

    /// <inheritdoc/>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        var current = DialogService.Dialogs.LastOrDefault().Key;

        if (current == _focusedDialog)
        {
            return;
        }

        _focusedDialog = current;

        if (current != Guid.Empty)
        {
            // Keyboard input must reach the dialog instead of the page behind it.
            await _container.FocusAsync(preventScroll: true);
        }
    }

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        DialogService.DialogsChanged += DialogsChanged;
    }

    private void OnKeyDown(KeyboardEventArgs e)
    {
        if (e.Key == "Escape")
        {
            DialogService.Close();
        }
    }

    private void DialogsChanged()
    {
        StateHasChanged();
    }
}
