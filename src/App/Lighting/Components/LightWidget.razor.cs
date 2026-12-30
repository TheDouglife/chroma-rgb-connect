// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using BlazorDesktop.Wpf;
using ChromaConnect.App.Shell.Services;
using ChromaConnect.Common.Protos.Effects;
using Microsoft.AspNetCore.Components;

namespace ChromaConnect.App.Lighting.Components;

/// <summary>
/// The lights in a small window: with all effects, or as a bar with only the current one.
/// </summary>
public partial class LightWidget : IDisposable
{
    private bool IsOn => Current!.Kind != EffectKind.Off;

    private EffectKind Shown => IsOn ? Current!.Kind : LastEffect.Kind;

    private string Title => IsOn ? EffectCatalog.All.FirstOrDefault(effect => effect.Kind == Shown).Name : "Lights off";

    /// <summary>
    /// If the widget is only a bar.
    /// </summary>
    [Parameter]
    public bool Mini { get; set; }

    /// <summary>
    /// The window.
    /// </summary>
    [Inject]
    public required BlazorDesktopWindow Window { get; set; }

    /// <summary>
    /// The <see cref="WindowSizeService"/>.
    /// </summary>
    [Inject]
    public required WindowSizeService WindowSizes { get; set; }

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        StatusMonitor.StatusChanged += OnStatusChanged;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        StatusMonitor.StatusChanged -= OnStatusChanged;

        GC.SuppressFinalize(this);
    }

    private Task Step(int step)
    {
        return Change(effect => effect.Kind = EffectCatalog.Step(Shown, step));
    }

    private void OnStatusChanged()
    {
        _ = InvokeAsync(StateHasChanged);
    }
}
