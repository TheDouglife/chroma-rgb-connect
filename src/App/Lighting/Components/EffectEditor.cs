// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Core.Services;
using ChromaConnect.App.Lighting.Commands;
using ChromaConnect.App.Lighting.Queries;
using ChromaConnect.App.Lighting.Services;
using ChromaConnect.Common.Protos.Effects;
using ChromaConnect.Common.Protos.Status;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Components;
using System.Globalization;

namespace ChromaConnect.App.Lighting.Components;

/// <summary>
/// Shows and changes the effect that is running.
/// </summary>
public abstract class EffectEditor : ComponentBase
{
    private bool _pending;
    private bool _sending;

    /// <summary>
    /// The effect, or <see langword="null"/> until the lighting service answers.
    /// </summary>
    protected Effect? Current { get; private set; }

    /// <summary>
    /// If the last change did not reach the lighting service.
    /// </summary>
    protected bool Failed { get; private set; }

    /// <summary>
    /// The state of the lighting engine, and the color of its dot.
    /// </summary>
    protected (string Text, string Class) Engine => StatusMonitor.Current?.Engine switch
    {
        EngineState.Running => ("Lighting engine running", "good"),
        EngineState.Missing => ("Lighting engine missing", "bad"),
        EngineState.Failed => ("Lighting engine stopped", "bad"),
        EngineState.Starting => ("Lighting engine starting", "busy"),
        _ => StatusMonitor.ServiceUnavailable ? ("Lighting service stopped", "bad") : ("Lighting engine starting", "busy")
    };

    /// <summary>
    /// The <see cref="Core.Services.StatusMonitor"/>.
    /// </summary>
    [Inject]
    public required StatusMonitor StatusMonitor { get; set; }

    /// <summary>
    /// The <see cref="IMediator"/>.
    /// </summary>
    [Inject]
    public required IMediator Mediator { get; set; }

    /// <summary>
    /// The <see cref="Services.LastEffect"/>.
    /// </summary>
    [Inject]
    public required LastEffect LastEffect { get; set; }

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        try
        {
            if ((await Mediator.Send(new GetEffect.Query())).IsSuccess(out var effect))
            {
                Current ??= effect.Clone();
                LastEffect.Remember(Current);
            }
        }
        catch (RpcException)
        {
            // The live preview brings the effect once the service answers.
        }
    }

    /// <summary>
    /// Shows an effect that was started somewhere else.
    /// </summary>
    /// <param name="effect">The <see cref="Effect"/>.</param>
    /// <returns>A <see cref="Task"/>.</returns>
    public Task ShowEffect(Effect effect)
    {
        // Something else changed the effect. While the user is changing it here, their choice is newer.
        if (!_sending)
        {
            Current = effect.Clone();
            LastEffect.Remember(Current);

            StateHasChanged();
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Turns the lights off, or on again with the last effect.
    /// </summary>
    /// <returns>A <see cref="Task"/>.</returns>
    protected Task Toggle()
    {
        if (Current!.Kind != EffectKind.Off)
        {
            return Change(effect => effect.Kind = EffectKind.Off);
        }

        return Change(effect => effect.Kind = LastEffect.Kind);
    }

    /// <summary>
    /// Changes the effect with the number of a slider.
    /// </summary>
    /// <param name="e">The new value.</param>
    /// <param name="change">Changes the effect.</param>
    /// <returns>A <see cref="Task"/>.</returns>
    protected Task ChangeNumber(ChangeEventArgs e, Action<Effect, int> change)
    {
        return int.TryParse(e.Value as string, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? Change(effect => change(effect, value))
            : Task.CompletedTask;
    }

    /// <summary>
    /// Changes the effect.
    /// </summary>
    /// <param name="change">Changes the effect.</param>
    /// <returns>A <see cref="Task"/>.</returns>
    protected async Task Change(Action<Effect> change)
    {
        change(Current!);
        LastEffect.Remember(Current!);
        _pending = true;

        // Dragging a slider changes the effect many times a second, so only the latest value is sent after each answer.
        if (_sending)
        {
            return;
        }

        _sending = true;

        try
        {
            while (_pending)
            {
                _pending = false;
                Failed = !(await Mediator.Send(new SetEffect.Command(Current!.Clone()))).IsSuccess(out _);
            }
        }
        catch (RpcException)
        {
            Failed = true;
        }
        finally
        {
            _sending = false;
        }
    }
}
