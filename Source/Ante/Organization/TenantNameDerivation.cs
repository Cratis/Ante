// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers;
using System.Text;

namespace Ante.Organization;

/// <summary>
/// Derives the storage- and DNS-safe tenant name from the organization name a person typed.
/// </summary>
/// <remarks>
/// The organization name is free text: a person types <c language="csharp">Acme Corporation</c>, which is what the
/// wizard's own placeholder promises. The tenant name is an identifier - a host turns it into a Chronicle
/// namespace, which commonly becomes part of a MongoDB database name, and Ante itself substitutes it into
/// the host application's URL template as a DNS label (<c language="csharp">Source/Ante/Configuration/hostAppRedirect.ts</c>).
/// Neither can hold a space, and a MongoDB database name can hold none of
/// <c language="csharp">/ \ . " $ * &lt; &gt; : | ?</c> nor the null character
/// (https://www.mongodb.com/docs/manual/reference/limits/#mongodb-limit-Restrictions-on-Database-Names);
/// <c language="csharp">+</c> is additionally reserved as Chronicle's own namespace separator. One field cannot be both,
/// so the typed name is kept as the display name and this derives the identifier from it. The characters are
/// derived away rather than refused.
/// <para>
/// Two invariants hold, and both are asserted by specifications because the rest of the system depends on
/// them:
/// </para>
/// <para>
/// 1. <b>Derivation changes nothing it does not have to.</b> <see cref="From"/> returns its input unchanged
/// whenever that input holds no whitespace and none of the derived-away characters - which is every name the
/// character rule accepted before the typed field became free text, bar one it also rejected in effect: a name
/// whose whitespace is exotic (a tab, which is now refused outright as a control character, or a non-breaking
/// space). No stored claim, host reservation or provisioned tenant can therefore be mismatched by this change.
/// Deliberately, that means no lowercasing (uniqueness already ignores case) and no collapsing runs of
/// <c language="csharp">-</c> (<c language="csharp">a--b</c> was a valid name before and still derives itself).
/// </para>
/// <para>
/// 2. <b>The output always satisfies the character rule the input no longer has to.</b> Whatever is typed, the
/// derived name holds no whitespace and none of the derived-away characters. This is the control that replaces
/// the blocklist on the input, and it is what makes the derived value safe to substitute into a hostname or a
/// namespace.
/// </para>
/// </remarks>
public static class TenantNameDerivation
{
    const char Separator = '-';

    /// <summary>
    /// The characters a Chronicle namespace, a MongoDB database name or a DNS label cannot hold, and which
    /// are therefore derived away. Whitespace is handled separately: a whole run of it becomes one separator.
    /// </summary>
    static readonly SearchValues<char> _derivedAway = SearchValues.Create("/\\.\"$*<>:|?+\0");

    /// <summary>
    /// Derives the tenant name from the organization name as typed: trimmed, each run of whitespace turned
    /// into a single <c language="csharp">-</c>, each character a namespace cannot hold turned into a single
    /// <c language="csharp">-</c>, and nothing else changed.
    /// </summary>
    /// <param name="organizationName">The organization name as the person typed it.</param>
    /// <returns>
    /// The derived tenant name, or <see cref="TenantName.NotSet"/> when nothing was typed - a case the
    /// required rule on the typed field already refuses, so no event is ever composed from it.
    /// </returns>
    public static TenantName From(string? organizationName)
    {
        if (string.IsNullOrWhiteSpace(organizationName))
        {
            return TenantName.NotSet;
        }

        var typed = organizationName.Trim();
        var derived = new StringBuilder(typed.Length);
        var inWhitespaceRun = false;
        foreach (var character in typed)
        {
            if (char.IsWhiteSpace(character))
            {
                if (!inWhitespaceRun)
                {
                    derived.Append(Separator);
                }

                inWhitespaceRun = true;
                continue;
            }

            inWhitespaceRun = false;
            derived.Append(_derivedAway.Contains(character) ? Separator : character);
        }

        return derived.ToString();
    }
}
