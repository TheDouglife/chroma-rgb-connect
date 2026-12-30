// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Core.Services;
using ChromaConnect.App.Lighting.Queries;
using ChromaConnect.App.Lighting.Services;
using ChromaConnect.Common.Protos.Status;
using MediatR;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using System.IO;

namespace ChromaConnect.App.Lighting.Components;

/// <summary>
/// The main view: the devices with their live lights on the left, the effect on the right.
/// </summary>
public partial class DeviceGroupView : IDisposable
{
    private const int MaximumPictureSize = 1000;
    private const long MaximumPictureBytes = 8 * 1024 * 1024;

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

    private IReadOnlyList<LightGroup> _groups = [];
    private LightGroup? _active;
    private LightUnit? _activeUnit;
    private EffectPanel? _panel;
    private readonly Dictionary<string, string> _pictures = [];
    private string? _pictureMessage;

    /// <summary>
    /// The <see cref="Services.DevicePictures"/>.
    /// </summary>
    [Inject]
    public required DevicePictures DevicePictures { get; set; }

    private StatusResponse? Status => StatusMonitor.Current;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        EventService.DevicesUpdated += OnChanged;
        EventService.DeviceRequested += OnDeviceRequested;
        StatusMonitor.StatusChanged += OnChanged;

        await UpdateGroups();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        EventService.DevicesUpdated -= OnChanged;
        EventService.DeviceRequested -= OnDeviceRequested;
        StatusMonitor.StatusChanged -= OnChanged;

        GC.SuppressFinalize(this);
    }

    private static string Describe(LightGroup group)
    {
        return string.IsNullOrWhiteSpace(group.Vendor) ? group.Type : $"{group.Type} by {group.Vendor}";
    }

    private void Open(LightGroup? group)
    {
        _active = group;
        _activeUnit = group?.Units[0];
        _pictureMessage = null;
    }

    private void OnDeviceRequested(string name)
    {
        _ = InvokeAsync(() =>
        {
            if (_groups.FirstOrDefault(group => group.Name == name) is { } group)
            {
                Open(group);
                StateHasChanged();
            }
        });
    }

    private async Task ChoosePicture(InputFileChangeEventArgs e)
    {
        try
        {
            // The browser part turns any image into a small PNG file, which also keeps transparent backgrounds.
            var image = await e.File.RequestImageFileAsync("image/png", MaximumPictureSize, MaximumPictureSize);

            await using var stream = image.OpenReadStream(MaximumPictureBytes);
            await DevicePictures.SaveAsync(_active!.Name, stream);
            await LoadPicture(_active.Name);

            _pictureMessage = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JSException)
        {
            _pictureMessage = "That picture could not be used. Try a PNG or JPG file.";
        }
    }

    private void RemovePicture()
    {
        try
        {
            DevicePictures.Remove(_active!.Name);
            _pictures.Remove(_active.Name);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _pictureMessage = "The picture could not be removed. Try again.";
        }
    }

    private async Task LoadPicture(string device)
    {
        if (await DevicePictures.GetAsync(device) is { } picture)
        {
            _pictures[device] = picture;
        }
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
            Open(null);

            return;
        }

        var response = await Mediator.Send(new GetDeviceGroups.Query());

        // A failure here means the service is going away, which the panel already reports.
        if (!response.IsSuccess(out var groups))
        {
            return;
        }

        var loaded = await Task.WhenAll(groups.Select(async group => new LightGroup(group.Name, group.Type, group.Vendor, await GetUnits(group.Name))));

        // The device with the most lights comes first, because an odd number of devices gives the first one a full row.
        _groups = [.. loaded.Where(group => group.Units.Count > 0).OrderByDescending(group => group.LedCount)];

        foreach (var group in _groups.Where(group => !_pictures.ContainsKey(group.Name)))
        {
            await LoadPicture(group.Name);
        }

        var unit = _activeUnit?.Index;

        _active = _groups.FirstOrDefault(group => group.Name == _active?.Name);
        _activeUnit = _active?.Units.FirstOrDefault(u => u.Index == unit) ?? _active?.Units[0];
    }

    private async Task<IReadOnlyList<LightUnit>> GetUnits(string group)
    {
        if (!(await Mediator.Send(new GetGroupDevices.Query(group))).IsSuccess(out var devices))
        {
            return [];
        }

        return await Task.WhenAll(devices.Select(async device => new LightUnit(device.Index, device.Name, await GetZones(device.Index))));
    }

    private async Task<IReadOnlyList<LightZone>> GetZones(int device)
    {
        var zones = new List<LightZone>();

        if ((await Mediator.Send(new GetDeviceZones.Query(device))).IsSuccess(out var found))
        {
            var offset = 0;

            foreach (var zone in found.OrderBy(zone => zone.Index))
            {
                zones.Add(new(zone.Name, offset, zone.LedCount, zone.MinimumLeds != zone.MaximumLeds));
                offset += zone.LedCount;
            }
        }

        return zones;
    }
}
