// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Core.Services;
using ChromaConnect.App.Lighting.Queries;
using ChromaConnect.App.Lighting.Services;
using ChromaConnect.Common.Protos.Status;
using Google.Protobuf.Collections;
using MediatR;
using Microsoft.AspNetCore.Components;

namespace ChromaConnect.App.Lighting.Components;

/// <summary>
/// The main view: devices on the left, the selected device on the right.
/// </summary>
public partial class DeviceGroupView : IDisposable
{
    /// <summary>
    /// The <see cref="Services.EventService"/>.
    /// </summary>
    [Inject]
    public required EventService EventService { get; set; }

    /// <summary>
    /// The <see cref="IMediator"/>.
    /// </summary>
    [Inject]
    public required IMediator Mediator { get; set; }

    /// <summary>
    /// The <see cref="Core.Services.StatusMonitor"/>.
    /// </summary>
    [Inject]
    public required StatusMonitor StatusMonitor { get; set; }

    private RepeatedField<Common.Protos.Lighting.DeviceGroup> _groups = [];
    private RepeatedField<Common.Protos.Lighting.Device> _devices = [];
    private Common.Protos.Lighting.DeviceGroup? _activeGroup;
    private Common.Protos.Lighting.Device? _activeDevice;

    private bool _showHome = true;

    private StatusResponse? Status => StatusMonitor.Current;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        EventService.DevicesUpdated += OnChanged;
        StatusMonitor.StatusChanged += OnChanged;

        await UpdateGroups();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        EventService.DevicesUpdated -= OnChanged;
        StatusMonitor.StatusChanged -= OnChanged;

        GC.SuppressFinalize(this);
    }

    private static string Describe(Common.Protos.Lighting.DeviceGroup group)
    {
        return string.IsNullOrWhiteSpace(group.Vendor) ? group.Type : $"{group.Type} by {group.Vendor}";
    }

    private bool IsActive(Common.Protos.Lighting.DeviceGroup group)
    {
        return !_showHome && group.Name == _activeGroup?.Name;
    }

    private Task OpenGroup(Common.Protos.Lighting.DeviceGroup group)
    {
        _showHome = false;

        return SelectGroup(group);
    }

    private void OnChanged()
    {
        _ = InvokeAsync(async () =>
        {
            await UpdateGroups();
            StateHasChanged();
        });
    }

    private async Task UpdateGroups()
    {
        if (Status?.Engine != EngineState.Running)
        {
            _groups = [];
            _devices = [];
            _activeDevice = null;

            return;
        }

        var response = await Mediator.Send(new GetDeviceGroups.Query());

        // A failure here means the service is going away, which the status panel already reports.
        if (!response.IsSuccess(out var groups))
        {
            return;
        }

        _groups = groups;

        var group = _groups.FirstOrDefault(g => g.Name == _activeGroup?.Name) ?? _groups.FirstOrDefault();

        if (group == null)
        {
            _activeGroup = null;
            _activeDevice = null;
        }
        else
        {
            await SelectGroup(group);
        }
    }

    private async Task SelectGroup(Common.Protos.Lighting.DeviceGroup group)
    {
        var response = await Mediator.Send(new GetGroupDevices.Query(group.Name));

        if (response.IsSuccess(out var devices))
        {
            _activeGroup = group;
            _devices = devices;
            _activeDevice = _devices.FirstOrDefault(d => d.Index == _activeDevice?.Index) ?? _devices.FirstOrDefault();
        }
    }
}
