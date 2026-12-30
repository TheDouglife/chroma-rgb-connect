// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Common.Lighting;
using ChromaConnect.Service.Lighting.Services;

namespace ChromaConnect.Service.Tests;

public sealed class MusicAnalyzerTests
{
    private const double FrameTime = 0.04;

    [Theory]
    [InlineData(60, 0, 1)]
    [InlineData(800, 5, 7)]
    [InlineData(10000, 10, 11)]
    public void AToneLightsItsOwnBand(double frequency, int first, int last)
    {
        var levels = Play(new(), 1, _ => 0.5, frequency)[^1];
        var strongest = Array.IndexOf(levels, levels.Max());

        Assert.InRange(strongest, first, last);
        Assert.True(levels[strongest] > 0.9);
        Assert.True(levels.Count(level => level > 0.5) <= 3);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0.01)]
    public void ABeatIsVisibleAtAnyVolume(double volume)
    {
        // 120 beats in a minute.
        var bass = Play(new(), 4, time => volume * Math.Exp(-(time % 0.5) * 12), 60).Skip(50).Select(levels => levels.Take(2).Max()).ToArray();

        Assert.True(bass.Max() > 0.7);
        Assert.True(bass.Min() < 0.5);
    }

    [Fact]
    public void LightsFadeWhenTheMusicStops()
    {
        var analyzer = new MusicAnalyzer();
        Play(analyzer, 1, _ => 0.5, 60);

        var levels = new double[EffectRenderer.MusicBands];

        for (var time = 0.0; time < 3; time += FrameTime)
        {
            levels = analyzer.GetLevels(FrameTime);
        }

        Assert.All(levels, level => Assert.InRange(level, 0, 0.01));
        Assert.All(new MusicAnalyzer().GetLevels(FrameTime), level => Assert.Equal(0, level));
    }

    private static List<double[]> Play(MusicAnalyzer analyzer, double seconds, Func<double, double> volume, double frequency)
    {
        const int FrameSamples = (int)(FrameTime * MusicAnalyzer.SampleRate);
        var levels = new List<double[]>();
        var sound = new float[FrameSamples * 2];

        for (var frame = 0; frame < seconds / FrameTime; frame++)
        {
            for (var i = 0; i < FrameSamples; i++)
            {
                var time = ((frame * FrameSamples) + i) / (double)MusicAnalyzer.SampleRate;

                sound[2 * i] = sound[(2 * i) + 1] = (float)(volume(time) * Math.Sin(time * frequency * Math.Tau));
            }

            analyzer.Add(sound);
            levels.Add(analyzer.GetLevels(FrameTime));
        }

        return levels;
    }
}
