// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using Microsoft.AspNetCore.Components;

namespace ChromaConnect.App.Shell.Components;

/// <summary>
/// The tabs component.
/// </summary>
public partial class Tabs
{
    private RenderFragment? _tabContent;

    /// <summary>
    /// The content to be rendered.
    /// </summary>
    [Parameter]
    public required RenderFragment ChildContent { get; set; }

    /// <summary>
    /// Runs with the label of the tab that was opened.
    /// </summary>
    [Parameter]
    public EventCallback<string> TabOpened { get; set; }

    /// <summary>
    /// Occurs when the active tab changes.
    /// </summary>
    public event EventHandler<TabItem>? ActiveTabChanged;

    /// <summary>
    /// Changes the active tab.
    /// </summary>
    /// <param name="newItem">The new active item.</param>
    public void ChangeActiveTab(TabItem newItem)
    {
        _tabContent = newItem.RenderContent();

        ActiveTabChanged?.Invoke(this, newItem);

        StateHasChanged();

        _ = TabOpened.InvokeAsync(newItem.Label);
    }
}
