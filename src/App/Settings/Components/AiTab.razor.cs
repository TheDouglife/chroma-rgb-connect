// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Settings.Commands;
using ChromaConnect.App.Settings.Queries;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace ChromaConnect.App.Settings.Components;

/// <summary>
/// The AI assistants tab.
/// </summary>
public partial class AiTab
{
    private static readonly JsonSerializerOptions s_jsonOptions = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static readonly string s_configuration = JsonSerializer.Serialize(new
    {
        mcpServers = new Dictionary<string, object>
        {
            ["chroma-rgb-connect"] = new { command = Path.Combine(AppContext.BaseDirectory, "ChromaRGBConnect.Mcp.exe") }
        }
    }, s_jsonOptions);

    private bool _allowed;
    private bool _loading = true;
    private bool _copied;

    /// <summary>
    /// The <see cref="IMediator"/>.
    /// </summary>
    [Inject]
    public required IMediator Mediator { get; set; }

    /// <summary>
    /// The <see cref="IJSRuntime"/>.
    /// </summary>
    [Inject]
    public required IJSRuntime JSRuntime { get; set; }

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        try
        {
            _allowed = (await Mediator.Send(new GetAiAllowed.Query())).IsSuccess(out var allowed) && allowed;
            _loading = false;
        }
        catch (RpcException)
        {
            // The switch stays disabled while the service does not answer.
        }
    }

    private async Task ChangeAllowed(ChangeEventArgs e)
    {
        var allowed = e.Value is true;

        // Show the new state first, so that a failure puts the switch back.
        _allowed = allowed;

        try
        {
            if (!(await Mediator.Send(new SetAiAllowed.Command(allowed))).IsSuccess(out _))
            {
                _allowed = !allowed;
            }
        }
        catch (RpcException)
        {
            _allowed = !allowed;
        }
    }

    private async Task Copy()
    {
        await JSRuntime.InvokeVoidAsync("navigator.clipboard.writeText", s_configuration);

        _copied = true;
    }
}
