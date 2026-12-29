// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Lighting.Commands;
using ChromaConnect.App.Lighting.Queries;
using ChromaConnect.App.Shell.Services;
using ChromaConnect.Common.Protos.Lighting;
using Google.Protobuf.Collections;
using MediatR;
using Microsoft.AspNetCore.Components;

namespace ChromaConnect.App.Lighting.Components;

/// <summary>
/// The vendor list component.
/// </summary>
public partial class VendorList
{
    private RepeatedField<Vendor> _vendors = [];
    private string _filter = string.Empty;

    private IEnumerable<Vendor> FilteredVendors => _vendors.Where(vendor => vendor.Name.Contains(_filter.Trim(), StringComparison.OrdinalIgnoreCase));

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

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        var response = await Mediator.Send(new GetVendors.Query());

        if (response.IsSuccess(out var vendors))
        {
            _vendors = vendors;
        }
        else if (response.IsFailure(out var error))
        {
            DialogService.ShowError(error);
        }
    }

    private async Task OnVendorChanged(Vendor vendor, ChangeEventArgs e)
    {
        vendor.Enabled = e.Value is true;

        if (vendor.Enabled && vendor.Dangerous)
        {
            // Let the switch draw as on first, otherwise turning it back off is not seen as a change.
            StateHasChanged();

            var confirmed = await DialogService.ShowWarning($"Controlling {vendor.Name} lighting carries an increased risk of permanently damaging the hardware. Only turn it on if you accept that risk.");

            if (confirmed == null)
            {
                vendor.Enabled = false;
                StateHasChanged();

                return;
            }
        }

        var result = await Mediator.Send(new ToggleVendor.Command(vendor.Name, vendor.Enabled));

        if (result.IsFailure(out var error))
        {
            vendor.Enabled = !vendor.Enabled;
            DialogService.ShowError(error);
        }
    }
}
