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
