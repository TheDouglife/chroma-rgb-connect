// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Lighting.Services;
using ChromaConnect.App.Shell.Services;
using ChromaConnect.App.Shell.Tray;
using ChromaConnect.Common.Protos.Effects;
using System.Runtime.CompilerServices;

namespace ChromaConnect.App.Tests;

public class TrayTests
{
    private static TrayMenuItem Find(IEnumerable<TrayMenuItem> items, string text)
    {
        return items.Single(item => item.Text == text);
    }

    [Fact]
    public void NotifyIconDataHasTheSizeThatWindowsExpects()
    {
        Assert.Equal(976, Unsafe.SizeOf<TrayIcon.NotifyIconData>());
    }

    [Fact]
    public void EveryEffectIsInTheMenuOnce()
    {
        var items = Find(TrayMenu.Create(new Effect { Kind = EffectKind.Fire }, EffectKind.Fire, WindowSize.Full), "Effect").Children;
        var kinds = items.Where(item => item.Effect != null).Select(item => item.Effect!.Kind);

        Assert.Equal(Enum.GetValues<EffectKind>().Where(kind => kind != EffectKind.Off), kinds.Order());
        Assert.Equal("Fire", Assert.Single(items, item => item.Checked).Text);
    }

    [Fact]
    public void ChoosingAnEffectKeepsItsSettings()
    {
        var effect = new Effect { Kind = EffectKind.Fire, Color = 0x123456, Speed = 30, Brightness = 75, SecondColor = 0x654321 };
        var items = TrayMenu.Create(effect, EffectKind.Fire, WindowSize.Full);
        var expected = effect.Clone();
        expected.Kind = EffectKind.Rain;

        Assert.Equal(expected, Find(Find(items, "Effect").Children, "Rain").Effect);
        Assert.Equal(25, Find(Find(items, "Brightness").Children, "25%").Effect!.Brightness);
        Assert.True(Find(Find(items, "Brightness").Children, "75%").Checked);
        Assert.Equal(EffectKind.Fire, effect.Kind);
    }

    [Fact]
    public void LightsComeBackWithTheLastEffect()
    {
        var last = new LastEffect();
        last.Remember(new Effect { Kind = EffectKind.Ocean });

        var on = Find(TrayMenu.Create(new Effect { Kind = EffectKind.Ocean }, last.Kind, WindowSize.Full), "Lights on");
        Assert.True(on.Checked);
        Assert.Equal(EffectKind.Off, on.Effect!.Kind);

        last.Remember(on.Effect);

        var items = TrayMenu.Create(on.Effect, last.Kind, WindowSize.Full);
        var off = Find(items, "Lights on");
        Assert.False(off.Checked);
        Assert.Equal(EffectKind.Ocean, off.Effect!.Kind);
        Assert.False(Find(items, "Brightness").Enabled);
    }

    [Fact]
    public void LightsCannotBeChangedWithoutTheService()
    {
        var items = TrayMenu.Create(null, EffectKind.Synapse, WindowSize.Full);

        Assert.All(["Lights on", "Effect", "Brightness"], text => Assert.False(Find(items, text).Enabled));
        Assert.All(["Open Chroma RGB Connect", "Settings", "Exit"], text => Assert.True(Find(items, text).Enabled));
    }
}
