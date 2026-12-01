// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Ante.Organization.Registration.when_registering.given;
using Ante.Resources;

namespace Ante.Organization.Registration.when_registering;

/// <summary>
/// The one character class the free-text organization name still refuses: a text-direction override would
/// make the name render differently than it is stored, including on a reviewer's screen.
/// </summary>
public class and_the_organization_name_has_a_text_direction_override : a_started_registration
{
    // U+202E, the right-to-left override, written as a cast so it is visible in the source.
    Task Because() => Register($"Acme{(char)0x202E}Corp");

    [Fact] void should_refuse_the_registration() => Result.ShouldNotBeSuccessful();

    [Fact]
    void should_attribute_the_refusal_to_the_organization_name_field() =>
        Assert.Contains(Result.ValidationResults, result =>
            result.Message == Messages.Get("OrganizationNameCharacters") &&
            result.Members.Any(member => member.Equals("organizationName", StringComparison.OrdinalIgnoreCase)));
}
#endif
