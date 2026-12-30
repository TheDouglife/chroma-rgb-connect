// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace ChromaConnect.Service.Lighting.Services;

/// <summary>
/// A brand that was recognized in this PC.
/// </summary>
/// <param name="Name">The name of the brand, as in the list of vendors.</param>
/// <param name="SafeToTurnOn">If it can be turned on without asking. Memory is only suggested, because its lighting shares a bus with other parts.</param>
/// <param name="IsMemory">If the brand made the memory modules.</param>
public sealed record HardwareBrand(string Name, bool SafeToTurnOn, bool IsMemory = false);

/// <summary>
/// Recognizes the brands of the hardware in this PC.
/// </summary>
public interface IHardwareBrandFinder
{
    /// <summary>
    /// Finds the brands in this PC.
    /// </summary>
    /// <returns>The brands, without duplicates.</returns>
    IReadOnlyList<HardwareBrand> Find();
}

/// <summary>
/// Recognizes brands by the ids and names that Windows already knows, without talking to the hardware.
/// </summary>
public sealed partial class HardwareBrandFinder : IHardwareBrandFinder
{
    private const uint RawSmbios = 0x52534D42;
    private const uint FilterEnumerator = 0x1;
    private const uint FilterPresent = 0x100;
    private const uint FilterClass = 0x200;
    private const string DisplayAdapters = "{4d36e968-e325-11ce-bfc1-08002be10318}";

    // The company that built the graphics card, which is not the one that made its chip.
    private static readonly Dictionary<int, string> s_cardVendors = new()
    {
        [0x1002] = "AMD",
        [0x1025] = "Acer",
        [0x1028] = "Dell",
        [0x103C] = "HP",
        [0x1043] = "ASUS",
        [0x10B0] = "Gainward",
        [0x10DE] = "NVIDIA",
        [0x1458] = "Gigabyte",
        [0x1462] = "MSI",
        [0x148C] = "PowerColor",
        [0x1569] = "Palit",
        [0x174B] = "Sapphire",
        [0x17AA] = "Lenovo",
        [0x1849] = "ASRock",
        [0x196E] = "PNY",
        [0x19DA] = "ZOTAC",
        [0x1B4C] = "GALAX",
        [0x1DA2] = "Sapphire",
        [0x3842] = "EVGA",
        [0x7377] = "Colorful",
        [0x8086] = "Intel"
    };

    // Elgato is left out on purpose. The engine replaces the button pictures of a Stream Deck with plain colors, so that
    // brand must only be turned on by hand.
    private static readonly Dictionary<int, string> s_usbVendors = new()
    {
        [0x041E] = "Creative",
        [0x044F] = "Thrustmaster",
        [0x046A] = "Cherry",
        [0x046D] = "Logitech",
        [0x054C] = "Sony",
        [0x0951] = "HyperX",
        [0x0B05] = "ASUS",
        [0x0CF2] = "Lian Li",
        [0x1038] = "SteelSeries",
        [0x10F5] = "Turtle Beach",
        [0x1462] = "MSI",
        [0x17EF] = "Lenovo",
        [0x187C] = "Alienware",
        [0x1B1C] = "Corsair",
        [0x1E71] = "NZXT",
        [0x1E7D] = "Roccat",
        [0x2516] = "Cooler Master",
        [0x264A] = "Thermaltake",
        [0x26CE] = "ASRock",
        [0x28DE] = "Valve",
        [0x31E3] = "Wooting",
        [0x3434] = "Keychron",
        [0x3842] = "EVGA"
    };

    private static readonly (string Text, string Brand)[] s_boardMakers =
    [
        ("Gigabyte", "Gigabyte"),
        ("ASUS", "ASUS"),
        ("Micro-Star", "MSI"),
        ("ASRock", "ASRock"),
        ("EVGA", "EVGA"),
        ("NZXT", "NZXT"),
        ("Colorful", "Colorful"),
        ("JGINYUE", "JGINYUE"),
        ("Alienware", "Alienware"),
        ("Dell", "Dell"),
        ("Hewlett", "HP"),
        ("Lenovo", "Lenovo"),
        ("Acer", "Acer")
    ];

    private static readonly (string Text, string Brand)[] s_memoryMakers =
    [
        ("Corsair", "Corsair"),
        ("Kingston", "Kingston"),
        ("Crucial", "Crucial"),
        ("Patriot", "Patriot"),
        ("Thermaltake", "Thermaltake"),
        ("G.Skill", "ENE DRAM"),
        ("G Skill", "ENE DRAM"),
        ("A-DATA", "ENE DRAM"),
        ("ADATA", "ENE DRAM"),
        ("Team", "ENE DRAM")
    ];

    private readonly Lazy<IReadOnlyList<HardwareBrand>> _brands = new(() => OperatingSystem.IsWindows()
        ? Recognize(ReadSmbios(), ReadDeviceIds(DisplayAdapters, FilterClass), ReadDeviceIds("USB", FilterEnumerator))
        : []);

    /// <summary>
    /// The names of all brands that can be recognized.
    /// </summary>
    internal static IEnumerable<string> KnownBrands => s_cardVendors.Values
        .Concat(s_usbVendors.Values)
        .Concat(s_boardMakers.Select(maker => maker.Brand))
        .Concat(s_memoryMakers.Select(maker => maker.Brand))
        .Distinct();

    /// <inheritdoc/>
    public IReadOnlyList<HardwareBrand> Find()
    {
        return _brands.Value;
    }

    /// <summary>
    /// Turns what Windows reports into brands.
    /// </summary>
    /// <param name="smbios">The raw SMBIOS table, including the header that Windows adds.</param>
    /// <param name="graphicsCards">The device ids of the graphics cards.</param>
    /// <param name="usbDevices">The device ids of the USB devices.</param>
    /// <returns>The brands, without duplicates.</returns>
    internal static IReadOnlyList<HardwareBrand> Recognize(ReadOnlySpan<byte> smbios, IEnumerable<string> graphicsCards, IEnumerable<string> usbDevices)
    {
        var brands = new Dictionary<string, HardwareBrand>();

        foreach (var (isMemory, maker) in ReadMakers(smbios))
        {
            foreach (var (text, brand) in isMemory ? s_memoryMakers : s_boardMakers)
            {
                if (maker.StartsWith(text, StringComparison.OrdinalIgnoreCase))
                {
                    Add(brand, !isMemory, isMemory);
                }
            }
        }

        foreach (var id in graphicsCards)
        {
            // PCI\VEN_10DE&DEV_2504&SUBSYS_40741458&REV_A1: the last four digits of SUBSYS are the company.
            if (TryReadHex(id, "&SUBSYS_", 4, out var vendor) && s_cardVendors.TryGetValue(vendor, out var brand))
            {
                Add(brand, true);
            }
        }

        foreach (var id in usbDevices)
        {
            if (TryReadHex(id, @"USB\VID_", 0, out var vendor) && s_usbVendors.TryGetValue(vendor, out var brand))
            {
                Add(brand, true);
            }
        }

        return [.. brands.Values];

        void Add(string brand, bool safe, bool memory = false)
        {
            var known = brands.GetValueOrDefault(brand);

            brands[brand] = new(brand, safe || known?.SafeToTurnOn == true, memory || known?.IsMemory == true);
        }
    }

    private static bool TryReadHex(string id, string marker, int skip, out int value)
    {
        value = 0;

        var start = id.IndexOf(marker, StringComparison.OrdinalIgnoreCase);

        if (start < 0 || start + marker.Length + skip + 4 > id.Length)
        {
            return false;
        }

        return int.TryParse(id.AsSpan(start + marker.Length + skip, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>
    /// Reads the makers of the motherboard (structure type 2) and the memory modules (type 17).
    /// </summary>
    private static List<(bool IsMemory, string Maker)> ReadMakers(ReadOnlySpan<byte> smbios)
    {
        const int WindowsHeader = 8;

        var makers = new List<(bool, string)>();

        if (smbios.Length <= WindowsHeader)
        {
            return makers;
        }

        var table = smbios[WindowsHeader..];

        while (table.Length >= 4)
        {
            var type = table[0];
            int length = table[1];

            if (length < 4 || length > table.Length)
            {
                break;
            }

            var strings = table[length..];
            var end = strings.IndexOf("\0\0"u8);

            if (end < 0)
            {
                break;
            }

            var makerOffset = type switch { 2 => 0x04, 17 => 0x17, _ => 0 };

            if (makerOffset > 0 && makerOffset < length && table[makerOffset] > 0)
            {
                var texts = Encoding.ASCII.GetString(strings[..end]).Split('\0');
                var index = table[makerOffset] - 1;

                if (index < texts.Length)
                {
                    makers.Add((type == 17, texts[index].Trim()));
                }
            }

            table = strings[(end + 2)..];
        }

        return makers;
    }

    private static byte[] ReadSmbios()
    {
        var size = GetSystemFirmwareTable(RawSmbios, 0, null, 0);

        if (size == 0)
        {
            return [];
        }

        var buffer = new byte[size];

        return GetSystemFirmwareTable(RawSmbios, 0, buffer, size) == size ? buffer : [];
    }

    private static string[] ReadDeviceIds(string filter, uint filterType)
    {
        var flags = filterType | FilterPresent;

        if (CM_Get_Device_ID_List_Size(out var length, filter, flags) != 0 || length == 0)
        {
            return [];
        }

        var buffer = new char[length];

        return CM_Get_Device_ID_List(filter, buffer, length, flags) == 0
            ? new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries)
            : [];
    }

    [LibraryImport("kernel32.dll")]
    private static partial uint GetSystemFirmwareTable(uint provider, uint table, [Out] byte[]? buffer, uint size);

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_ID_List_SizeW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint CM_Get_Device_ID_List_Size(out uint length, string filter, uint flags);

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_ID_ListW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint CM_Get_Device_ID_List(string filter, [Out] char[] buffer, uint length, uint flags);
}
