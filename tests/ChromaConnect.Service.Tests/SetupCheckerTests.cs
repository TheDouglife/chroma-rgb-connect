// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Common.Protos.Effects;
using ChromaConnect.Common.Protos.Status;
using ChromaConnect.Service.Lighting.Services;

namespace ChromaConnect.Service.Tests;

public sealed class SetupCheckerTests
{
    private static readonly SetupFacts s_healthy = new()
    {
        MemoryDriverInstalled = true,
        HasAdministratorRights = true,
        Brands = [new("Gigabyte", true), new("Corsair", true, IsMemory: true)],
        Devices = [new("Gigabyte B660", false, []), new("Corsair Vengeance", true, [])]
    };

    [Fact]
    public void HealthySetupHasNoFindings()
    {
        Assert.Empty(SetupChecker.Explain(s_healthy));
        Assert.Empty(SetupChecker.Explain(s_healthy with { Effect = EffectKind.Synapse }));
    }

    [Fact]
    public void MemoryNeedsTheInstallerFirstAndThenItsBrand()
    {
        var facts = s_healthy with
        {
            MemoryDriverInstalled = false,
            HasAdministratorRights = false,
            Brands = [new("Gigabyte", true), new("Corsair", false, IsMemory: true)],
            Devices = [new("Gigabyte B660", false, [])]
        };

        var before = SetupChecker.Explain(facts);

        Assert.Equal(["Memory lighting is not set up", "Corsair is turned off"], before.Select(finding => finding.Title));
        Assert.Contains("the driver and the administrator rights", before[0].Explanation);

        var after = Assert.Single(SetupChecker.Explain(facts with { MemoryDriverInstalled = true, HasAdministratorRights = true }));

        Assert.Equal((SetupFix.TurnOnBrand, "Corsair"), (after.Fix, after.Target));

        var on = Assert.Single(SetupChecker.Explain(s_healthy with { Devices = facts.Devices }));

        Assert.Equal("No memory lights were found", on.Title);
    }

    [Theory]
    [InlineData(EffectKind.Off, SynapseState.Connected, false, "The lights are turned off")]
    [InlineData(EffectKind.Synapse, SynapseState.NotInstalled, false, "Your lights follow Razer Synapse, but it is not installed")]
    [InlineData(EffectKind.Synapse, SynapseState.Waiting, false, "Razer Synapse is not sending colors")]
    [InlineData(EffectKind.Synapse, SynapseState.Connected, true, "Razer Synapse is connected, but sends no light")]
    public void DarkEffectsAreExplained(EffectKind effect, SynapseState synapse, bool black, string expected)
    {
        var finding = Assert.Single(SetupChecker.Explain(s_healthy with { Effect = effect, Synapse = synapse, AllBlack = black }));

        Assert.Equal((expected, SetupLevel.Problem, SetupFix.UseBuiltInEffect), (finding.Title, finding.Level, finding.Fix));
    }

    [Fact]
    public void EmptyHeadersLeadToTheirDevice()
    {
        var finding = Assert.Single(SetupChecker.Explain(s_healthy with { Devices = [new("Gigabyte B660", false, ["D_LED1", "D_LED2"]), s_healthy.Devices[1]] }));

        Assert.Equal("D_LED1 and D_LED2 on Gigabyte B660 have no LED count", finding.Title);
        Assert.Equal((SetupFix.OpenDevice, "Gigabyte B660"), (finding.Fix, finding.Target));
    }

    [Fact]
    public void RiskyBrandsAreNeverTurnedOnDirectly()
    {
        var finding = Assert.Single(SetupChecker.Explain(s_healthy with { Brands = [new("MSI", false, Dangerous: true)] }));

        Assert.Equal(SetupFix.OpenBrands, finding.Fix);
    }

    [Fact]
    public void ProblemsComeBeforeHints()
    {
        var findings = SetupChecker.Explain(new() { Brands = [new("ASUS", false)], OtherApps = ["Corsair iCUE", "SignalRGB"] });

        Assert.Equal(["No lighting devices were found", "ASUS is turned off", "Corsair iCUE and SignalRGB are also running"], findings.Select(finding => finding.Title));
    }

    [Theory]
    [InlineData(EngineState.Missing, "The lighting engine is missing")]
    [InlineData(EngineState.Failed, "The lighting engine stopped")]
    [InlineData(EngineState.Starting, "Still looking for your devices")]
    public void WithoutTheEngineNothingElseIsGuessed(EngineState engine, string expected)
    {
        var finding = Assert.Single(SetupChecker.Explain(s_healthy with { Engine = engine, Effect = EffectKind.Off, Devices = [] }));

        Assert.Equal(expected, finding.Title);
    }

    [Fact]
    public void OnlyOtherLightingAppsAreNamed()
    {
        Assert.Equal(["Corsair iCUE", "SignalRGB"], SetupProbe.NameLightingApps(["signalrgb", "explorer", "iCUE", "iCUE", "ChromaConnect.OpenRGB"]));
    }
}
