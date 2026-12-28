// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;
using Cratis.Chronicle.Compliance.GDPR;

namespace Ante.Contracts.Invitations;

/// <summary>
/// Event published by Ante to its own outbox once it has signed a token for an invitation it received
/// from a host product. The host observes this to obtain the token it embeds in the invitation link it
/// emails - Ante never sends the email itself, and the signing key never has to leave Ante.
/// </summary>
/// A missing expiry from a generation-1 payload becomes <see cref="DateTimeOffset.UnixEpoch"/>:
/// the historical expiration is unknown, and hosts must not treat that sentinel as a usable expiry.
// The echoed request details are optional by contract: they are only what the host gave, and a reactor needs them on this one event.
#pragma warning disable CHR0012
[EventType(generation: 4)]
[Audience]
public record InvitationTokenIssued
{
    /// <summary>
    /// Creates a token publication, including the token's actual expiry. JSON deserialization of
    /// generation-1 inbox/outbox payloads supplies the Unix epoch for the missing expiry.
    /// </summary>
    /// <param name="FlowType">The invitation flow.</param>
    /// <param name="Token">The signed JWT.</param>
    /// <param name="ExpiresAt">The JWT expiration, or the Unix epoch when unknown.</param>
    [JsonConstructor]
    public InvitationTokenIssued(InvitationFlowType FlowType, string Token, DateTimeOffset ExpiresAt)
    {
        this.FlowType = FlowType;
        this.Token = Token;
        this.ExpiresAt = ExpiresAt == default ? DateTimeOffset.UnixEpoch : ExpiresAt;
    }

    /// <summary>
    /// Preserves the generation-1 constructor for compiled hosts. Upgrade to the three-argument
    /// constructor and supply the token's JWT expiration.
    /// </summary>
    /// <param name="FlowType">The invitation flow.</param>
    /// <param name="Token">The signed JWT.</param>
    [Obsolete("Supply the token's JWT expiry with InvitationTokenIssued(FlowType, Token, ExpiresAt); UnixEpoch means unknown expiry.")]
    public InvitationTokenIssued(InvitationFlowType FlowType, string Token) : this(FlowType, Token, DateTimeOffset.UnixEpoch)
    {
    }

    /// <summary>
    /// Gets the invitation flow.
    /// </summary>
    public InvitationFlowType FlowType { get; init; }

    /// <summary>
    /// Gets the signed JWT.
    /// </summary>
    [PII]
    public string Token { get; init; }

    /// <summary>
    /// Gets the JWT expiration, or the Unix epoch when unknown.
    /// </summary>
    public DateTimeOffset ExpiresAt { get; init; }

    /// <summary>
    /// Gets the email address the invitation is for, so a reactor can send the invitation email from this event alone.
    /// </summary>
    public Email? Email { get; init; }

    /// <summary>
    /// Gets the name of the tenant the invitee is invited to join. Not set for an invitation to create a tenant.
    /// </summary>
    public TenantName? TenantName { get; init; }

    /// <summary>
    /// Gets the name of the invited person, as the host gave it on the invitation request.
    /// </summary>
    public InviteeName? InviteeName { get; init; }

    /// <summary>
    /// Gets the name of the person who sent the invitation, as the host gave it on the invitation request.
    /// </summary>
    public InviterName? InviterName { get; init; }

    /// <summary>
    /// Gets the personal message from the inviter, as the host gave it on the invitation request.
    /// </summary>
    public InvitationMessage? Message { get; init; }

    /// <summary>
    /// Gets the language to write the invitation email in, as the host gave it on the invitation request.
    /// </summary>
    public string? Language { get; init; }

    /// <summary>
    /// Deconstructs the current generation of the publication.
    /// </summary>
    /// <param name="FlowType">The invitation flow.</param>
    /// <param name="Token">The signed JWT.</param>
    /// <param name="ExpiresAt">The JWT expiration.</param>
    public void Deconstruct(out InvitationFlowType FlowType, out string Token, out DateTimeOffset ExpiresAt) =>
        (FlowType, Token, ExpiresAt) = (this.FlowType, this.Token, this.ExpiresAt);

    /// <summary>
    /// Preserves generation-1 deconstruction for compiled hosts. Upgrade to the three-value
    /// deconstruction to inspect the JWT expiration.
    /// </summary>
    /// <param name="FlowType">The invitation flow.</param>
    /// <param name="Token">The signed JWT.</param>
    [Obsolete("Deconstruct the expiry too; UnixEpoch means the historical expiry is unknown.")]
    public void Deconstruct(out InvitationFlowType FlowType, out string Token) =>
        (FlowType, Token) = (this.FlowType, this.Token);
}

#pragma warning restore CHR0012

/// <summary>The generation-3 publication shape, before the publication carried what an invitation email needs.</summary>
/// <param name="FlowType">The invitation flow.</param>
/// <param name="Token">The signed JWT.</param>
/// <param name="ExpiresAt">The JWT expiration.</param>
[EventTypeGenerationFor<InvitationTokenIssued>(3)]
public record InvitationTokenIssuedV3(InvitationFlowType FlowType, [property: PII] string Token, DateTimeOffset ExpiresAt);

/// <summary>The generation-2 publication shape, before capability tokens carried recipient email.</summary>
/// <param name="FlowType">The invitation flow.</param>
/// <param name="Token">The signed JWT.</param>
/// <param name="ExpiresAt">The JWT expiration.</param>
[EventTypeGenerationFor<InvitationTokenIssued>(2)]
public record InvitationTokenIssuedV2(InvitationFlowType FlowType, string Token, DateTimeOffset ExpiresAt);

/// <summary>The original token publication shape retained for replay and older consumers.</summary>
/// <param name="FlowType">The invitation flow.</param>
/// <param name="Token">The signed JWT.</param>
[EventTypeGenerationFor<InvitationTokenIssued>(1)]
public record InvitationTokenIssuedV1(InvitationFlowType FlowType, string Token);
