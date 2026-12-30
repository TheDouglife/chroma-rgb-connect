// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.SDK.OpenRGB;
using ChromaConnect.SDK.OpenRGB.Structs;
using ChromaConnect.Service.Data;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace ChromaConnect.Service.Lighting.Services;

/// <summary>
/// One header that fans or strips plug into.
/// </summary>
/// <param name="DeviceIndex">The index of the device.</param>
/// <param name="ZoneIndex">The index of the header on the device.</param>
/// <param name="Key">A name for the header that stays the same between starts.</param>
/// <param name="LedCount">The LED count that the engine uses.</param>
/// <param name="MaximumLeds">The most LEDs that the header can control.</param>
public sealed record HeaderZone(int DeviceIndex, int ZoneIndex, string Key, int LedCount, int MaximumLeds);

/// <summary>
/// Gives headers a LED count before the user enters one, so that fans and strips light up right away.
/// </summary>
/// <remarks>
/// Data only goes from the header to the LEDs, so nothing in the PC can tell how many there are.
/// </remarks>
public sealed partial class HeaderSizes : IDisposable
{
    /// <summary>
    /// The LED count of a header until the user enters one. It covers three common fans or a one meter strip. LEDs that
    /// do not exist are harmless, but LEDs past the count stay dark, so this is rather too high than too low.
    /// </summary>
    public const int DefaultLedCount = 60;

    private const string Module = "Lighting";
    private const string Name = "HeaderSizes";

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOpenRGBService _openRGBService;
    private readonly ILogger<HeaderSizes> _logger;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly HashSet<string> _filled = [];

    [LoggerMessage(0, LogLevel.Error, "Filling in the LED counts failed.", EventName = "HeaderSizesFailed")]
    private static partial void LogHeaderSizesFailed(ILogger logger, Exception ex);

    /// <summary>
    /// Creates a <see cref="HeaderSizes"/> instance.
    /// </summary>
    /// <param name="scopeFactory">The <see cref="IServiceScopeFactory"/>.</param>
    /// <param name="openRGBService">The <see cref="IOpenRGBService"/>.</param>
    /// <param name="logger">The <see cref="ILogger{TCategoryName}"/>.</param>
    public HeaderSizes(IServiceScopeFactory scopeFactory, IOpenRGBService openRGBService, ILogger<HeaderSizes> logger)
    {
        _scopeFactory = scopeFactory;
        _openRGBService = openRGBService;
        _logger = logger;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _lock.Dispose();
    }

    /// <summary>
    /// Fills in the LED count of every header that has none and that the user has not set to 0.
    /// </summary>
    /// <param name="devices">The devices that the engine found.</param>
    /// <returns>A <see cref="Task"/>.</returns>
    public async Task FillAsync(IReadOnlyList<OpenRGBDevice> devices)
    {
        try
        {
            var headers = GetHeaders(devices);

            if (!headers.Any(header => header.LedCount == 0))
            {
                return;
            }

            List<(HeaderZone Header, int LedCount)> changes;

            await _lock.WaitAsync();

            try
            {
                // Once per start, so that a header whose count the engine refuses is not tried forever.
                changes = [.. Plan(headers, await LoadAsync()).Where(change => _filled.Add(change.Header.Key))];
            }
            finally
            {
                _lock.Release();
            }

            foreach (var (header, ledCount) in changes)
            {
                await _openRGBService.ResizeZoneAsync(header.DeviceIndex, header.ZoneIndex, ledCount);
            }
        }
        catch (Exception ex)
        {
            LogHeaderSizesFailed(_logger, ex);
        }
    }

    /// <summary>
    /// Remembers the LED count that the user entered, also when it is 0.
    /// </summary>
    /// <param name="deviceIndex">The index of the device.</param>
    /// <param name="zoneIndex">The index of the header on the device.</param>
    /// <param name="ledCount">The LED count.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>A <see cref="Task"/>.</returns>
    public async Task RememberAsync(int deviceIndex, int zoneIndex, int ledCount, CancellationToken cancellationToken)
    {
        var devices = await _openRGBService.GetDeviceListAsync(cancellationToken);
        var header = GetHeaders(devices).FirstOrDefault(header => header.DeviceIndex == deviceIndex && header.ZoneIndex == zoneIndex);

        if (header == null)
        {
            return;
        }

        await _lock.WaitAsync(cancellationToken);

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var setting = await context.Settings.FirstOrDefaultAsync(s => s.Module == Module && s.Name == Name, cancellationToken);

            if (setting == null)
            {
                setting = new() { Module = Module, Name = Name };
                context.Settings.Add(setting);
            }

            var sizes = Parse(setting.StringValue);

            sizes[header.Key] = ledCount;
            setting.StringValue = JsonSerializer.Serialize(sizes);

            await context.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>
    /// Decides which headers get a LED count.
    /// </summary>
    /// <param name="headers">The headers that the engine found.</param>
    /// <param name="chosen">The LED counts that the user entered, by the key of the header.</param>
    /// <returns>The headers to change, with their new LED count.</returns>
    internal static IEnumerable<(HeaderZone Header, int LedCount)> Plan(IEnumerable<HeaderZone> headers, IReadOnlyDictionary<string, int> chosen)
    {
        return headers
            .Where(header => header.LedCount == 0)
            .Select(header => (header, Math.Min(chosen.GetValueOrDefault(header.Key, DefaultLedCount), header.MaximumLeds)))
            .Where(change => change.Item2 > 0);
    }

    /// <summary>
    /// Reads saved LED counts.
    /// </summary>
    /// <param name="value">The saved text.</param>
    /// <returns>The LED counts by the key of the header.</returns>
    internal static Dictionary<string, int> Parse(string? value)
    {
        try
        {
            return string.IsNullOrEmpty(value) ? [] : JsonSerializer.Deserialize<Dictionary<string, int>>(value) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static List<HeaderZone> GetHeaders(IReadOnlyList<OpenRGBDevice> devices)
    {
        return [.. devices.SelectMany(device => device.Zones
            .Where(zone => zone.MinimumLeds == 0 && zone.MaximumLeds > 0)
            .Select(zone => new HeaderZone(device.Index, zone.Index, $"{device.Name}/{zone.Index}/{zone.Name}", zone.LedCount, zone.MaximumLeds)))];
    }

    private async Task<Dictionary<string, int>> LoadAsync()
    {
        await using var scope = _scopeFactory.CreateAsyncScope();

        return Parse(await scope.ServiceProvider.GetRequiredService<AppDbContext>().Settings
            .Where(s => s.Module == Module && s.Name == Name)
            .Select(s => s.StringValue)
            .FirstOrDefaultAsync());
    }
}
