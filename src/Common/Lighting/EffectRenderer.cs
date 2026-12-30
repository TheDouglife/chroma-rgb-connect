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
    /// The number of frequency bands that <see cref="EffectKind.Music"/> uses, from bass to treble.
    /// </summary>
    public const int MusicBands = 12;

    private const uint DefaultSecondColor = 0xFF2F9E;

    private static readonly uint[] s_aurora = [0x10FF70, 0x00E0A0, 0x2080FF, 0x9030FF];
    private static readonly uint[] s_ocean = [0x000C60, 0x0030C0, 0x0090D8, 0x30E0D0];
    private static readonly uint[] s_lava = [0x380000, 0xB00800, 0xFF3000, 0xFF9010];

    /// <summary>
    /// The effect that is used until the user picks one.
    /// </summary>
    public static Effect Default => new() { Kind = EffectKind.Synapse, Color = 0x2F6BFF, SecondColor = DefaultSecondColor, Speed = 50, Brightness = 100 };

    /// <summary>
    /// If the effect changes over time.
    /// </summary>
    /// <param name="kind">The <see cref="EffectKind"/>.</param>
    /// <returns><see langword="true"/> if it does.</returns>
    public static bool IsAnimated(EffectKind kind)
    {
        return kind is not (EffectKind.Synapse or EffectKind.Off or EffectKind.Static);
    }

    /// <summary>
    /// If the effect has a speed. Music sets its own pace.
    /// </summary>
    /// <param name="kind">The <see cref="EffectKind"/>.</param>
    /// <returns><see langword="true"/> if it does.</returns>
    public static bool UsesSpeed(EffectKind kind)
    {
        return IsAnimated(kind) && kind != EffectKind.Music;
    }

    /// <summary>
    /// If the effect uses the color that the user picked.
    /// </summary>
    /// <param name="kind">The <see cref="EffectKind"/>.</param>
    /// <returns><see langword="true"/> if it does.</returns>
    public static bool UsesColor(EffectKind kind)
    {
        return kind is EffectKind.Static or EffectKind.Breathing or EffectKind.Starlight or EffectKind.Rain or EffectKind.Comet
            or EffectKind.Lightning or EffectKind.Heartbeat || UsesSecondColor(kind);
    }

    /// <summary>
    /// If the effect uses two colors that the user picked.
    /// </summary>
    /// <param name="kind">The <see cref="EffectKind"/>.</param>
    /// <returns><see langword="true"/> if it does.</returns>
    public static bool UsesSecondColor(EffectKind kind)
    {
        return kind is EffectKind.Gradient or EffectKind.Music;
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
            SecondColor = effect.HasSecondColor ? effect.SecondColor & 0xFFFFFF : DefaultSecondColor,
            Speed = Math.Clamp(effect.Speed, 1, 100),
            Brightness = Math.Clamp(effect.Brightness, 1, 100)
        };
    }

    /// <summary>
    /// How far an effect moves in one second. Speed 50 is 1, and every 25 steps double it.
    /// </summary>
    /// <param name="effect">The <see cref="Effect"/>.</param>
    /// <returns>The number of time units in a second.</returns>
    public static double GetRate(Effect effect)
    {
        // These have the most flashes, and stay at three in a second or fewer at any speed.
        return Math.Pow(2, (effect.Speed - 50) / (effect.Kind is EffectKind.Heartbeat or EffectKind.Rain ? 70.0 : 25.0));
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
    /// <param name="music">How loud each of the <see cref="MusicBands"/> is, from 0 to 1. Empty means silence.</param>
    /// <returns>The colors, packed as 0xRRGGBB.</returns>
    public static uint[] Render(Effect effect, double time, double[] positions, int seed, ReadOnlySpan<double> music = default)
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
                EffectKind.Aurora => Scale(Aurora(time, positions[i], seed), brightness),
                EffectKind.Ocean => Scale(Ocean(time, positions[i], seed), brightness),
                EffectKind.Rain => Scale(effect.Color, brightness * Rain(time, positions[i], seed)),
                EffectKind.Comet => Scale(Glow(effect.Color, Comet(time, positions[i])), brightness),
                EffectKind.Lightning => Scale(Glow(effect.Color, Lightning(time, positions[i], seed)), brightness),
                EffectKind.Candle => Scale(Candle(time, i, seed), brightness),
                EffectKind.Heartbeat => Scale(effect.Color, brightness * Heartbeat(time)),
                EffectKind.Lava => Scale(Lava(time, positions[i], seed), brightness),
                EffectKind.ColorCycle => Scale(ColorCycle(time, positions[i]), brightness),
                EffectKind.Gradient => Scale(Mix(effect.Color, effect.SecondColor, Wave(positions[i] - (time / 8))), brightness),
                EffectKind.Music => Scale(Mix(effect.Color, effect.SecondColor, positions[i]), brightness * Loudness(music, positions[i])),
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

    private static uint Aurora(double time, double position, int seed)
    {
        // The curtains drift in opposite directions, and the light in them swells slowly.
        var shift = seed * 0.17;
        var hue = (0.6 * Wave(position + (time / 14) + shift)) + (0.4 * Wave((2 * position) - (time / 9)));
        var light = (0.6 * Wave((2 * position) + (time / 7) + shift)) + (0.4 * Wave((3 * position) - (time / 5)));

        return Scale(Mix(s_aurora, hue), 0.08 + (0.92 * light * light));
    }

    private static uint Ocean(double time, double position, int seed)
    {
        var shift = seed * 0.17;
        var swell = (0.65 * Wave(position - (time / 6) + shift)) + (0.35 * Wave((3 * position) + (time / 4)));

        // Only the highest crests have foam.
        return Mix(Mix(s_ocean, swell), 0xD0FFFF, Math.Clamp((swell - 0.82) * 4, 0, 0.7));
    }

    private static double Rain(double time, double position, int seed)
    {
        // The drops are spread evenly, so that a device with one light does not flash more than three times in a second.
        const int Drops = 4;
        const double Tail = 0.16;
        var light = 0.04;

        for (var drop = 0; drop < Drops; drop++)
        {
            var local = (time / 2.9) + ((double)drop / Drops) + Random(1, seed);
            var cycle = Math.Floor(local);
            var strength = Random(drop + ((int)cycle * 17), seed + 29);

            // Some drops are missing and the others differ, which looks less regular.
            if (strength > 0.2)
            {
                light = Math.Max(light, (0.4 + (0.6 * strength)) * Streak(((local - cycle) * (1.05 + Tail)) - 0.05 - position, 0.05, Tail));
            }
        }

        return light;
    }

    private static double Comet(double time, double position)
    {
        // The head leaves one end when it enters the other, so it circles around a fan.
        var behind = (time / 3) - position;
        behind -= Math.Floor(behind);

        return behind > 0.94 ? (behind - 0.94) / 0.06 : Math.Pow(1 - behind, 4);
    }

    private static double Lightning(double time, double position, int seed)
    {
        // At the highest speed this is still below three strikes in a second. Each one hits only a part of the lights.
        const double Pause = 2.4;
        var cycle = Math.Floor(time / Pause);
        var strike = (int)cycle;
        var since = time - (cycle * Pause) - (0.6 * Random(strike, seed + 3));

        if (since < 0 || Random(strike, seed + 5) > 0.8)
        {
            return 0.03;
        }

        var width = 0.12 + (0.14 * Random(strike, seed + 11));
        var distance = Math.Abs(position - Random(strike, seed + 13)) / width;
        var light = since < 0.12 ? since / 0.12 : Math.Exp(-(since - 0.12) / 0.3);

        // The rest is so dark at the end of a cycle that the next one starts without a jump.
        light *= Math.Clamp((1.75 - since) / 0.3, 0, 1);

        return 0.03 + (0.97 * light * Math.Exp(-distance * distance));
    }

    private static uint Candle(double time, int led, int seed)
    {
        // Unlike fire, one flame lights everything, so the LEDs of a device flicker nearly together.
        var flame = (0.5 * Noise(time * 1.3, 0, seed)) + (0.3 * Noise(time * 4, 0, seed + 3)) + (0.2 * Noise(time * 3, led, seed + 7));
        var light = 0.4 + (0.6 * flame);

        return Pack(255 * light, 118 * light * light, 22 * light * light * light);
    }

    private static double Heartbeat(double time)
    {
        var beat = time / 1.4;
        beat -= Math.Floor(beat);

        return 0.05 + (0.95 * Math.Max(Pulse(beat, 0.22), 0.65 * Pulse(beat, 0.5)));
    }

    private static double Pulse(double beat, double center)
    {
        // Rises faster than it falls.
        var distance = (beat - center) / (beat < center ? 0.1 : 0.14);

        return Math.Exp(-distance * distance);
    }

    private static uint Lava(double time, double position, int seed)
    {
        var shift = seed * 0.17;
        var heat = (0.45 * Wave(position + (time / 16) + shift)) + (0.35 * Wave((2 * position) - (time / 11))) + (0.2 * Wave((3 * position) + (time / 7) - shift));

        return Mix(s_lava, Math.Clamp((heat - 0.15) * 1.35, 0, 1));
    }

    private static uint ColorCycle(double time, double position)
    {
        // The next color runs over the lights and pushes the last one out, then stays for a moment.
        const double Edge = 0.25;
        var step = Math.Floor(time / 2.5);
        var front = Math.Min(1, ((time / 2.5) - step) / 0.7) * (1 + Edge);

        return Mix(FromHue(step / 6), FromHue((step + 1) / 6), Math.Clamp((front - position) / Edge, 0, 1));
    }

    private static double Loudness(ReadOnlySpan<double> music, double position)
    {
        // A little light stays on, so that silence does not look broken.
        const double Silence = 0.06;

        if (music.IsEmpty)
        {
            return Silence;
        }

        var place = position * (music.Length - 1);
        var band = Math.Min((int)place, music.Length - 1);
        var next = Math.Min(band + 1, music.Length - 1);
        var level = music[band] + ((music[next] - music[band]) * (place - band));

        // The bass moves all lights a little, so that every device keeps the beat.
        return Silence + ((1 - Silence) * Math.Clamp(Math.Max(level, 0.4 * music[0]), 0, 1));
    }

    private static double Streak(double behind, double front, double tail)
    {
        return behind < 0 ? Math.Max(0, 1 + (behind / front)) : Math.Pow(Math.Max(0, 1 - (behind / tail)), 2);
    }

    private static double Wave(double turns)
    {
        return 0.5 - (0.5 * Math.Cos(turns * Math.Tau));
    }

    private static uint Glow(uint color, double light)
    {
        // The brightest part turns toward white, like something too bright to have a color.
        return Scale(Mix(color, 0xFFFFFF, Math.Clamp((light - 0.7) * 2, 0, 0.6)), light);
    }

    private static uint Mix(uint[] colors, double place)
    {
        var scaled = Math.Clamp(place, 0, 1) * (colors.Length - 1);
        var index = Math.Min((int)scaled, colors.Length - 2);

        return Mix(colors[index], colors[index + 1], scaled - index);
    }

    private static uint Mix(uint from, uint to, double amount)
    {
        // Mixing the squares keeps the middle of two colors as bright as its ends.
        return Pack(MixChannel(from >> 16, to >> 16, amount), MixChannel(from >> 8, to >> 8, amount), MixChannel(from, to, amount));
    }

    private static double MixChannel(uint from, uint to, double amount)
    {
        double first = from & 0xFF;
        double second = to & 0xFF;

        return Math.Sqrt((first * first * (1 - amount)) + (second * second * amount));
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
