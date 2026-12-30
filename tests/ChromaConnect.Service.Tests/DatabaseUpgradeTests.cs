// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Service.Data;
using ChromaConnect.Service.Data.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ChromaConnect.Service.Tests;

public sealed class DatabaseUpgradeTests
{
    [Fact]
    public async Task ExistingDatabaseGetsNewDevicesAndKeepsChoices()
    {
        var path = Path.Combine(Path.GetTempPath(), $"chroma-upgrade-{Guid.NewGuid():N}.db");

        try
        {
            await using var services = new ServiceCollection()
                .AddDbContext<AppDbContext>(options => options.UseSqlite($"Data Source={path};Pooling=False"))
                .BuildServiceProvider();

            var runner = new DatabaseMigrationRunner();
            await runner.RunAsync(services, CancellationToken.None);

            int expectedVendors, expectedDetectors;

            await using (var scope = services.CreateAsyncScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                expectedVendors = await context.DeviceVendors.CountAsync();
                expectedDetectors = await context.DeviceDetectors.CountAsync();

                // Turn it into a database from before OpenRGB 1.1, with one brand chosen by the user.
                await context.DeviceDetectors.Where(d => d.VendorId > 102 || d.Name.Contains("RTX 50")).ExecuteDeleteAsync();
                await context.DeviceVendors.Where(v => v.Id > 102).ExecuteDeleteAsync();
                await context.DeviceVendors.Where(v => v.Name == "ASUS").ExecuteUpdateAsync(s => s.SetProperty(v => v.Enabled, true));

                Assert.True(await context.DeviceDetectors.CountAsync() < expectedDetectors);
            }

            await runner.RunAsync(services, CancellationToken.None);

            await using (var scope = services.CreateAsyncScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                Assert.Equal(expectedVendors, await context.DeviceVendors.CountAsync());
                Assert.Equal(expectedDetectors, await context.DeviceDetectors.CountAsync());
                Assert.Equal(["ASUS"], await context.DeviceVendors.Where(v => v.Enabled).Select(v => v.Name).ToListAsync());
            }
        }
        finally
        {
            File.Delete(path);
        }
    }
}
