// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Ante.Organization.Registration.when_registering.given;

namespace Ante.Organization.Registration.when_registering;

/// <summary>
/// The organization name is free text: a space is accepted and derived away, so the recorded tenant name
/// is the safe identifier a host provisions from while the typed name travels on as the display name.
/// </summary>
public class and_the_organization_name_contains_spaces : a_started_registration
{
    Task Because() => Register("Acme Corporation");

    [Fact] void should_accept_the_registration() => Result.ShouldBeSuccessful();

    [Fact]
    async Task should_record_the_derived_tenant_name_and_the_typed_display_name() =>
        await Scenario.ShouldHaveAppendedEvent<RegisterOrganization, OrganizationRegistrationRecorded>(
            RegistrationId,
            e => e.TenantName == "Acme-Corporation" && e.DisplayName == "Acme Corporation");
}
#endif
