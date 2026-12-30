// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Common.Protos.Effects;
using ChromaConnect.Common.Protos.Status;
using ChromaConnect.SDK.OpenRGB;
using ChromaConnect.SDK.OpenRGB.Enums;
using ChromaConnect.Service.Data;
using Microsoft.EntityFrameworkCore;

namespace ChromaConnect.Service.Lighting.Services;

/// <summary>
/// A brand that was recognized in this PC, with its settings.
/// </summary>
/// <param name="Name">The name of the brand.</param>
/// <param name="Enabled">If the brand is turned on.</param>
/// <param name="Dangerous">If controlling it carries a hardware risk.</param>
/// <param name="IsMemory">If the brand made the memory modules.</param>
public sealed record SetupBrand(string Name, bool Enabled, bool Dangerous = false, bool IsMemory = false);

/// <summary>
/// A device that was found.
/// </summary>
/// <param name="Name">The name of the device.</param>
/// <param name="IsMemory">If it is a memory module.</param>
/// <param name="EmptyHeaders">The headers for strips and fans that are set to zero LEDs.</param>
public sealed record SetupDevice(string Name, bool IsMemory, IReadOnlyList<string> EmptyHeaders);

/// <summary>
/// Everything that decides if the lights in this PC respond.
/// </summary>
public sealed record SetupFacts
{
    /// <summary>
    /// The state of the lighting engine.
    /// </summary>
    public EngineState Engine { get; init; } = EngineState.Running;

    /// <summary>
    /// The state of the Synapse connection.
    /// </summary>
    public SynapseState Synapse { get; init; } = SynapseState.Connected;

    /// <summary>
    /// The effect that is running.
    /// </summary>
    public EffectKind Effect { get; init; } = EffectKind.Wave;

    /// <summary>
    /// If every light has been black for a while.
    /// </summary>
    public bool AllBlack { get; init; }

    /// <summary>
    /// If the driver for memory lighting is installed.
    /// </summary>
    public bool MemoryDriverInstalled { get; init; }

    /// <summary>
    /// If the lighting service has administrator rights.
    /// </summary>
    public bool HasAdministratorRights { get; init; }

    /// <summary>
    /// The brands that were recognized in this PC.
    /// </summary>
    public IReadOnlyList<SetupBrand> Brands { get; init; } = [];

    /// <summary>
    /// The devices that were found.
    /// </summary>
    public IReadOnlyList<SetupDevice> Devices { get; init; } = [];

    /// <summary>
    /// Other running apps that control lights.
    /// </summary>
    public IReadOnlyList<string> OtherApps { get; init; } = [];
}

/// <summary>
/// Works out why lights do not respond. It only looks, and never changes anything.
/// </summary>
public sealed class SetupChecker
{
    private const int BlackSamples = 10;
    private static readonly TimeSpan s_blackSampleInterval = TimeSpan.FromMilliseconds(150);

    private readonly AppDbContext _context;
    private readonly IOpenRGBService _openRGBService;
    private readonly IHardwareBrandFinder _brandFinder;
    private readonly ISetupProbe _probe;
    private readonly EffectStore _effectStore;
    private readonly LightFeed _lightFeed;

    /// <summary>
    /// Creates a <see cref="SetupChecker"/> instance.
    /// </summary>
    /// <param name="context">The <see cref="AppDbContext"/>.</param>
    /// <param name="openRGBService">The <see cref="IOpenRGBService"/>.</param>
    /// <param name="brandFinder">The <see cref="IHardwareBrandFinder"/>.</param>
    /// <param name="probe">The <see cref="ISetupProbe"/>.</param>
    /// <param name="effectStore">The <see cref="EffectStore"/>.</param>
    /// <param name="lightFeed">The <see cref="LightFeed"/>.</param>
    public SetupChecker(AppDbContext context, IOpenRGBService openRGBService, IHardwareBrandFinder brandFinder, ISetupProbe probe, EffectStore effectStore, LightFeed lightFeed)
    {
        _context = context;
        _openRGBService = openRGBService;
        _brandFinder = brandFinder;
        _probe = probe;
        _effectStore = effectStore;
        _lightFeed = lightFeed;
    }

    /// <summary>
    /// Checks this PC.
    /// </summary>
    /// <param name="status">The current status.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The findings, with the most likely reasons first.</returns>
    public async Task<IReadOnlyList<SetupFinding>> CheckAsync(StatusResponse status, CancellationToken cancellationToken)
    {
        var found = _brandFinder.Find();
        var names = found.Select(brand => brand.Name).ToList();
        var vendors = await _context.DeviceVendors.Where(vendor => names.Contains(vendor.Name)).ToDictionaryAsync(vendor => vendor.Name, cancellationToken);
        var devices = status.Engine == EngineState.Running ? await _openRGBService.GetDeviceListAsync(cancellationToken) : [];
        var effect = _effectStore.Current.Kind;

        return Explain(new()
        {
            Engine = status.Engine,
            Synapse = status.Synapse,
            Effect = effect,
            AllBlack = effect == EffectKind.Synapse && status.Synapse == SynapseState.Connected && await IsBlackAsync(cancellationToken),
            MemoryDriverInstalled = _probe.MemoryDriverInstalled,
            HasAdministratorRights = _probe.HasAdministratorRights,
            Brands = [.. found.Where(brand => vendors.ContainsKey(brand.Name)).Select(brand => new SetupBrand(brand.Name, vendors[brand.Name].Enabled, vendors[brand.Name].Dangerous, brand.IsMemory))],
            Devices = [.. devices.Select(device => new SetupDevice(
                device.Name,
                device.Type == OpenRGBDeviceType.Memory,
                [.. device.Zones.Where(zone => zone.MinimumLeds != zone.MaximumLeds && zone.LedCount == 0).Select(zone => LightingService.FriendlyZoneName(zone.Name))]))],
            OtherApps = _probe.FindOtherLightingApps()
        });
    }

    /// <summary>
    /// Turns facts into findings.
    /// </summary>
    /// <param name="facts">The <see cref="SetupFacts"/>.</param>
    /// <returns>The findings, with the most likely reasons first.</returns>
    internal static IReadOnlyList<SetupFinding> Explain(SetupFacts facts)
    {
        var findings = new List<SetupFinding>();

        if (facts.Engine != EngineState.Running)
        {
            findings.Add(ExplainEngine(facts.Engine));
        }
        else
        {
            if (facts.Devices.Count == 0)
            {
                findings.Add(Problem(
                    "No lighting devices were found",
                    "Turn on the brands of the parts in this PC and close other lighting apps, then scan again. Some models are not supported yet.",
                    SetupFix.ScanAgain));
            }
            else if (ExplainEffect(facts) is { } effect)
            {
                findings.Add(effect);
            }

            AddBrands(findings, facts);
            AddMemory(findings, facts);
            AddHeaders(findings, facts);
        }

        if (facts.OtherApps.Count > 0)
        {
            findings.Add(Hint(
                $"{Join(facts.OtherApps)} {(facts.OtherApps.Count == 1 ? "is" : "are")} also running",
                "Only one app can control a light at a time. If lights flicker, freeze or show the wrong color, close the other app completely, then scan again.",
                SetupFix.ScanAgain));
        }

        return [.. findings.OrderByDescending(finding => finding.Level)];
    }

    private static SetupFinding ExplainEngine(EngineState engine)
    {
        return engine switch
        {
            EngineState.Missing => Problem(
                "The lighting engine is missing",
                "Part of the installation was removed, often by antivirus software. Run the Chroma RGB Connect installer again to restore it."),
            EngineState.Failed => Problem(
                "The lighting engine stopped",
                "Scan again to restart it. If it keeps stopping, open the Help menu and choose Show logs in File Explorer.",
                SetupFix.ScanAgain),
            EngineState.Starting or EngineState.Running or _ => Hint(
                "Still looking for your devices",
                "This takes a few seconds. Check again when it has finished.")
        };
    }

    private static SetupFinding? ExplainEffect(SetupFacts facts)
    {
        return facts.Effect switch
        {
            EffectKind.Off => Problem(
                "The lights are turned off",
                "Choose an effect to turn them on.",
                SetupFix.UseBuiltInEffect),
            EffectKind.Synapse when facts.Synapse == SynapseState.NotInstalled => Problem(
                "Your lights follow Razer Synapse, but it is not installed",
                "Install Razer Synapse with its Chroma app, or use an effect of this app instead.",
                SetupFix.UseBuiltInEffect),
            EffectKind.Synapse when facts.Synapse != SynapseState.Connected => Problem(
                "Razer Synapse is not sending colors",
                "Open Razer Synapse and choose a quick effect, or use an effect of this app instead.",
                SetupFix.UseBuiltInEffect),
            EffectKind.Synapse when facts.AllBlack => Problem(
                "Razer Synapse is connected, but sends no light",
                "Its Studio effects only reach Razer devices and leave all other lights off. Choose a quick effect in Razer Synapse, or use an effect of this app instead.",
                SetupFix.UseBuiltInEffect),
            EffectKind.Music => Hint(
                "Your lights follow your music",
                "They stay dim while nothing plays. If they don't move with the music, check in the Windows sound settings that it plays on the default output."),
            EffectKind.Synapse or EffectKind.Static or EffectKind.Breathing or EffectKind.Spectrum or EffectKind.Wave or EffectKind.Fire or EffectKind.Starlight
                or EffectKind.Aurora or EffectKind.Ocean or EffectKind.Rain or EffectKind.Comet or EffectKind.Lightning or EffectKind.Candle or EffectKind.Heartbeat
                or EffectKind.Lava or EffectKind.ColorCycle or EffectKind.Gradient => null,
            _ => null
        };
    }

    private static void AddBrands(List<SetupFinding> findings, SetupFacts facts)
    {
        foreach (var brand in facts.Brands.Where(brand => !brand.Enabled))
        {
            var explanation = $"A part made by {brand.Name} is in this PC, but the app does not look for {brand.Name} lights while the brand is off.";

            findings.Add(brand.Dangerous
                ? Hint($"{brand.Name} is turned off", $"{explanation} It stays off by default, because controlling its lights can damage the hardware. Read the warning in Settings before you turn it on.", SetupFix.OpenBrands, brand.Name)
                : Hint($"{brand.Name} is turned off", explanation, SetupFix.TurnOnBrand, brand.Name));
        }
    }

    private static void AddMemory(List<SetupFinding> findings, SetupFacts facts)
    {
        var brands = facts.Brands.Where(brand => brand.IsMemory).ToList();

        if (brands.Count == 0 || facts.Devices.Any(device => device.IsMemory))
        {
            return;
        }

        var makers = Join([.. brands.Select(brand => brand.Name)]);

        if (!facts.MemoryDriverInstalled || !facts.HasAdministratorRights)
        {
            // Turning on the brand alone would not help, so this comes before it.
            findings.Insert(0, Hint(
                "Memory lighting is not set up",
                $"If your memory ({makers}) has lights, run the Chroma RGB Connect installer again and turn on \"Control memory lighting\". It adds {(facts.MemoryDriverInstalled ? "the administrator rights" : "the driver and the administrator rights")} that memory lights need."));
        }
        else if (brands.All(brand => brand.Enabled))
        {
            findings.Add(Hint(
                "No memory lights were found",
                $"Memory lighting is set up and {makers} is turned on. Your memory may have no lights, or its model may not be supported. Close other lighting apps and scan again to be sure.",
                SetupFix.ScanAgain));
        }
    }

    private static void AddHeaders(List<SetupFinding> findings, SetupFacts facts)
    {
        foreach (var device in facts.Devices.Where(device => device.EmptyHeaders.Count > 0))
        {
            var headers = Join(device.EmptyHeaders);
            var several = device.EmptyHeaders.Count > 1;

            findings.Add(Hint(
                $"{headers} on {device.Name} {(several ? "have" : "has")} no LED count",
                $"Fans and strips plugged into {(several ? "these headers" : "this header")} stay off while the count is 0. Open the device and enter how many LEDs they have. If nothing is plugged in, ignore this.",
                SetupFix.OpenDevice,
                device.Name));
        }
    }

    private async Task<bool> IsBlackAsync(CancellationToken cancellationToken)
    {
        // Moving effects are dark for a moment too, so look for a while before calling it black.
        for (var sample = 0; sample < BlackSamples; sample++)
        {
            if (_lightFeed.Latest.Devices.SelectMany(device => device.Colors).Any(color => color != 0))
            {
                return false;
            }

            await Task.Delay(s_blackSampleInterval, cancellationToken);
        }

        return _lightFeed.Latest.Devices.Any(device => device.Colors.Count > 0);
    }

    private static string Join(IReadOnlyList<string> names)
    {
        return names.Count < 2 ? string.Concat(names) : $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}";
    }

    private static SetupFinding Problem(string title, string explanation, SetupFix fix = SetupFix.None)
    {
        return new() { Level = SetupLevel.Problem, Title = title, Explanation = explanation, Fix = fix };
    }

    private static SetupFinding Hint(string title, string explanation, SetupFix fix = SetupFix.None, string target = "")
    {
        return new() { Level = SetupLevel.Hint, Title = title, Explanation = explanation, Fix = fix, Target = target };
    }
}
