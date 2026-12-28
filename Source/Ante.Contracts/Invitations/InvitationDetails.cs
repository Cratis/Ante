// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Concepts;

namespace Ante.Contracts.Invitations;

/// <summary>
/// Represents the name of the person being invited, so the invitation email can greet them.
/// </summary>
/// <param name="Value">The underlying value.</param>
[PII]
public record InviteeName(string Value) : ConceptAs<string>(Value)
{
    /// <summary>
    /// Implicitly converts a <see cref="string"/> to an <see cref="InviteeName"/>.
    /// </summary>
    /// <param name="value">The value to convert from.</param>
    public static implicit operator InviteeName(string value) => new(value);

    /// <summary>
    /// Implicitly converts an <see cref="InviteeName"/> to its underlying <see cref="string"/> value.
    /// </summary>
    /// <param name="name">The value to convert from.</param>
    public static implicit operator string(InviteeName name) => name.Value;
}

/// <summary>
/// Represents the name of the person who sent an invitation, so the invitation email can say who invited the recipient.
/// </summary>
/// <param name="Value">The underlying value.</param>
[PII]
public record InviterName(string Value) : ConceptAs<string>(Value)
{
    /// <summary>
    /// Implicitly converts a <see cref="string"/> to an <see cref="InviterName"/>.
    /// </summary>
    /// <param name="value">The value to convert from.</param>
    public static implicit operator InviterName(string value) => new(value);

    /// <summary>
    /// Implicitly converts an <see cref="InviterName"/> to its underlying <see cref="string"/> value.
    /// </summary>
    /// <param name="name">The value to convert from.</param>
    public static implicit operator string(InviterName name) => name.Value;
}

/// <summary>
/// Represents a personal message the inviter wants the invitation email to carry.
/// </summary>
/// <param name="Value">The underlying value.</param>
[PII]
public record InvitationMessage(string Value) : ConceptAs<string>(Value)
{
    /// <summary>
    /// Implicitly converts a <see cref="string"/> to an <see cref="InvitationMessage"/>.
    /// </summary>
    /// <param name="value">The value to convert from.</param>
    public static implicit operator InvitationMessage(string value) => new(value);

    /// <summary>
    /// Implicitly converts an <see cref="InvitationMessage"/> to its underlying <see cref="string"/> value.
    /// </summary>
    /// <param name="message">The value to convert from.</param>
    public static implicit operator string(InvitationMessage message) => message.Value;
}
