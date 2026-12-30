// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Core.Services;
using ChromaConnect.App.Lighting.Commands;
using ChromaConnect.App.Lighting.Queries;
using ChromaConnect.App.Lighting.Services;
using ChromaConnect.App.Settings.Components;
using ChromaConnect.App.Shell.Services;
using ChromaConnect.Common.Protos.Effects;
using ChromaConnect.Common.Protos.Status;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Components;

namespace ChromaConnect.App.Lighting.Components;

/// <summary>
/// Explains why lights do not respond and offers to fix what the app can fix.
/// </summary>
public partial class SetupHelperDialog : IDisposable
{
    private IReadOnlyList<SetupFinding>? _findings;
    private bool _checking;
    private bool _checkAgain;
    private bool _fixing;
    private bool _failed;

    /// <summary>
    /// The <see cref="IMediator"/>.
    /// </summary>
    [Inject]
    public required IMediator Mediator { get; set; }

    /// <summary>
    /// The <see cref="Shell.Services.DialogService"/>.
    /// </summary>
    [Inject]
    public required DialogService DialogService { get; set; }

    /// <summary>
    /// The <see cref="Services.EventService"/>.
    /// </summary>
    [Inject]
    public required EventService EventService { get; set; }

    /// <summary>
    /// The <see cref="Core.Services.StatusMonitor"/>.
    /// </summary>
    [Inject]
    public required StatusMonitor StatusMonitor { get; set; }

    private string Summary => _findings switch
    {
        [] => "No problems found. If a light still doesn't respond, its model may not be supported yet. Choose Report issue in the Help menu to ask for it.",
        var findings when findings!.Any(finding => finding.Level == SetupLevel.Problem) => "This is why lights don't respond, with the most likely reason first.",
        _ => "Nothing is broken. If a light doesn't respond, one of these can be the reason."
    };

    /// <inheritdoc/>
    protected override Task OnInitializedAsync()
    {
        // A scan changes the answers, so look again when one starts or ends.
        EventService.DevicesUpdated += OnChanged;
        StatusMonitor.StatusChanged += OnChanged;

        return Check();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        EventService.DevicesUpdated -= OnChanged;
        StatusMonitor.StatusChanged -= OnChanged;

        GC.SuppressFinalize(this);
    }

    private static string? FixLabel(SetupFinding finding)
    {
        return finding.Fix switch
        {
            SetupFix.TurnOnBrand => "Turn on",
            SetupFix.OpenBrands => "Open Settings",
            SetupFix.ScanAgain => "Scan again",
            SetupFix.OpenDevice => "Set LED count",
            SetupFix.UseBuiltInEffect => "Use Wave",
            SetupFix.None => null,
            _ => null
        };
    }

    private void OnChanged()
    {
        _ = InvokeAsync(async () =>
        {
            await Check();
            StateHasChanged();
        });
    }

    private async Task Check()
    {
        if (_checking)
        {
            _checkAgain = true;

            return;
        }

        _checking = true;

        try
        {
            do
            {
                _checkAgain = false;
                _failed = false;

                if ((await Mediator.Send(new CheckSetup.Query())).IsSuccess(out var findings))
                {
                    _findings = findings;
                }
                else
                {
                    _findings = null;
                    _failed = true;
                }
            }
            while (_checkAgain);
        }
        catch (RpcException)
        {
            _findings = null;
            _failed = true;
        }
        finally
        {
            _checking = false;
        }
    }

    private async Task Fix(SetupFinding finding)
    {
        if (finding.Fix == SetupFix.OpenBrands)
        {
            DialogService.Open<SettingsDialog>();

            return;
        }

        if (finding.Fix == SetupFix.OpenDevice)
        {
            DialogService.Close();
            EventService.RequestDevice(finding.Target);

            return;
        }

        _fixing = true;

        try
        {
            if (!await Apply(finding))
            {
                DialogService.ShowError("That did not work. Wait a few seconds, then try again.");
            }

            await Check();
        }
        catch (RpcException)
        {
            DialogService.ShowError("The lighting service did not answer. Wait a few seconds, then try again.");
        }
        finally
        {
            _fixing = false;
        }
    }

    private async Task<bool> Apply(SetupFinding finding)
    {
        if (finding.Fix == SetupFix.UseBuiltInEffect)
        {
            if (!(await Mediator.Send(new GetEffect.Query())).IsSuccess(out var effect))
            {
                return false;
            }

            var next = effect.Clone();
            next.Kind = EffectKind.Wave;

            return (await Mediator.Send(new SetEffect.Command(next))).IsSuccess(out _);
        }

        if (finding.Fix == SetupFix.TurnOnBrand && !(await Mediator.Send(new ToggleVendor.Command(finding.Target, true))).IsSuccess(out _))
        {
            return false;
        }

        return (await Mediator.Send(new RestartService.Command())).IsSuccess(out _);
    }
}
