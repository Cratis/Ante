// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events.Migrations;

namespace Ante.Contracts.Invitations;

/// <summary>
/// Migrates generation 1, which carried no identity provider key, issuer or display name, leaving all three
/// empty. Ante never guesses an issuer for a fact it recorded without one, and an acceptance recorded before
/// the typed name was carried has no display name other than its tenant name.
/// </summary>
public class InvitationToCreateTenantAcceptedMigration : EventTypeMigration<InvitationToCreateTenantAccepted, InvitationToCreateTenantAcceptedV1>
{
    /// <inheritdoc/>
    public override void Upcast(IEventMigrationBuilder<InvitationToCreateTenantAccepted, InvitationToCreateTenantAcceptedV1> builder) =>
        builder.Properties(properties => properties
            .DefaultValue(target => target.IdentityProviderKey, string.Empty)
            .DefaultValue(target => target.IdentityIssuer, string.Empty)
            .DefaultValue(target => target.DisplayName, TenantDisplayName.NotSet));

    /// <inheritdoc/>
    public override void Downcast(IEventMigrationBuilder<InvitationToCreateTenantAcceptedV1, InvitationToCreateTenantAccepted> builder) =>
        builder.Properties(properties => { });
}
