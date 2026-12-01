// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Ante.Organization.Registration.Review;
using Ante.Organization.Registration.when_registering.given;

namespace Ante.Organization.Registration.when_registering;

/// <summary>
/// A sign-up held for review is what a reviewer reads, so the hold has to carry both names too: the typed
/// one to show, the derived one that would be provisioned on approval.
/// </summary>
public class and_a_spaced_name_is_held_for_review : a_started_registration
{
    void Establish() => Options.Registration.Review = true;

    Task Because() => Register("Acme Corporation");

    [Fact] void should_accept_the_registration() => Result.ShouldBeSuccessful();

    [Fact]
    async Task should_hold_it_with_the_derived_tenant_name_and_the_typed_display_name() =>
        await Scenario.ShouldHaveAppendedEvent<RegisterOrganization, OrganizationRegistrationHeld>(
            RegistrationId,
            e => e.TenantName == "Acme-Corporation" && e.DisplayName == "Acme Corporation");

    [Fact]
    void should_carry_both_names_on_to_the_reviewer()
    {
        var held = Assert.Single(Scenario.AppendedEvents.Select(e => e.Event.Content).OfType<OrganizationRegistrationHeld>());
        var awaiting = held.ToContract();
        Assert.Equal("Acme-Corporation", awaiting.TenantName.Value);
        Assert.Equal("Acme Corporation", awaiting.DisplayName.Value);
    }
}
#endif
