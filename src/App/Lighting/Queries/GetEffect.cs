// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Core.Mediator;
using ChromaConnect.Common.Protos.Effects;

namespace ChromaConnect.App.Lighting.Queries;

/// <summary>
/// Gets the effect that is running.
/// </summary>
public class GetEffect
{
    /// <summary>
    /// Gets the effect that is running.
    /// </summary>
    public record struct Query() : IQuery<Effect>;

    /// <summary>
    /// Handles getting the effect.
    /// </summary>
    public class Handler : IQueryHandler<Query, Effect>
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
        public async Task<Result<Effect, string>> Handle(Query request, CancellationToken cancellationToken)
        {
            return Success(await _effectsClient.GetEffectAsync(new(), cancellationToken: cancellationToken));
        }
    }
}
