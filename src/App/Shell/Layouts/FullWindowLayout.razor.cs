// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Shell.Services;
using Microsoft.AspNetCore.Components;

namespace ChromaConnect.App.Shell.Layouts;

/// <summary>
/// The layout of the main page, which can also be a widget.
/// </summary>
public partial class FullWindowLayout : IDisposable
{
    /// <summary>
    /// The <see cref="WindowSizeService"/>.
    /// </summary>
    [Inject]
    public required WindowSizeService WindowSizes { get; set; }

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        WindowSizes.Available = true;
        WindowSizes.Changed += OnSizeChanged;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        WindowSizes.Changed -= OnSizeChanged;
        WindowSizes.Available = false;

        GC.SuppressFinalize(this);
    }

    private void OnSizeChanged()
    {
        _ = InvokeAsync(StateHasChanged);
    }
}
