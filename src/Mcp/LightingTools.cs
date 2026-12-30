// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Common.Protos.Effects;
using ChromaConnect.Common.Protos.Settings;
using ChromaConnect.Common.Protos.Status;
using Grpc.Core;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using System.ComponentModel;
using System.Globalization;

namespace ChromaConnect.Mcp;

/// <summary>
/// The things an AI assistant can do. All of them ask first if the user turned this on in Settings.
/// </summary>
[McpServerToolType]
public sealed class LightingTools
{
    private static readonly TimeSpan s_callTimeout = TimeSpan.FromSeconds(5);

    private readonly EffectsGrpc.EffectsGrpcClient _effectsClient;
    private readonly SettingsGrpc.SettingsGrpcClient _settingsClient;
    private readonly StatusGrpc.StatusGrpcClient _statusClient;

    /// <summary>
    /// Creates a <see cref="LightingTools"/> instance.
    /// </summary>
    /// <param name="effectsClient">The <see cref="EffectsGrpc.EffectsGrpcClient"/>.</param>
    /// <param name="settingsClient">The <see cref="SettingsGrpc.SettingsGrpcClient"/>.</param>
    /// <param name="statusClient">The <see cref="StatusGrpc.StatusGrpcClient"/>.</param>
    public LightingTools(EffectsGrpc.EffectsGrpcClient effectsClient, SettingsGrpc.SettingsGrpcClient settingsClient, StatusGrpc.StatusGrpcClient statusClient)
    {
        _effectsClient = effectsClient;
        _settingsClient = settingsClient;
        _statusClient = statusClient;
    }

    /// <summary>
    /// The effects that an assistant can choose.
    /// </summary>
    public enum EffectName
    {
#pragma warning disable CS1591
        RazerSynapse,
        Off,
        Static,
        Breathing,
        Spectrum,
        Wave,
        Fire,
        Starlight,
        Aurora,
        Ocean,
        Rain,
        Comet,
        Lightning,
        Candle,
        Heartbeat,
        Lava,
        ColorCycle,
        Gradient,
        Music
#pragma warning restore CS1591
    }

    /// <summary>
    /// An effect, in words that an assistant understands.
    /// </summary>
    /// <param name="Effect">The effect.</param>
    /// <param name="Color">The color as #RRGGBB.</param>
    /// <param name="SecondColor">The second color as #RRGGBB.</param>
    /// <param name="Speed">The speed, from 1 to 100.</param>
    /// <param name="Brightness">The brightness, from 1 to 100.</param>
    public sealed record EffectDescription(EffectName Effect, string Color, string SecondColor, int Speed, int Brightness);

    /// <summary>
    /// A lighting device.
    /// </summary>
    /// <param name="Name">The name.</param>
    /// <param name="LedCount">The number of LEDs.</param>
    public sealed record DeviceDescription(string Name, int LedCount);

    /// <summary>
    /// A possible reason why lights do not respond.
    /// </summary>
    /// <param name="IsProblem">If it surely keeps lights from working. Otherwise it can be fine the way it is.</param>
    /// <param name="Title">What was found.</param>
    /// <param name="Explanation">What it means and what the user can do.</param>
    public sealed record SetupFindingDescription(bool IsProblem, string Title, string Explanation);

    /// <summary>
    /// Lists the devices.
    /// </summary>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The devices.</returns>
    [McpServerTool(Name = "list_devices", Title = "List lighting devices", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Lists the RGB devices in this PC that can be controlled, with their LED counts.")]
    public Task<DeviceDescription[]> ListDevices(CancellationToken cancellationToken)
    {
        return CallAsync(async options =>
        {
            using var call = _effectsClient.StreamLights(new(), options);

            return await call.ResponseStream.MoveNext(options.CancellationToken)
                ? call.ResponseStream.Current.Devices.Select(device => new DeviceDescription(device.Name, device.Colors.Count)).ToArray()
                : [];
        }, cancellationToken);
    }

    /// <summary>
    /// Gets the effect that is running.
    /// </summary>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The effect.</returns>
    [McpServerTool(Name = "get_effect", Title = "Get the lighting effect", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Gets the lighting effect that is running now, with its color, speed and brightness.")]
    public Task<EffectDescription> GetEffect(CancellationToken cancellationToken)
    {
        return CallAsync(async options => Describe(await _effectsClient.GetEffectAsync(new(), options)), cancellationToken);
    }

    /// <summary>
    /// Changes the effect.
    /// </summary>
    /// <param name="effect">The effect.</param>
    /// <param name="color">The color as #RRGGBB.</param>
    /// <param name="speed">The speed, from 1 to 100.</param>
    /// <param name="brightness">The brightness, from 1 to 100.</param>
    /// <param name="secondColor">The second color as #RRGGBB.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The effect that is running now.</returns>
    [McpServerTool(Name = "set_effect", Title = "Change the lighting effect", Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Changes the lighting effect on all devices. Anything left out keeps its current value. RazerSynapse makes the lights follow the Razer Synapse app. Music makes them follow the sound that this PC plays. ColorCycle sweeps one color after another over the lights, and Gradient blends two colors.")]
    public Task<EffectDescription> SetEffect(
        [Description("The effect to show.")] EffectName effect,
        [Description("The color as #RRGGBB. Only Static, Breathing, Starlight, Rain, Comet, Lightning, Heartbeat, Gradient and Music use it.")] string? color = null,
        [Description("The speed from 1 to 100. Static, Off, Music and RazerSynapse ignore it.")] int? speed = null,
        [Description("The brightness from 1 to 100. RazerSynapse ignores it.")] int? brightness = null,
        [Description("The second color as #RRGGBB. Only Gradient and Music use it.")] string? secondColor = null,
        CancellationToken cancellationToken = default)
    {
        return CallAsync(async options =>
        {
            var next = await _effectsClient.GetEffectAsync(new(), options);

            next.Kind = Enum.Parse<EffectKind>(effect == EffectName.RazerSynapse ? nameof(EffectKind.Synapse) : effect.ToString());
            next.Color = color == null ? next.Color : ParseColor(color);
            next.SecondColor = secondColor == null ? next.SecondColor : ParseColor(secondColor);
            next.Speed = speed ?? next.Speed;
            next.Brightness = brightness ?? next.Brightness;

            return Describe(await _effectsClient.SetEffectAsync(next, options));
        }, cancellationToken);
    }

    /// <summary>
    /// Looks for reasons why lights do not respond.
    /// </summary>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The findings.</returns>
    [McpServerTool(Name = "check_setup", Title = "Find out why lights don't respond", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Finds out why lights in this PC don't respond, for example memory, fans or a whole brand. Call it when the user says that a light is off, missing or wrong. The most likely reasons come first. An empty list means that no known problem was found, and the part may not be supported. This only looks: the user makes the changes in Chroma RGB Connect, under Help, Lights not working?")]
    public Task<SetupFindingDescription[]> CheckSetup(CancellationToken cancellationToken)
    {
        return CallAsync(async options =>
        {
            var report = await _statusClient.CheckSetupAsync(new(), options);

            return report.Findings.Select(finding => new SetupFindingDescription(finding.Level == SetupLevel.Problem, finding.Title, finding.Explanation)).ToArray();
        }, cancellationToken);
    }

    private static uint ParseColor(string color)
    {
        var digits = color.Trim().TrimStart('#');

        return digits.Length == 6 && uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new McpException($"\"{color}\" is not a color. Use six hexadecimal digits, such as #FF8800.");
    }

    private static EffectDescription Describe(Effect effect)
    {
        var name = effect.Kind == EffectKind.Synapse ? EffectName.RazerSynapse : Enum.Parse<EffectName>(effect.Kind.ToString());

        return new(name, $"#{effect.Color:X6}", $"#{effect.SecondColor:X6}", effect.Speed, effect.Brightness);
    }

    private async Task<T> CallAsync<T>(Func<CallOptions, Task<T>> call, CancellationToken cancellationToken)
    {
        try
        {
            var options = new CallOptions(deadline: DateTime.UtcNow + s_callTimeout, cancellationToken: cancellationToken);
            var allowed = await _settingsClient.GetBoolAsync(new() { Module = "Ai", Name = "Allowed" }, options);

            if (!allowed.Value)
            {
                throw new McpException("AI control is turned off. Only the user can turn it on: open Chroma RGB Connect, then Settings, then AI assistants.");
            }

            return await call(options);
        }
        catch (RpcException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new McpException("Chroma RGB Connect did not answer. Ask the user to open the app, then try again.", ex);
        }
    }
}
