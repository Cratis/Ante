// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Ante.Organization.Registration.when_registering.given;
using Ante.Resources;

namespace Ante.Organization.Registration.when_registering;

/// <summary>
/// Two typed names that derive the same tenant name are the same organization, so the second is refused.
/// Only the derived name is claimed here - the typed one is not - so the refusal can only come from
/// comparing derived forms.
/// </summary>
public class and_a_spaced_name_derives_a_claimed_name : a_started_registration
{
    void Establish() => ClaimedNames.Contains("Acme-Corp").Returns(true);

    Task Because() => Register("Acme Corp");

    [Fact] void should_refuse_the_registration() => Result.ShouldNotBeSuccessful();

    [Fact]
    void should_say_the_organization_already_exists_on_the_organization_name_field() =>
        Assert.Contains(Result.ValidationResults, result =>
            result.Message == Messages.Get("OrganizationNameExists") &&
            result.Members.Any(member => member.Equals("organizationName", StringComparison.OrdinalIgnoreCase)));
}
#endif
