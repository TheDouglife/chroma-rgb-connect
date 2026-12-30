// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Lighting.Commands;
using ChromaConnect.App.Shell.Services;
using MediatR;
using Microsoft.AspNetCore.Components;

namespace ChromaConnect.App.Settings.Components;

/// <summary>
/// The settings dialog.
/// </summary>
public partial class SettingsDialog
{
    private const string BrandsLabel = "Brands";

    private bool _brandsOpen = true;

    /// <summary>
    /// The <see cref="IMediator"/>.
    /// </summary>
    [Inject]
    public required IMediator Mediator { get; set; }

    /// <summary>
    /// The <see cref="DialogService"/>.
    /// </summary>
    [Inject]
    public required DialogService DialogService { get; set; }

    private async Task RestartService()
    {
        var result = await Mediator.Send(new RestartService.Command());

        if (result.IsFailure(out var error))
        {
            DialogService.ShowError(error);
        }
        else
        {
            // The main view shows the scan as it happens.
            DialogService.Close();
        }
    }
}
