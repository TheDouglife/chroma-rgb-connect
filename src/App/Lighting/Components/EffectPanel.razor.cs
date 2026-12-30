// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Shell.Services;
using ChromaConnect.Common.Protos.Status;
using Microsoft.AspNetCore.Components;

namespace ChromaConnect.App.Lighting.Components;

/// <summary>
/// The effects to choose from, with their settings and the state of the app.
/// </summary>
public partial class EffectPanel
{
    private (string Text, string Class) Synapse => StatusMonitor.Current?.Synapse switch
    {
        SynapseState.Connected => ("Connected", "good"),
        SynapseState.Waiting => ("Waiting for colors", "busy"),
        SynapseState.NotInstalled => ("Not installed", "bad"),
        _ => ("Unknown", "busy")
    };

    /// <summary>
    /// If there are devices to change.
    /// </summary>
    [Parameter]
    public bool Enabled { get; set; }

    /// <summary>
    /// The <see cref="Shell.Services.DialogService"/>.
    /// </summary>
    [Inject]
    public required DialogService DialogService { get; set; }
}
