// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Ante.Organization.Registration.when_registering.given;

namespace Ante.Organization.Registration.when_registering;

/// <summary>
/// The display name is the typed name trimmed - not the raw field value. Padding a person leaves behind is
/// not part of the organization's name, and a reviewer or a host would otherwise be shown it.
/// </summary>
public class and_the_organization_name_is_padded : a_started_registration
{
    Task Because() => Register("  Acme Corporation  ");

    [Fact] void should_accept_the_registration() => Result.ShouldBeSuccessful();

    [Fact]
    async Task should_record_a_trimmed_display_name() =>
        await Scenario.ShouldHaveAppendedEvent<RegisterOrganization, OrganizationRegistrationRecorded>(
            RegistrationId,
            e => e.TenantName == "Acme-Corporation" && e.DisplayName == "Acme Corporation");
}
#endif
