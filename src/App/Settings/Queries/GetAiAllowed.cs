// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Core.Mediator;
using ChromaConnect.Common.Protos.Settings;

namespace ChromaConnect.App.Settings.Queries;

/// <summary>
/// Gets if AI assistants may change the lights.
/// </summary>
public class GetAiAllowed
{
    /// <summary>
    /// Gets if AI assistants may change the lights.
    /// </summary>
    public record struct Query() : IQuery<bool>;

    /// <summary>
    /// Handles getting the setting.
    /// </summary>
    public class Handler : IQueryHandler<Query, bool>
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
        public async Task<Result<bool, string>> Handle(Query request, CancellationToken cancellationToken)
        {
            return Success((await _settingsClient.GetBoolAsync(new() { Module = "Ai", Name = "Allowed" }, cancellationToken: cancellationToken)).Value);
        }
    }
}
