// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Service.Lighting.Services;

namespace ChromaConnect.Service.Tests;

public class HeaderSizesTests
{
    private static HeaderZone Header(string key, int ledCount = 0, int maximumLeds = 1024)
    {
        return new(0, 0, key, ledCount, maximumLeds);
    }

    [Fact]
    public void NewHeadersGetTheDefaultWithinTheirLimit()
    {
        var changes = HeaderSizes.Plan([Header("a"), Header("b", maximumLeds: 40)], new Dictionary<string, int>());

        Assert.Equal([HeaderSizes.DefaultLedCount, 40], changes.Select(change => change.LedCount));
    }

    [Fact]
    public void HeadersWithACountStayAsTheyAre()
    {
        Assert.Empty(HeaderSizes.Plan([Header("a", ledCount: 30)], new Dictionary<string, int>()));
    }

    [Fact]
    public void TheCountThatTheUserEnteredWins()
    {
        var changes = HeaderSizes.Plan([Header("off"), Header("fans")], new Dictionary<string, int> { ["off"] = 0, ["fans"] = 24 });

        var (header, ledCount) = Assert.Single(changes);

        Assert.Equal("fans", header.Key);
        Assert.Equal(24, ledCount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    public void DamagedSettingsAreIgnored(string? value)
    {
        Assert.Empty(HeaderSizes.Parse(value));
    }
}
