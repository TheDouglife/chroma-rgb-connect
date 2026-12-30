// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Core.Mediator;
using ChromaConnect.Common.Protos.Settings;

namespace ChromaConnect.App.Settings.Commands;

/// <summary>
/// Changes if AI assistants may change the lights.
/// </summary>
public class SetAiAllowed
{
    /// <summary>
    /// Changes if AI assistants may change the lights.
    /// </summary>
    /// <param name="Allowed">If they may.</param>
    public record struct Command(bool Allowed) : ICommand;

    /// <summary>
    /// Handles changing the setting.
    /// </summary>
    public class Handler : ICommandHandler<Command>
    {
        private readonly SettingsGrpc.SettingsGrpcClient _settingsClient;

        /// <summary>
        /// Creates a <see cref="Handler"/> instance.
        /// </summary>
        /// <param name="settingsClient">The <see cref="SettingsGrpc.SettingsGrpcClient"/>.</param>
        public Handler(SettingsGrpc.SettingsGrpcClient settingsClient)
        {
            _settingsClient = settingsClient;
        }

        /// <inheritdoc/>
        public async Task<Result<int, string>> Handle(Command request, CancellationToken cancellationToken)
        {
            await _settingsClient.SetBoolAsync(new() { Module = "Ai", Name = "Allowed", Value = request.Allowed }, cancellationToken: cancellationToken);

            return Success(0);
        }
    }
}
