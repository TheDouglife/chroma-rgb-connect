// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Lighting.Commands;
using ChromaConnect.App.Lighting.Queries;
using ChromaConnect.Common.Lighting;
using ChromaConnect.Common.Protos.Effects;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Components;
using System.Globalization;

namespace ChromaConnect.App.Lighting.Components;

/// <summary>
/// The home view: what the lights show, and the effects to choose from.
/// </summary>
public partial class EffectDashboard
{
    private const int SampleLeds = 12;
    private const double SampleTime = 1.6;

    private static readonly (EffectKind Kind, string Name)[] s_options =
    [
        (EffectKind.Synapse, "Razer Synapse"),
        (EffectKind.Wave, "Wave"),
        (EffectKind.Fire, "Fire"),
        (EffectKind.Starlight, "Starlight"),
        (EffectKind.Spectrum, "Spectrum"),
        (EffectKind.Breathing, "Breathing"),
        (EffectKind.Static, "Static"),
        (EffectKind.Off, "Off")
    ];

    private static readonly (string Name, uint Color)[] s_colors =
    [
        ("Red", 0xFF0000),
        ("Orange", 0xFF6000),
        ("Yellow", 0xFFC800),
        ("Green", 0x00FF30),
        ("Cyan", 0x00E0FF),
        ("Blue", 0x2F6BFF),
        ("Purple", 0x9000FF),
        ("Pink", 0xFF2090),
        ("White", 0xFFFFFF)
    ];

    private static readonly double[] s_samplePositions = EffectRenderer.GetPositions([SampleLeds]);

    private Effect? _effect;
    private bool _pending;
    private bool _sending;
    private bool _failed;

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

    private uint[] GetSample(EffectKind kind)
    {
        // Spectrum and breathing give all lights one color at a time, so their sample shows the colors over time.
        var effect = new Effect { Kind = kind, Color = _effect!.Color, Speed = 50, Brightness = 100 };

        if (kind == EffectKind.Synapse)
        {
            return [.. Enumerable.Repeat(0x44D62Cu, SampleLeds)];
        }

        if (kind is EffectKind.Spectrum or EffectKind.Breathing)
        {
            var cycle = kind == EffectKind.Spectrum ? 12.0 : 4.0;

            return [.. Enumerable.Range(0, SampleLeds).Select(i => EffectRenderer.Render(effect, cycle * i / SampleLeds, [0], 1)[0])];
        }

        return EffectRenderer.Render(effect, SampleTime, s_samplePositions, 1);
    }

    private void OnEffectChanged(Effect effect)
    {
        // Something else changed the effect. While the user is changing it here, their choice is newer.
        if (!_sending)
        {
            _effect = effect.Clone();
        }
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
