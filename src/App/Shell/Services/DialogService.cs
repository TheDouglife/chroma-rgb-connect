// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Shell.Components;
using Microsoft.AspNetCore.Components;

namespace ChromaConnect.App.Shell.Services;

/// <summary>
/// The dialog service.
/// </summary>
public class DialogService
{
    private readonly List<KeyValuePair<Guid, RenderFragment>> _dialogs = [];
    private readonly Dictionary<Guid, TaskCompletionSource<bool>> _tasks = [];

    /// <summary>
    /// The dialogs.
    /// </summary>
    public IEnumerable<KeyValuePair<Guid, RenderFragment>> Dialogs => _dialogs;

    /// <summary>
    /// Occurs when the dialogs changes.
    /// </summary>
    public event Action? DialogsChanged;

    /// <summary>
    /// Opens a dialog.
    /// </summary>
    /// <typeparam name="TDialog">The dialog type.</typeparam>
    public void Open<TDialog>() where TDialog : IComponent
    {
        AddDialog<TDialog>([]);
    }

    /// <summary>
    /// Shows a info dialog.
    /// </summary>
    /// <param name="message">The info message.</param>
    public void ShowInfo(string message)
    {
        AddDialog<InfoDialog>(new() { { "Message", message } });
    }

    /// <summary>
    /// Shows an error dialog.
    /// </summary>
    /// <param name="message">The error message.</param>
    public void ShowError(string message)
    {
        AddDialog<ErrorDialog>(new() { { "Message", message } });
    }

    /// <summary>
    /// Shows a warning dialog.
    /// </summary>
    /// <param name="message">The warning message.</param>
    /// <returns><see langword="true"/> if the user confirmed the warning.</returns>
    public Task<bool> ShowWarning(string message)
    {
        var task = new TaskCompletionSource<bool>();
        _tasks.Add(AddDialog<WarningDialog>(new() { { "Message", message } }), task);

        return task.Task;
    }

    /// <summary>
    /// Closes the current dialog.
    /// </summary>
    /// <param name="confirmed">If the user confirmed the dialog.</param>
    public void Close(bool confirmed = false)
    {
        if (_dialogs.Count == 0)
        {
            return;
        }

        var key = _dialogs[^1].Key;
        _dialogs.RemoveAt(_dialogs.Count - 1);

        if (_tasks.Remove(key, out var task))
        {
            task.SetResult(confirmed);
        }

        DialogsChanged?.Invoke();
    }

    private Guid AddDialog<TDialog>(Dictionary<string, object> parameters) where TDialog : IComponent
    {
        var key = Guid.NewGuid();

        _dialogs.Add(new(key, builder =>
        {
            builder.OpenComponent<TDialog>(0);

            foreach (var parameter in parameters)
            {
                builder.AddComponentParameter(1, parameter.Key, parameter.Value);
            }

            builder.CloseComponent();
        }));

        DialogsChanged?.Invoke();

        return key;
    }
}
