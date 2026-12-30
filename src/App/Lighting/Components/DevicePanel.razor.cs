// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Lighting.Commands;
using ChromaConnect.App.Lighting.Queries;
using ChromaConnect.Common.Protos.Lighting;
using Google.Protobuf.Collections;
using MediatR;
using Microsoft.AspNetCore.Components;

namespace ChromaConnect.App.Lighting.Components;

/// <summary>
/// Shows the light preview, LED counts and details of one device.
/// </summary>
public partial class DevicePanel
{
    /// <summary>
    /// The index of the device.
    /// </summary>
    [Parameter, EditorRequired]
    public required int DeviceIndex { get; set; }

    /// <summary>
    /// The <see cref="IMediator"/>.
    /// </summary>
    [Inject]
    public required IMediator Mediator { get; set; }

    private RepeatedField<DeviceZone> _zones = [];
    private DeviceInfoResponse? _info;
    private string? _error;
    private readonly Dictionary<int, string> _zoneStates = [];

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        var zonesTask = Mediator.Send(new GetDeviceZones.Query(DeviceIndex));
        var infoTask = Mediator.Send(new GetDeviceInfo.Query(DeviceIndex));

        await Task.WhenAll(zonesTask, infoTask);

        var zonesResult = await zonesTask;
        var infoResult = await infoTask;

        if (zonesResult.IsSuccess(out var zones))
        {
            _zones = zones;
        }
        else if (zonesResult.IsFailure(out var error))
        {
            _error = error;
        }

        if (infoResult.IsSuccess(out var info))
        {
            _info = info;
        }
    }

    private IReadOnlyList<LightStrip> Strips
    {
        get
        {
            var strips = new List<LightStrip>();
            var offset = 0;

            foreach (var zone in _zones.OrderBy(zone => zone.Index))
            {
                strips.Add(new(zone.Name, DeviceIndex, offset, zone.LedCount));
                offset += zone.LedCount;
            }

            return strips;
        }
    }

    private static bool IsResizable(DeviceZone zone)
    {
        return zone.MinimumLeds != zone.MaximumLeds;
    }

    private static IEnumerable<(string Label, string Value)> Details(DeviceInfoResponse info)
    {
        (string, string)[] details =
        [
            ("Description", info.Description),
            ("Firmware", info.Version),
            ("Serial number", info.Serial),
            ("Connection", info.Location)
        ];

        return details.Where(detail => detail.Item2 != "N/A");
    }

    private async Task OnZoneChanged(DeviceZone zone)
    {
        // The browser only enforces the limits on its own spin buttons, not on typed values.
        zone.LedCount = Math.Clamp(zone.LedCount, zone.MinimumLeds, zone.MaximumLeds);
        _zoneStates[zone.Index] = "Applying";

        var result = await Mediator.Send(new ResizeDeviceZone.Command(DeviceIndex, zone.Index, zone.LedCount));

        _zoneStates[zone.Index] = result.IsSuccess(out _) ? "Applied" : "Not applied";
        _error = result.IsFailure(out var error) ? error : null;
    }
}
