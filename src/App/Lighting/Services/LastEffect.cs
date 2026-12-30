// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Common.Protos.Effects;

namespace ChromaConnect.App.Lighting.Services;

/// <summary>
/// Remembers which effect comes back when the lights are turned on again.
/// </summary>
public class LastEffect
{
    /// <summary>
    /// The last effect that was not <see cref="EffectKind.Off"/>.
    /// </summary>
    public EffectKind Kind { get; private set; } = EffectKind.Synapse;

    /// <summary>
    /// Remembers an effect. Ignores <see cref="EffectKind.Off"/>.
    /// </summary>
    /// <param name="effect">The effect that is running.</param>
    public void Remember(Effect effect)
    {
        if (effect.Kind != EffectKind.Off)
        {
            Kind = effect.Kind;
        }
    }
}
