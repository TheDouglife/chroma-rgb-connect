// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Common.Lighting;
using NAudio.Dsp;

namespace ChromaConnect.Service.Lighting.Services;

/// <summary>
/// Turns sound into how loud each frequency band is, from bass to treble. It keeps only the last moment of sound, in memory.
/// </summary>
public sealed class MusicAnalyzer
{
    /// <summary>
    /// The number of samples in a second that <see cref="Add"/> expects.
    /// </summary>
    public const int SampleRate = 48000;

    private const int WindowExponent = 11;
    private const int WindowLength = 1 << WindowExponent;
    private const double LowestFrequency = 40;
    private const double HighestFrequency = 14000;

    // Windows sends nothing at all while no app plays sound, and normal packets are about 10 ms apart.
    private const double SilenceSeconds = 0.15;

    // How many decibels below the loudest recent moment a band goes dark.
    private const double Range = 22;
    private const double QuietestPeak = -75;
    private const double PeakFallPerSecond = 4;
    private const double AttackSeconds = 0.05;
    private const double ReleaseSeconds = 0.35;

    private readonly Lock _lock = new();
    private readonly float[] _samples = new float[WindowLength];
    private readonly Complex[] _window = new Complex[WindowLength];
    private readonly double[] _peaks = new double[EffectRenderer.MusicBands];
    private readonly double[] _levels = new double[EffectRenderer.MusicBands];
    private int _next;
    private double _secondsWithoutSound = double.MaxValue;

    /// <summary>
    /// Creates a <see cref="MusicAnalyzer"/> instance.
    /// </summary>
    public MusicAnalyzer()
    {
        Array.Fill(_peaks, QuietestPeak);
    }

    /// <summary>
    /// Adds sound.
    /// </summary>
    /// <param name="samples">Samples from -1 to 1, one for the left and one for the right side in turn.</param>
    public void Add(ReadOnlySpan<float> samples)
    {
        lock (_lock)
        {
            for (var i = 0; i + 1 < samples.Length; i += 2)
            {
                _samples[_next] = (samples[i] + samples[i + 1]) / 2;
                _next = (_next + 1) % WindowLength;
            }

            _secondsWithoutSound = 0;
        }
    }

    /// <summary>
    /// Gets how loud each band is, compared with the last seconds, so that it works at any volume.
    /// </summary>
    /// <param name="elapsedSeconds">The time since the last call.</param>
    /// <returns>A value from 0 to 1 for each of the <see cref="EffectRenderer.MusicBands"/>.</returns>
    public double[] GetLevels(double elapsedSeconds)
    {
        lock (_lock)
        {
            _secondsWithoutSound += elapsedSeconds;

            Span<double> loudness = stackalloc double[EffectRenderer.MusicBands];
            loudness.Fill(double.NegativeInfinity);

            if (_secondsWithoutSound < SilenceSeconds)
            {
                Measure(loudness);
            }

            for (var band = 0; band < loudness.Length; band++)
            {
                _peaks[band] = Math.Max(QuietestPeak, Math.Max(loudness[band], _peaks[band] - (PeakFallPerSecond * elapsedSeconds)));
            }

            // A band that is far quieter than the rest is noise, so it must not get as bright as the rest.
            var loudest = _peaks.Max();

            for (var band = 0; band < loudness.Length; band++)
            {
                var peak = Math.Max(_peaks[band], loudest - 35);
                var target = Math.Pow(Math.Clamp((loudness[band] - peak + Range) / Range, 0, 1), 1.6);
                var seconds = target > _levels[band] ? AttackSeconds : ReleaseSeconds;

                // Moving there smoothly also keeps fast music from flashing hard.
                _levels[band] += (target - _levels[band]) * (1 - Math.Exp(-elapsedSeconds / seconds));
            }

            return [.. _levels];
        }
    }

    private void Measure(Span<double> loudness)
    {
        for (var i = 0; i < WindowLength; i++)
        {
            _window[i].X = (float)(_samples[(_next + i) % WindowLength] * FastFourierTransform.HannWindow(i, WindowLength));
            _window[i].Y = 0;
        }

        FastFourierTransform.FFT(true, WindowExponent, _window);

        for (var band = 0; band < loudness.Length; band++)
        {
            var first = GetBin(band);
            var last = Math.Max(first + 1, GetBin(band + 1));
            var power = 0.0;

            for (var bin = first; bin < last; bin++)
            {
                power += (_window[bin].X * _window[bin].X) + (_window[bin].Y * _window[bin].Y);
            }

            loudness[band] = 10 * Math.Log10(power);
        }
    }

    private static int GetBin(int band)
    {
        var frequency = LowestFrequency * Math.Pow(HighestFrequency / LowestFrequency, (double)band / EffectRenderer.MusicBands);

        return (int)Math.Round(frequency * WindowLength / SampleRate);
    }
}
