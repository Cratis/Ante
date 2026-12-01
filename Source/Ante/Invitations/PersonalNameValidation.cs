// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Ante.Organization;
using Ante.Resources;
using FluentValidation;

namespace Ante.Invitations;

/// <summary>
/// Shared validation rules for the structured personal-name fields - first, middle, last - captured
/// while onboarding a person through an invitation, organization setup, or self-service registration.
/// </summary>
/// <remarks>
/// Real names worldwide use far more than the Latin alphabet, so the rules are deliberately inclusive:
/// diacritics, combining marks, non-Latin scripts, apostrophes, hyphens, and the zero-width joiner and
/// non-joiner some scripts need to render the correct letterforms all pass. Which characters are refused,
/// and why, is defined once in <see cref="DisallowedTextCharacters"/> - shared with the organization name,
/// so the fields a person types into one wizard cannot drift apart.
/// <para>
/// The length limit is expressed in UTF-16 code units - the same unit JavaScript's
/// <c language="csharp">string.length</c> uses - so client and server agree on the unit without a separate client-side
/// copy of the number: the wizard discovers a violation through the same eager <c language="csharp">/validate</c> round
/// trip it uses for every other field, and this validator is the only place the limit is defined.
/// </para>
/// <para>
/// Whether a first/last name pair may ever be optional (a mononym) is a product decision tracked in
/// <see href="https://github.com/Cratis/Ante/issues/11">Cratis/Ante#11</see>; these rules preserve
/// today's required-name compatibility rather than deciding it here.
/// </para>
/// </remarks>
public static class PersonalNameValidation
{
    /// <summary>
    /// The maximum length of a structured name field, in UTF-16 code units.
    /// </summary>
    public const int MaximumLength = 100;

    /// <summary>
    /// Applies the shared name rules - within length, free of disallowed characters - without
    /// requiring the value to be present. Use for an optional field such as a middle name.
    /// </summary>
    /// <typeparam name="T">The type owning the value being validated.</typeparam>
    /// <param name="rule">The rule builder for the name value.</param>
    /// <param name="fieldLabel">The human-readable field name to use in messages.</param>
    /// <returns>The configured rule builder.</returns>
    public static IRuleBuilderOptions<T, string> MustBeAValidName<T>(this IRuleBuilder<T, string> rule, string fieldLabel) =>
        rule
            .Must(value => value is null || value.Length <= MaximumLength)
                .WithMessage(_ => Messages.Format("NameLength", Messages.Get(fieldLabel.Replace(" name", "Name", StringComparison.Ordinal)), MaximumLength))
            .Must(value => value is null || DisallowedTextCharacters.AreAbsentFrom(value))
                .WithMessage(_ => Messages.Format("NameCharacters", Messages.Get(fieldLabel.Replace(" name", "Name", StringComparison.Ordinal))));

    /// <summary>
    /// Applies the shared name rules and requires the value to be present. Use for a required field
    /// such as a first or last name.
    /// </summary>
    /// <typeparam name="T">The type owning the value being validated.</typeparam>
    /// <param name="rule">The rule builder for the name value.</param>
    /// <param name="fieldLabel">The human-readable field name to use in messages.</param>
    /// <returns>The configured rule builder.</returns>
    public static IRuleBuilderOptions<T, string> MustBeARequiredName<T>(this IRuleBuilder<T, string> rule, string fieldLabel) =>
        rule
            .Must(value => !string.IsNullOrWhiteSpace(value))
                .WithMessage(_ => Messages.Format("NameRequired", Messages.Get(fieldLabel.Replace(" name", "Name", StringComparison.Ordinal))))
            .MustBeAValidName(fieldLabel);
}
