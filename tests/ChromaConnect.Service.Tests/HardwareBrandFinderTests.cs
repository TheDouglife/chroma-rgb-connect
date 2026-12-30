// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Service.Data;
using ChromaConnect.Service.Data.Services;
using ChromaConnect.Service.Lighting.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Text;

namespace ChromaConnect.Service.Tests;

public sealed class HardwareBrandFinderTests
{
    [Fact]
    public void RecognizesBoardCardMemoryAndUsb()
    {
        var brands = HardwareBrandFinder.Recognize(
            Smbios((2, 0x04, "Gigabyte Technology Co., Ltd."), (17, 0x17, "Kingston"), (17, 0x17, "Kingston")),
            [@"PCI\VEN_10DE&DEV_2504&SUBSYS_40741458&REV_A1\4&2283F625&0&0008"],
            [@"USB\ROOT_HUB30\4&1", @"USB\VID_1B1C&PID_1B2D\5&2"]);

        Assert.Equal([new("Gigabyte", true), new("Kingston", false, true), new("Corsair", true)], brands);
    }

    [Fact]
    public void AStreamDeckDoesNotTurnOnItsBrand()
    {
        Assert.Empty(HardwareBrandFinder.Recognize([], [], [@"USB\VID_0FD9&PID_0080\A00SA3232MA4T2"]));
    }

    [Fact]
    public void IgnoresDamagedInput()
    {
        var table = Smbios((2, 0x04, "ASUSTeK COMPUTER INC."));

        for (var length = 0; length < table.Length; length++)
        {
            Assert.Empty(HardwareBrandFinder.Recognize(table.AsSpan(0, length), [@"PCI\VEN_10DE&SUBSYS_40"], [@"USB\VID_ZZZZ"]));
        }
    }

    [Fact]
    public async Task NewDatabaseTurnsOnFoundBrandsButNotRiskyOnesOrMemory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"chroma-brands-{Guid.NewGuid():N}.db");

        try
        {
            await using var services = new ServiceCollection()
                .AddDbContext<AppDbContext>(options => options.UseSqlite($"Data Source={path};Pooling=False"))
                .AddSingleton<IHardwareBrandFinder>(new FakeFinder())
                .BuildServiceProvider();

            await new DatabaseMigrationRunner().RunAsync(services, CancellationToken.None);

            await using var scope = services.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            Assert.Equal(["Gigabyte"], await context.DeviceVendors.Where(v => v.Enabled).Select(v => v.Name).ToListAsync());

            var names = await context.DeviceVendors.Where(v => !v.Hidden || v.Name == "ENE DRAM").Select(v => v.Name).ToListAsync();
            Assert.Empty(HardwareBrandFinder.KnownBrands.Except(names));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("Name for Led 1", "LED 1")]
    [InlineData("D_LED1", "D_LED1")]
    public void PlaceholderZoneNamesAreReadable(string name, string expected)
    {
        Assert.Equal(expected, LightingService.FriendlyZoneName(name));
    }

    private static byte[] Smbios(params (byte Type, int MakerOffset, string Maker)[] structures)
    {
        var bytes = new List<byte>(new byte[8]);

        foreach (var (type, makerOffset, maker) in structures)
        {
            var body = new byte[makerOffset + 4];
            body[0] = type;
            body[1] = (byte)body.Length;
            body[makerOffset] = 2;

            bytes.AddRange(body);
            bytes.AddRange(Encoding.ASCII.GetBytes($"First\0{maker}\0\0"));
        }

        return [.. bytes];
    }

    private sealed class FakeFinder : IHardwareBrandFinder
    {
        public IReadOnlyList<HardwareBrand> Find()
        {
            return [new("Gigabyte", true), new("MSI", true), new("Kingston", false)];
        }
    }
}
