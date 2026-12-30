// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Common.Lighting;
using ChromaConnect.Common.Protos.Effects;

namespace ChromaConnect.Service.Tests;

public sealed class EffectRendererTests
{
    private static readonly double[] s_positions = EffectRenderer.GetPositions([20, 1, 1]);

    [Fact]
    public void PositionsCoverEveryLed()
    {
        Assert.Equal(22, s_positions.Length);
        Assert.All(s_positions, position => Assert.InRange(position, 0, 1));
        Assert.NotEqual(s_positions[20], s_positions[21]);
    }

    [Fact]
    public void StaticShowsTheColorAtItsBrightness()
    {
        Assert.All(Render(EffectKind.Static, 3, 100), color => Assert.Equal(0xFF8000u, color));
        Assert.All(Render(EffectKind.Static, 3, 50), color => Assert.Equal(0x804000u, color));
        Assert.All(Render(EffectKind.Off, 3, 100), color => Assert.Equal(0u, color));
    }

    [Theory]
    [InlineData(EffectKind.Breathing)]
    [InlineData(EffectKind.Spectrum)]
    [InlineData(EffectKind.Wave)]
    [InlineData(EffectKind.Fire)]
    [InlineData(EffectKind.Starlight)]
    [InlineData(EffectKind.Aurora)]
    [InlineData(EffectKind.Ocean)]
    [InlineData(EffectKind.Rain)]
    [InlineData(EffectKind.Comet)]
    [InlineData(EffectKind.Lightning)]
    [InlineData(EffectKind.Candle)]
    [InlineData(EffectKind.Heartbeat)]
    [InlineData(EffectKind.Lava)]
    [InlineData(EffectKind.ColorCycle)]
    [InlineData(EffectKind.Gradient)]
    public void AnimatedEffectsMoveWithoutFlashing(EffectKind kind)
    {
        // Large full-screen jumps between frames can trigger photosensitive seizures, so limit the average change.
        const double FrameTime = 0.04;
        var previous = Render(kind, 0, 100);
        var moved = false;

        for (var frame = 1; frame < 1500; frame++)
        {
            var current = Render(kind, frame * FrameTime, 100);
            var change = current.Zip(previous, (a, b) => Math.Abs(Brightness(a) - Brightness(b))).Average();

            Assert.True(change < 40, $"{kind} jumps by {change} at frame {frame}.");

            moved |= !current.SequenceEqual(previous);
            previous = current;
        }

        Assert.True(moved);
    }

    [Theory]
    [InlineData(EffectKind.Lightning)]
    [InlineData(EffectKind.Heartbeat)]
    [InlineData(EffectKind.ColorCycle)]
    [InlineData(EffectKind.Rain)]
    [InlineData(EffectKind.Comet)]
    public void StrongEffectsFlashAtMostThreeTimesInASecond(EffectKind kind)
    {
        // The worst case is a single light at full speed. More than three flashes in a second can trigger seizures.
        const int FramesPerSecond = 25;
        const double Step = 25;
        var effect = new Effect { Kind = kind, Color = 0xFFFFFF, Speed = 100, Brightness = 100 };
        var rate = EffectRenderer.GetRate(effect);
        var flashes = new List<int>();
        var turn = Brightness(EffectRenderer.Render(effect, 0, [0.5], 1)[0]);
        var rising = true;

        for (var frame = 1; frame < 60 * FramesPerSecond; frame++)
        {
            var current = Brightness(EffectRenderer.Render(effect, frame * rate / FramesPerSecond, [0.5], 1)[0]);

            if (rising ? current > turn : current < turn)
            {
                turn = current;
            }
            else if (Math.Abs(current - turn) > Step)
            {
                if (rising)
                {
                    flashes.Add(frame);
                }

                rising = !rising;
                turn = current;
            }
        }

        Assert.NotEmpty(flashes);
        Assert.All(flashes, start => Assert.InRange(flashes.Count(frame => frame >= start && frame < start + FramesPerSecond), 1, 3));
    }

    [Fact]
    public void MusicLightsTheBandsThatPlay()
    {
        var effect = new Effect { Kind = EffectKind.Music, Color = 0xFF0000, SecondColor = 0x0000FF, Speed = 50, Brightness = 100 };
        double[] positions = [0, 0.5, 1];

        var silence = EffectRenderer.Render(effect, 0, positions, 1);
        var bass = EffectRenderer.Render(effect, 0, positions, 1, [1, 0, 0]);
        var treble = EffectRenderer.Render(effect, 0, positions, 1, [0, 0, 1]);

        Assert.All(silence, color => Assert.InRange(Brightness(color), 1, 20));
        Assert.Equal(0xFF0000u, bass[0]);
        Assert.True(Brightness(bass[2]) > Brightness(silence[2]));
        Assert.Equal(silence[0], treble[0]);
        Assert.Equal(0x0000FFu, treble[2]);
    }

    [Fact]
    public void EffectsFromOlderVersionsGetASecondColor()
    {
        var old = EffectRenderer.Normalize(Effect.Parser.ParseJson("""{ "kind": "EFFECT_KIND_FIRE", "color": 1, "speed": 50, "brightness": 100 }"""));

        Assert.Equal(EffectRenderer.Default.SecondColor, old.SecondColor);
        Assert.Equal(0u, EffectRenderer.Normalize(new() { SecondColor = 0 }).SecondColor);
    }

    [Fact]
    public void WaveShowsManyColorsAtOnce()
    {
        Assert.True(Render(EffectKind.Wave, 1, 100).Distinct().Count() > 15);
    }

    private static uint[] Render(EffectKind kind, double time, int brightness)
    {
        return EffectRenderer.Render(new() { Kind = kind, Color = 0xFF8000, Speed = 50, Brightness = brightness }, time, s_positions, 1);
    }

    private static double Brightness(uint color)
    {
        return (0.3 * ((color >> 16) & 0xFF)) + (0.59 * ((color >> 8) & 0xFF)) + (0.11 * (color & 0xFF));
    }
}
