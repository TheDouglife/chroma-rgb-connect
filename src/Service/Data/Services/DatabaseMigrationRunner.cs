// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Service.Lighting.Entities;
using ChromaConnect.Service.Lighting.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace ChromaConnect.Service.Data.Services;

/// <summary>
/// Runs startup database initialization for the configuration database.
/// </summary>
public interface IDatabaseMigrationRunner
{
    /// <summary>
    /// Runs the migration workflow.
    /// </summary>
    /// <param name="services">The service provider.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task RunAsync(IServiceProvider services, CancellationToken cancellationToken);
}

/// <summary>
/// Default implementation of <see cref="IDatabaseMigrationRunner"/>.
/// </summary>
public sealed class DatabaseMigrationRunner : IDatabaseMigrationRunner
{
    /// <inheritdoc/>
    public async Task RunAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();

        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (await context.Database.EnsureCreatedAsync(cancellationToken))
        {
            await TurnOnFoundBrandsAsync(context, services.GetService<IHardwareBrandFinder>(), cancellationToken);
        }
        else
        {
            await AddMissingDevicesAsync(context, cancellationToken);
        }

        await context.Database.ExecuteSqlRawAsync("PRAGMA journal_mode = delete;", cancellationToken);
    }

    /// <summary>
    /// Turns on the brands that are in this PC, so a new user does not have to know who made the parts.
    /// Brands that carry a hardware risk are left for the user to decide.
    /// </summary>
    private static async Task TurnOnFoundBrandsAsync(AppDbContext context, IHardwareBrandFinder? finder, CancellationToken cancellationToken)
    {
        var names = finder?.Find().Where(brand => brand.SafeToTurnOn).Select(brand => brand.Name).ToList() ?? [];

        if (names.Count > 0)
        {
            await context.DeviceVendors
                .Where(v => names.Contains(v.Name) && !v.Hidden && !v.Dangerous)
                .ExecuteUpdateAsync(p => p.SetProperty(v => v.Enabled, true), cancellationToken);
        }
    }

    /// <summary>
    /// Adds the brands and devices that this version knows about to a database made by an earlier version.
    /// The engine scans for every device that is not listed, so a gap here would ignore the user's choice of brands.
    /// </summary>
    private static async Task AddMissingDevicesAsync(AppDbContext context, CancellationToken cancellationToken)
    {
        var model = context.GetService<IDesignTimeModel>().Model;

        var vendorIds = await context.DeviceVendors.Select(v => v.Id).ToHashSetAsync(cancellationToken);

        foreach (var seed in model.FindEntityType(typeof(DeviceVendor))!.GetSeedData())
        {
            var id = (int)seed[nameof(DeviceVendor.Id)]!;

            if (!vendorIds.Contains(id))
            {
                context.DeviceVendors.Add(new()
                {
                    Id = id,
                    Name = (string)seed[nameof(DeviceVendor.Name)]!,
                    Hidden = seed[nameof(DeviceVendor.Hidden)] is true,
                    Dangerous = seed[nameof(DeviceVendor.Dangerous)] is true
                });
            }
        }

        var detectors = await context.DeviceDetectors.Select(d => d.Name).ToHashSetAsync(cancellationToken);

        foreach (var seed in model.FindEntityType(typeof(DeviceDetector))!.GetSeedData())
        {
            var name = (string)seed[nameof(DeviceDetector.Name)]!;

            if (detectors.Add(name))
            {
                context.DeviceDetectors.Add(new() { VendorId = (int)seed[nameof(DeviceDetector.VendorId)]!, Name = name });
            }
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
