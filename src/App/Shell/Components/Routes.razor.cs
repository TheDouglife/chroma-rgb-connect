// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Core.Services;
using ChromaConnect.App.Tutorials.Queries;
using MediatR;
using Microsoft.AspNetCore.Components;

namespace ChromaConnect.App.Shell.Components;

/// <summary>
/// The root of the UI. It must render without waiting for the lighting service.
/// </summary>
public partial class Routes : IDisposable
{
    private bool _setupChecked;

    /// <summary>
    /// The <see cref="IMediator"/>.
    /// </summary>
    [Inject]
    public required IMediator Mediator { get; set; }

    /// <summary>
    /// The <see cref="NavigationManager"/>.
    /// </summary>
    [Inject]
    public required NavigationManager Navigation { get; set; }

    /// <summary>
    /// The <see cref="Core.Services.StatusMonitor"/>.
    /// </summary>
    [Inject]
    public required StatusMonitor StatusMonitor { get; set; }

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        StatusMonitor.StatusChanged += OnStatusChanged;
        OnStatusChanged();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        StatusMonitor.StatusChanged -= OnStatusChanged;

        GC.SuppressFinalize(this);
    }

    private void OnStatusChanged()
    {
        _ = InvokeAsync(CheckSetup);
    }

    private async Task CheckSetup()
    {
        if (_setupChecked || StatusMonitor.Current == null)
        {
            return;
        }

        _setupChecked = true;

        var result = await Mediator.Send(new GetTutorialsStatus.Query());

        if (!result.IsSuccess(out var tutorialsCompleted))
        {
            _setupChecked = false;
        }
        else if (!tutorialsCompleted)
        {
            Navigation.NavigateTo("/tutorials/welcome");
        }
    }
}
