// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Common.Protos.Effects;
using Grpc.Core;

namespace ChromaConnect.Service.Lighting.Services;

/// <summary>
/// Lets the app read and change the effect, and follow what the lights show.
/// </summary>
public class EffectsService : EffectsGrpc.EffectsGrpcBase
{
    private static readonly TimeSpan s_frameInterval = TimeSpan.FromMilliseconds(80);

    private readonly EffectStore _effectStore;
    private readonly LightFeed _lightFeed;

    /// <summary>
    /// Creates a <see cref="EffectsService"/> instance.
    /// </summary>
    /// <param name="effectStore">The <see cref="EffectStore"/>.</param>
    /// <param name="lightFeed">The <see cref="LightFeed"/>.</param>
    public EffectsService(EffectStore effectStore, LightFeed lightFeed)
    {
        _effectStore = effectStore;
        _lightFeed = lightFeed;
    }

    /// <summary>
    /// Gets the effect that is running.
    /// </summary>
    /// <param name="request">The <see cref="EffectRequest"/>.</param>
    /// <param name="context">The <see cref="ServerCallContext"/>.</param>
    /// <returns>The <see cref="Effect"/>.</returns>
    public override Task<Effect> GetEffect(EffectRequest request, ServerCallContext context)
    {
        return Task.FromResult(_effectStore.Current);
    }

    /// <summary>
    /// Changes the effect.
    /// </summary>
    /// <param name="request">The <see cref="Effect"/>.</param>
    /// <param name="context">The <see cref="ServerCallContext"/>.</param>
    /// <returns>The effect with its values brought into range.</returns>
    public override Task<Effect> SetEffect(Effect request, ServerCallContext context)
    {
        return _effectStore.SetAsync(request, context.CancellationToken);
    }

    /// <summary>
    /// Streams what every light is showing.
    /// </summary>
    /// <param name="request">The <see cref="EffectRequest"/>.</param>
    /// <param name="responseStream">The <see cref="IServerStreamWriter{T}"/>.</param>
    /// <param name="context">The <see cref="ServerCallContext"/>.</param>
    /// <returns>A <see cref="Task"/>.</returns>
    public override async Task StreamLights(EffectRequest request, IServerStreamWriter<LightsFrame> responseStream, ServerCallContext context)
    {
        using var timer = new PeriodicTimer(s_frameInterval);
        LightsFrame? previous = null;

        try
        {
            do
            {
                var latest = _lightFeed.Latest;

                if (ReferenceEquals(latest, previous) || latest.Equals(previous))
                {
                    continue;
                }

                previous = latest;

                await responseStream.WriteAsync(latest, context.CancellationToken);
            }
            while (await timer.WaitForNextTickAsync(context.CancellationToken));
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            // The client disconnected.
        }
    }
}
