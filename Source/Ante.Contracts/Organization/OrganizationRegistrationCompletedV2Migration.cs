// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Ante.Contracts.Invitations;
using Cratis.Chronicle.Events.Migrations;

namespace Ante.Contracts.Organization;

/// <summary>
/// Migrates generation 2, which carried no identity provider key, issuer or display name, leaving all three
/// empty. Ante never guesses an issuer for a registration it recorded without one, and a registration
/// recorded before the typed name was carried has no display name other than its tenant name.
/// </summary>
public class OrganizationRegistrationCompletedV2Migration : EventTypeMigration<OrganizationRegistrationCompleted, OrganizationRegistrationCompletedV2>
{
    /// <inheritdoc/>
    public override void Upcast(IEventMigrationBuilder<OrganizationRegistrationCompleted, OrganizationRegistrationCompletedV2> builder) =>
        builder.Properties(properties => properties
            .DefaultValue(target => target.IdentityProviderKey, string.Empty)
            .DefaultValue(target => target.IdentityIssuer, string.Empty)
            .DefaultValue(target => target.DisplayName, TenantDisplayName.NotSet));

    /// <inheritdoc/>
    public override void Downcast(IEventMigrationBuilder<OrganizationRegistrationCompletedV2, OrganizationRegistrationCompleted> builder) =>
        builder.Properties(properties => { });
}
