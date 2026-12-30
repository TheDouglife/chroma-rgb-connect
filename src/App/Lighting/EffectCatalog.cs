// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Common.Protos.Effects;

namespace ChromaConnect.App.Lighting;

/// <summary>
/// The names of the effects, in the order that the app shows them.
/// </summary>
internal static class EffectCatalog
{
    /// <summary>
    /// The groups of effects. Music, Synapse and off are not in them.
    /// </summary>
    public static IReadOnlyList<(string Title, (EffectKind Kind, string Name)[] Options)> Groups { get; } =
    [
        ("Nature",
        [
            (EffectKind.Fire, "Fire"),
            (EffectKind.Lava, "Lava"),
            (EffectKind.Candle, "Candle"),
            (EffectKind.Lightning, "Lightning"),
            (EffectKind.Aurora, "Aurora"),
            (EffectKind.Ocean, "Ocean"),
            (EffectKind.Rain, "Rain"),
            (EffectKind.Starlight, "Starlight")
        ]),
        ("Color and motion",
        [
            (EffectKind.Wave, "Wave"),
            (EffectKind.Spectrum, "Spectrum"),
            (EffectKind.ColorCycle, "Cycle"),
            (EffectKind.Comet, "Comet"),
            (EffectKind.Heartbeat, "Heartbeat"),
            (EffectKind.Breathing, "Breathing"),
            (EffectKind.Gradient, "Gradient"),
            (EffectKind.Static, "Static")
        ])
    ];

    /// <summary>
    /// Every effect, beginning with Music and Synapse. Off is not in it.
    /// </summary>
    public static IReadOnlyList<(EffectKind Kind, string Name)> All { get; } =
    [
        (EffectKind.Music, "Music"),
        (EffectKind.Synapse, "Synapse"),
        .. Groups.SelectMany(group => group.Options)
    ];

    /// <summary>
    /// Gets the effect that comes before or after another one. The last effect is followed by the first.
    /// </summary>
    /// <param name="kind">The effect.</param>
    /// <param name="step">1 for the next effect, or -1 for the previous one.</param>
    /// <returns>The other effect.</returns>
    public static EffectKind Step(EffectKind kind, int step)
    {
        var index = All.Select(effect => effect.Kind).ToList().IndexOf(kind);

        return All[(index + step + All.Count) % All.Count].Kind;
    }
}
