// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events.Migrations;

namespace Ante.Contracts.Invitations;

/// <summary>
/// Retains the released generation-3 payload while generation 4 adds the recipient, the tenant, the names, the message and the
/// language an invitation email needs. Historical publications carry none of them.
/// </summary>
public class InvitationTokenIssuedV3Migration : EventTypeMigration<InvitationTokenIssued, InvitationTokenIssuedV3>
{
    /// <inheritdoc/>
    public override void Upcast(IEventMigrationBuilder<InvitationTokenIssued, InvitationTokenIssuedV3> builder) =>
        builder.Properties(properties => { });

    /// <inheritdoc/>
    public override void Downcast(IEventMigrationBuilder<InvitationTokenIssuedV3, InvitationTokenIssued> builder) =>
        builder.Properties(properties => { });
}
