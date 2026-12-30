// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Common.Protos.Effects;

namespace ChromaConnect.Common.Lighting;

/// <summary>
/// Calculates the colors of the built-in effects. The same input always gives the same colors.
/// </summary>
public static class EffectRenderer
{
    /// <summary>
    /// The effect that is used until the user picks one.
    /// </summary>
    public static Effect Default => new() { Kind = EffectKind.Synapse, Color = 0x2F6BFF, Speed = 50, Brightness = 100 };

    /// <summary>
    /// If the effect changes over time.
    /// </summary>
    /// <param name="kind">The <see cref="EffectKind"/>.</param>
    /// <returns><see langword="true"/> if it does.</returns>
    public static bool IsAnimated(EffectKind kind)
    {
        return kind is EffectKind.Breathing or EffectKind.Spectrum or EffectKind.Wave or EffectKind.Fire or EffectKind.Starlight;
    }

    /// <summary>
    /// If the effect uses the color that the user picked.
    /// </summary>
    /// <param name="kind">The <see cref="EffectKind"/>.</param>
    /// <returns><see langword="true"/> if it does.</returns>
    public static bool UsesColor(EffectKind kind)
    {
        return kind is EffectKind.Static or EffectKind.Breathing or EffectKind.Starlight;
    }

    /// <summary>
    /// Brings all values of an effect into range.
    /// </summary>
    /// <param name="effect">The <see cref="Effect"/>.</param>
    /// <returns>A valid <see cref="Effect"/>.</returns>
    public static Effect Normalize(Effect effect)
    {
        return new()
        {
            Kind = Enum.IsDefined(effect.Kind) ? effect.Kind : EffectKind.Synapse,
            Color = effect.Color & 0xFFFFFF,
            Speed = Math.Clamp(effect.Speed, 1, 100),
            Brightness = Math.Clamp(effect.Brightness, 1, 100)
        };
    }

    /// <summary>
    /// How far an effect moves in one second at a speed. Speed 50 is 1, and every 25 steps double it.
    /// </summary>
    /// <param name="speed">The speed, from 1 to 100.</param>
    /// <returns>The number of time units in a second.</returns>
    public static double GetRate(int speed)
    {
        return Math.Pow(2, (speed - 50) / 25.0);
    }

    /// <summary>
    /// Places the LEDs of a device on a line from 0 to 1. Every strip runs over the whole line, and zones with one LED share it.
    /// </summary>
    /// <param name="zoneSizes">The LED count of each zone.</param>
    /// <returns>The position of each LED.</returns>
    public static double[] GetPositions(IReadOnlyList<int> zoneSizes)
    {
        var positions = new List<double>();

        for (var zone = 0; zone < zoneSizes.Count; zone++)
        {
            for (var led = 0; led < zoneSizes[zone]; led++)
            {
                positions.Add(zoneSizes[zone] == 1 ? (double)zone / zoneSizes.Count : (double)led / zoneSizes[zone]);
            }
        }

        return [.. positions];
    }

    /// <summary>
    /// Calculates the colors of a device.
    /// </summary>
    /// <param name="effect">The <see cref="Effect"/>.</param>
    /// <param name="time">The time in units of <see cref="GetRate"/>.</param>
    /// <param name="positions">The position of each LED.</param>
    /// <param name="seed">Makes devices sparkle and flicker differently.</param>
    /// <returns>The colors, packed as 0xRRGGBB.</returns>
    public static uint[] Render(Effect effect, double time, double[] positions, int seed)
    {
        var colors = new uint[positions.Length];
        var brightness = effect.Brightness / 100.0;

        for (var i = 0; i < colors.Length; i++)
        {
            colors[i] = effect.Kind switch
            {
                EffectKind.Static => Scale(effect.Color, brightness),
                EffectKind.Breathing => Scale(effect.Color, brightness * (0.5 - (0.5 * Math.Cos(time / 4 * Math.Tau)))),
                EffectKind.Spectrum => Scale(FromHue(time / 12), brightness),
                EffectKind.Wave => Scale(FromHue(positions[i] - (time / 4)), brightness),
                EffectKind.Fire => Scale(Flame(time, i, seed), brightness),
                EffectKind.Starlight => Scale(effect.Color, brightness * Twinkle(time, i, seed)),
                EffectKind.Synapse or EffectKind.Off => 0,
                _ => 0
            };
        }

        return colors;
    }

    private static uint Flame(double time, int led, int seed)
    {
        // Two speeds of noise: the slow one moves the flame, the fast one makes it flicker.
        var heat = (0.65 * Noise(time * 3, led / 3, seed)) + (0.35 * Noise(time * 9, led, seed + 7));

        return Pack(255 * Math.Min(1, 0.35 + heat), 150 * heat * heat, 18 * heat * heat * heat);
    }

    private static double Twinkle(double time, int led, int seed)
    {
        // Each LED has its own rhythm, so stars never appear together.
        var local = (time / 3) + Random(led, seed);
        var cycle = Math.Floor(local);

        if (Random(led + 1013, seed + (int)cycle) > 0.45)
        {
            return 0;
        }

        return Math.Pow(Math.Sin((local - cycle) * Math.PI), 2);
    }

    private static double Noise(double time, int led, int seed)
    {
        var step = Math.Floor(time);
        var blend = time - step;
        blend = blend * blend * (3 - (2 * blend));

        return (Random(led + ((int)step * 131), seed) * (1 - blend)) + (Random(led + (((int)step + 1) * 131), seed) * blend);
    }

    private static double Random(int value, int seed)
    {
        unchecked
        {
            var hash = ((uint)value * 374761393u) + ((uint)seed * 668265263u);
            hash = (hash ^ (hash >> 13)) * 1274126177u;

            return (hash ^ (hash >> 16)) / (double)uint.MaxValue;
        }
    }

    /// <summary>
    /// Gets a pure color.
    /// </summary>
    /// <param name="turns">The place on the color wheel. Every whole number is red.</param>
    /// <returns>The color, packed as 0xRRGGBB.</returns>
    public static uint FromHue(double turns)
    {
        var hue = (turns - Math.Floor(turns)) * 6;

        return Pack(
            255 * Math.Clamp(Math.Abs(hue - 3) - 1, 0, 1),
            255 * Math.Clamp(2 - Math.Abs(hue - 2), 0, 1),
            255 * Math.Clamp(2 - Math.Abs(hue - 4), 0, 1));
    }

    private static uint Scale(uint color, double factor)
    {
        return Pack(((color >> 16) & 0xFF) * factor, ((color >> 8) & 0xFF) * factor, (color & 0xFF) * factor);
    }

    private static uint Pack(double red, double green, double blue)
    {
        return ((uint)Math.Round(red) << 16) | ((uint)Math.Round(green) << 8) | (uint)Math.Round(blue);
    }
}
