// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
namespace Ante.Organization.for_TenantNameDerivation.when_deriving;

/// <summary>
/// The control that replaces the blocklist the typed field used to carry: whatever is typed, the derived
/// name holds nothing a Chronicle namespace, a MongoDB database name or a DNS label cannot hold. This is the
/// specification to read first when reviewing the change - everything downstream substitutes the derived
/// value into a hostname or a storage identifier.
/// </summary>
public class and_anything_at_all_is_derived : Specification
{
    /// <summary>The characters the organization name field refused before it became free text.</summary>
    const string PreviouslyRejected = " /\\.\"$*<>:|?+\0";

    public static TheoryData<string> Names()
    {
        var data = new TheoryData<string>();
        foreach (var character in PreviouslyRejected)
        {
            data.Add($"{character}");
            data.Add($"{character}{character}");
            data.Add($"Acme{character}Corp");
            data.Add($"{character}Acme");
            data.Add($"Acme{character}");
            data.Add($"Acme{character} {character}Corp");
        }

        // Whitespace the field used to let through - a tab, a non-breaking space, a line separator - is
        // derived away too, even though a tab is now refused outright as a control character. The exotic
        // two are written as casts: a line-separator escape in a C# literal is expanded while lexing and
        // ends the literal, which does not compile.
        data.Add("Acme\tCorp");
        data.Add($"Acme{(char)0x00A0}Corp");
        data.Add($"Acme{(char)0x2028}Corp");
        data.Add("Acme \t Corp");
        data.Add("  Acme  Corp  ");
        data.Add("Acme / Corp . Ltd");
        return data;
    }

    [Theory]
    [MemberData(nameof(Names))]
    void should_never_produce_a_character_the_previous_rule_rejected(string name)
    {
        var derived = TenantNameDerivation.From(name).Value;
        Assert.DoesNotContain(derived, character => PreviouslyRejected.Contains(character, StringComparison.Ordinal));
        Assert.DoesNotContain(derived, char.IsWhiteSpace);
    }

    [Theory]
    [MemberData(nameof(Names))]
    void should_never_lengthen_the_name(string name) =>
        Assert.True(TenantNameDerivation.From(name).Value.Length <= name.Length);
}
#endif
