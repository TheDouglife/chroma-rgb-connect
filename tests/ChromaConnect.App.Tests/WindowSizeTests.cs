// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Lighting;
using ChromaConnect.App.Shell.Services;
using ChromaConnect.App.Shell.Tray;
using ChromaConnect.Common.Protos.Effects;
using System.Windows;

namespace ChromaConnect.App.Tests;

public class WindowSizeTests
{
    [Fact]
    public void TheWindowIsRemembered()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "window.json");

        try
        {
            Assert.Equal(new WindowPlacement(), WindowPlacement.Load(path));

            var placement = new WindowPlacement { Size = WindowSize.Mini, BehindOtherWindows = true }.WithPosition(WindowSize.Mini, new Point(-1200.5, 40));
            placement.Save(path);

            Assert.Equal(placement, WindowPlacement.Load(path));
            Assert.Null(placement.GetPosition(WindowSize.Small));

            File.WriteAllText(path, "{ \"Size\": 9 }");
            Assert.Equal(new WindowPlacement(), WindowPlacement.Load(path));

            File.WriteAllText(path, "not json");
            Assert.Equal(new WindowPlacement(), WindowPlacement.Load(path));
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, true);
        }
    }

    [Fact]
    public void ArrowsGoThroughEveryEffectAndStartAgain()
    {
        var kind = EffectKind.Music;
        var seen = new List<EffectKind>();

        do
        {
            seen.Add(kind);
            Assert.Equal(kind, EffectCatalog.Step(EffectCatalog.Step(kind, 1), -1));
            kind = EffectCatalog.Step(kind, 1);
        }
        while (kind != EffectKind.Music);

        Assert.Equal(Enum.GetValues<EffectKind>().Where(effect => effect != EffectKind.Off), seen.Order());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(WindowSize.Mini)]
    public void TheTrayMenuOffersTheSizes(WindowSize? size)
    {
        var item = TrayMenu.Create(null, EffectKind.Synapse, size).Single(item => item.Text == "Window");

        Assert.Equal(size != null, item.Enabled);
        Assert.Equal(Enum.GetValues<WindowSize>(), item.Children.Select(child => child.Size));
        Assert.Equal(size == null ? 0 : 1, item.Children.Count(child => child.Checked && child.Size == size));
    }

    [Fact]
    public void AWidgetGrowsWithTheTextSizeOfWindows()
    {
        Assert.Equal(new Size(330, 64), WindowSizeService.GetPageSize(WindowSize.Mini, 1));
        Assert.Equal(new Size(510, 630), WindowSizeService.GetPageSize(WindowSize.Small, 1.5));
    }
}
