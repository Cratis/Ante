// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Ante.Resources;
using FluentValidation;

namespace Ante.Organization;

/// <summary>
/// Shared validation rules for the organization name a person types while onboarding.
/// </summary>
/// <remarks>
/// The organization name is free text, held to the same inclusive policy as the personal-name fields: a
/// space, punctuation, diacritics and non-Latin scripts all pass, and only
/// <see cref="DisallowedTextCharacters">control and text-direction-override characters</see> are refused.
/// <para>
/// The identifier a host provisions from - a Chronicle namespace, commonly part of a MongoDB database name -
/// and the DNS label Ante substitutes into the host application's URL template
/// (<c language="csharp">Source/Ante/Configuration/hostAppRedirect.ts</c>) can hold neither a space nor any of
/// <c language="csharp">/ \ . " $ * &lt; &gt; : | ? +</c> nor the null character. Those characters are no longer refused
/// here: <see cref="TenantNameDerivation"/> derives them away server-side, and the derived value is what
/// becomes the <c language="csharp">TenantName</c>. See its remarks for why, and for the invariants that make the
/// derived value safe.
/// </para>
/// </remarks>
public static class OrganizationNameValidation
{
    /// <summary>
    /// The maximum length of an organization name, enforced on the value as typed. Kept well below
    /// MongoDB's 63-byte database name limit so a host's own namespace-to-database-name composition still
    /// fits - and derivation never lengthens a name, so a typed name within the limit derives one within it.
    /// </summary>
    public const int MaximumLength = 50;

    /// <summary>
    /// Applies the organization name rules: non-empty, within the length limit, and free of control and
    /// text-direction-override characters.
    /// </summary>
    /// <typeparam name="T">The type owning the value being validated.</typeparam>
    /// <param name="rule">The rule builder for the name value.</param>
    /// <returns>The configured rule builder.</returns>
    public static IRuleBuilderOptions<T, string> MustBeAValidOrganizationName<T>(this IRuleBuilder<T, string> rule) =>
        rule.Must(name => !string.IsNullOrWhiteSpace(name))
                .WithMessage(_ => Messages.Get("OrganizationNameRequired"))
            .Must(name => name is null || name.Length <= MaximumLength)
                .WithMessage(_ => Messages.Format("OrganizationNameLength", MaximumLength))
            .Must(name => string.IsNullOrEmpty(name) || DisallowedTextCharacters.AreAbsentFrom(name))
                .WithMessage(_ => Messages.Get("OrganizationNameCharacters"));
}
