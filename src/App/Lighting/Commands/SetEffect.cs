// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Core.Mediator;
using ChromaConnect.Common.Protos.Effects;

namespace ChromaConnect.App.Lighting.Commands;

/// <summary>
/// Changes the effect.
/// </summary>
public class SetEffect
{
    /// <summary>
    /// Changes the effect.
    /// </summary>
    /// <param name="Effect">The <see cref="Common.Protos.Effects.Effect"/>.</param>
    public record struct Command(Effect Effect) : ICommand;

    /// <summary>
    /// Handles changing the effect.
    /// </summary>
    public class Handler : ICommandHandler<Command>
    {
        private readonly EffectsGrpc.EffectsGrpcClient _effectsClient;

        /// <summary>
        /// Creates a <see cref="Handler"/> instance.
        /// </summary>
        /// <param name="effectsClient">The <see cref="EffectsGrpc.EffectsGrpcClient"/>.</param>
        public Handler(EffectsGrpc.EffectsGrpcClient effectsClient)
        {
            _effectsClient = effectsClient;
        }

        /// <inheritdoc/>
        public async Task<Result<int, string>> Handle(Command request, CancellationToken cancellationToken)
        {
            await _effectsClient.SetEffectAsync(request.Effect, cancellationToken: cancellationToken);

            return Success(0);
        }
    }
}
