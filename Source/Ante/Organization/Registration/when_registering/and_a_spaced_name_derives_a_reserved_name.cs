// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Ante.Organization.Registration.when_registering.given;
using Ante.Resources;

namespace Ante.Organization.Registration.when_registering;

/// <summary>
/// A reserved name is reserved as a tenant, so no spelling that derives it may be registered. Without this,
/// free text would be a way around the deployment's reserved names.
/// </summary>
public class and_a_spaced_name_derives_a_reserved_name : a_started_registration
{
    void Establish() => Options.Organization.ReservedNames = ["admin-area"];

    Task Because() => Register("Admin Area");

    [Fact] void should_refuse_the_registration() => Result.ShouldNotBeSuccessful();

    [Fact]
    void should_say_the_name_is_reserved_on_the_organization_name_field() =>
        Assert.Contains(Result.ValidationResults, result =>
            result.Message == Messages.Get("OrganizationNameReserved") &&
            result.Members.Any(member => member.Equals("organizationName", StringComparison.OrdinalIgnoreCase)));
}
#endif
