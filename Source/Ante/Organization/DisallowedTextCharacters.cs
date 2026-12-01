// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text;

namespace Ante.Organization;

/// <summary>
/// The one definition of which characters no name a person types into an onboarding wizard may contain -
/// shared by the personal-name fields and by the organization name, so the two cannot drift apart.
/// </summary>
/// <remarks>
/// The policy is deliberately inclusive: a space, punctuation, diacritics, combining marks, non-Latin
/// scripts and the zero-width joiner and non-joiner some scripts need to render the correct letterforms
/// all pass. What is rejected is narrower and chosen for a concrete reason rather than by exclusion:
/// control characters, and the Unicode "format" characters that override how text direction is displayed -
/// which have no legitimate place in a name and could otherwise make a name render differently than it is
/// stored, on a reviewer's screen as much as in the person's own browser.
/// </remarks>
public static class DisallowedTextCharacters
{
    /// <summary>
    /// Determines whether a value is free of Unicode control characters and of "format" characters other
    /// than the zero-width joiner/non-joiner - so a legitimate combining sequence or ligature joiner
    /// passes, while a bidirectional-override character or a raw control character does not.
    /// </summary>
    /// <param name="value">The value to check.</param>
    /// <returns>True if the value contains no disallowed character; otherwise false.</returns>
    public static bool AreAbsentFrom(string value)
    {
        foreach (var rune in value.EnumerateRunes())
        {
            var category = Rune.GetUnicodeCategory(rune);
            if (category == UnicodeCategory.Control)
            {
                return false;
            }

            if (category == UnicodeCategory.Format && rune.Value is not (0x200C or 0x200D))
            {
                return false;
            }
        }

        return true;
    }
}
