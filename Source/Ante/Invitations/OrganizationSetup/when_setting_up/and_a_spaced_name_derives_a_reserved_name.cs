// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Ante.Contracts.Legal;
using Ante.Invitations.Accepting;
using Ante.Legal;
using Ante.Organization.Names;
using Ante.Resources;

namespace Ante.Invitations.OrganizationSetup.when_setting_up;

/// <summary>
/// A reserved name is reserved as a tenant, so no spelling that derives it may be set up. Without this,
/// free text would be a way around the deployment's reserved names.
/// </summary>
public class and_a_spaced_name_derives_a_reserved_name : Specification
{
    FluentValidation.Results.ValidationResult _result = null!;

    async Task Because()
    {
        var invitationId = InvitationId.New();

        var acceptedNames = Substitute.For<IClaimedOrganizationNameSearch>();
        acceptedNames.Contains(Arg.Any<string>()).Returns(false);

        var signedInIdentity = Substitute.For<ISignedInIdentity>();
        signedInIdentity.IsVerifiedOwnerOf(invitationId).Returns(true);

        var options = new AnteOptions { Organization = new() { ReservedNames = ["admin-area"] } };
        var validator = new SetupOrganizationValidator(new NoLegalDocumentSource(), acceptedNames, signedInIdentity, Options.Create(options));
        _result = await validator.ValidateAsync(new SetupOrganization(invitationId, "Admin Area", "Jane", null, "Doe", false, LegalVersion.NotSet));
    }

    [Fact] void should_not_be_valid() => Assert.False(_result.IsValid);

    [Fact]
    void should_say_the_name_is_reserved_on_the_organization_name_field() =>
        Assert.Contains(_result.Errors, e =>
            e.PropertyName == nameof(SetupOrganization.OrganizationName) &&
            e.ErrorMessage == Messages.Get("OrganizationNameReserved"));
}
#endif
