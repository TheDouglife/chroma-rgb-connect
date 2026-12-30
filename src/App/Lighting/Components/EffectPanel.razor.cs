// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Core.Services;
using ChromaConnect.App.Lighting.Commands;
using ChromaConnect.App.Lighting.Queries;
using ChromaConnect.App.Shell.Services;
using ChromaConnect.Common.Lighting;
using ChromaConnect.Common.Protos.Effects;
using ChromaConnect.Common.Protos.Status;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Components;
using System.Globalization;

namespace ChromaConnect.App.Lighting.Components;

/// <summary>
/// The effects to choose from, with their settings and the state of the app.
/// </summary>
public partial class EffectPanel
{
    private static readonly (EffectKind Kind, string Name)[] s_options =
    [
        (EffectKind.Wave, "Wave"),
        (EffectKind.Fire, "Fire"),
        (EffectKind.Starlight, "Starlight"),
        (EffectKind.Spectrum, "Spectrum"),
        (EffectKind.Breathing, "Breathing"),
        (EffectKind.Static, "Static")
    ];

    // The start of the color slider is white, and the rest goes around the color wheel.
    private const int MinimumHue = -30;

    private int Hue
    {
        get
        {
            var color = System.Drawing.Color.FromArgb((int)_effect!.Color);

            return Math.Max(color.R, Math.Max(color.G, color.B)) - Math.Min(color.R, Math.Min(color.G, color.B)) < 24 ? MinimumHue : (int)color.GetHue();
        }
    }

    private (string Text, string Class) Engine => StatusMonitor.Current?.Engine switch
    {
        EngineState.Running => ("Lighting engine running", "good"),
        EngineState.Missing => ("Lighting engine missing", "bad"),
        EngineState.Failed => ("Lighting engine stopped", "bad"),
        EngineState.Starting => ("Lighting engine starting", "busy"),
        _ => StatusMonitor.ServiceUnavailable ? ("Lighting service stopped", "bad") : ("Lighting engine starting", "busy")
    };

    private (string Text, string Class) Synapse => StatusMonitor.Current?.Synapse switch
    {
        SynapseState.Connected => ("Connected", "good"),
        SynapseState.Waiting => ("Waiting for colors", "busy"),
        SynapseState.NotInstalled => ("Not installed", "bad"),
        _ => ("Unknown", "busy")
    };

    private Effect? _effect;
    private bool _pending;
    private bool _sending;
    private bool _failed;
    private EffectKind _lastKind = EffectKind.Synapse;

    /// <summary>
    /// If there are devices to change.
    /// </summary>
    [Parameter]
    public bool Enabled { get; set; }

    /// <summary>
    /// The <see cref="Core.Services.StatusMonitor"/>.
    /// </summary>
    [Inject]
    public required StatusMonitor StatusMonitor { get; set; }

    /// <summary>
    /// The <see cref="Shell.Services.DialogService"/>.
    /// </summary>
    [Inject]
    public required DialogService DialogService { get; set; }

    /// <summary>
    /// The <see cref="IMediator"/>.
    /// </summary>
    [Inject]
    public required IMediator Mediator { get; set; }

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        try
        {
            if ((await Mediator.Send(new GetEffect.Query())).IsSuccess(out var effect))
            {
                _effect ??= effect.Clone();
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
            _effect = effect.Clone();

            StateHasChanged();
        }

        return Task.CompletedTask;
    }

    private Task Toggle()
    {
        if (_effect!.Kind != EffectKind.Off)
        {
            _lastKind = _effect.Kind;

            return Change(effect => effect.Kind = EffectKind.Off);
        }

        return Change(effect => effect.Kind = _lastKind);
    }

    private Task OnHueChanged(ChangeEventArgs e)
    {
        return ChangeNumber(e, (effect, hue) => effect.Color = hue < 0 ? 0xFFFFFF : EffectRenderer.FromHue(hue / 360.0));
    }

    private Task OnColorPicked(ChangeEventArgs e)
    {
        return uint.TryParse((e.Value as string)?.TrimStart('#'), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var color)
            ? Change(effect => effect.Color = color)
            : Task.CompletedTask;
    }

    private Task ChangeNumber(ChangeEventArgs e, Action<Effect, int> change)
    {
        return int.TryParse(e.Value as string, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? Change(effect => change(effect, value))
            : Task.CompletedTask;
    }

    private async Task Change(Action<Effect> change)
    {
        change(_effect!);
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
                _failed = !(await Mediator.Send(new SetEffect.Command(_effect!.Clone()))).IsSuccess(out _);
            }
        }
        catch (RpcException)
        {
            _failed = true;
        }
        finally
        {
            _sending = false;
        }
    }
}
