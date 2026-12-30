// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Core.Mediator;
using ChromaConnect.Common.Protos.Status;
using Google.Protobuf.Collections;

namespace ChromaConnect.App.Lighting.Queries;

/// <summary>
/// Looks for reasons why lights do not respond.
/// </summary>
public class CheckSetup
{
    /// <summary>
    /// Looks for reasons why lights do not respond.
    /// </summary>
    public record struct Query() : IQuery<RepeatedField<SetupFinding>>;

    /// <summary>
    /// Handles checking the setup.
    /// </summary>
    public class Handler : IQueryHandler<Query, RepeatedField<SetupFinding>>
    {
        private readonly StatusGrpc.StatusGrpcClient _statusClient;

        /// <summary>
        /// Creates a <see cref="Handler"/> instance.
        /// </summary>
        /// <param name="statusClient">The <see cref="StatusGrpc.StatusGrpcClient"/>.</param>
        public Handler(StatusGrpc.StatusGrpcClient statusClient)
        {
            _statusClient = statusClient;
        }

        /// <inheritdoc/>
        public async Task<Result<RepeatedField<SetupFinding>, string>> Handle(Query request, CancellationToken cancellationToken)
        {
            var response = await _statusClient.CheckSetupAsync(new(), cancellationToken: cancellationToken);

            return Success(response.Findings);
        }
    }
}
