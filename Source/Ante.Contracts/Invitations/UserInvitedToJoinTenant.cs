// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events.Migrations;

namespace Ante.Contracts.Invitations;

/// <summary>
/// Event that is raised by a host product when a user has been invited to join an existing tenant.
/// Appended to the host's own outbox so Ante can subscribe to it via its inbox and present the
/// invitation to the invitee. The invitation identifier is the event source id Ante appends everything about
/// the same invitation under. It is not the correlation id, which is separate event metadata: the correlation
/// id the host appends this event with flows to the invitation and to the token issued for it.
/// </summary>
/// <param name="Email">The email address of the invited user.</param>
/// <param name="TenantName">The name of the tenant the user is being invited to join.</param>
/// <param name="Roles">The roles the user is being invited into.</param>
/// <param name="InviteeName">The name of the invited person, when the host wants the invitation email to greet them.</param>
/// <param name="InviterName">The name of the person who sent the invitation.</param>
/// <param name="Message">A personal message from the inviter.</param>
/// <param name="Language">The language to write the invitation email in, as a culture name such as <c language="text">nb-NO</c>.</param>
// The details are optional by contract: a host that sends none still works, and the email details are not separate facts of the request.
#pragma warning disable CHR0012
[EventType(generation: 2)]
[Audience]
public record UserInvitedToJoinTenant(
    Email Email,
    TenantName TenantName,
    IReadOnlyList<RoleName> Roles,
    InviteeName? InviteeName = null,
    InviterName? InviterName = null,
    InvitationMessage? Message = null,
    string? Language = null);
#pragma warning restore CHR0012

/// <summary>The generation-1 shape, before the invitation carried what its email needs.</summary>
/// <param name="Email">The email address of the invited user.</param>
/// <param name="TenantName">The name of the tenant the user is being invited to join.</param>
/// <param name="Roles">The roles the user is being invited into.</param>
[EventTypeGenerationFor<UserInvitedToJoinTenant>(1)]
public record UserInvitedToJoinTenantV1(Email Email, TenantName TenantName, IReadOnlyList<RoleName> Roles);

/// <summary>
/// Migrates generation-1 join-tenant invitations, which carry none of the details for the email, to generation 2.
/// </summary>
public class UserInvitedToJoinTenantV1ToUserInvitedToJoinTenant : EventTypeMigration<UserInvitedToJoinTenant, UserInvitedToJoinTenantV1>
{
    /// <inheritdoc/>
    public override void Upcast(IEventMigrationBuilder<UserInvitedToJoinTenant, UserInvitedToJoinTenantV1> builder) =>
        builder.Properties(properties => { });

    /// <inheritdoc/>
    public override void Downcast(IEventMigrationBuilder<UserInvitedToJoinTenantV1, UserInvitedToJoinTenant> builder) =>
        builder.Properties(properties => { });
}
