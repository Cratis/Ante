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
/// Two typed names that derive the same tenant name are the same organization, so the second is refused.
/// Only the derived name is claimed here - the typed one is not - so the refusal can only come from
/// comparing derived forms.
/// </summary>
public class and_a_spaced_name_derives_a_claimed_name : Specification
{
    FluentValidation.Results.ValidationResult _result = null!;

    async Task Because()
    {
        var invitationId = InvitationId.New();

        var acceptedNames = Substitute.For<IClaimedOrganizationNameSearch>();
        acceptedNames.Contains(Arg.Any<string>()).Returns(false);
        acceptedNames.Contains("Acme-Corp").Returns(true);

        var signedInIdentity = Substitute.For<ISignedInIdentity>();
        signedInIdentity.IsVerifiedOwnerOf(invitationId).Returns(true);

        var validator = new SetupOrganizationValidator(new NoLegalDocumentSource(), acceptedNames, signedInIdentity, Options.Create(new AnteOptions()));
        _result = await validator.ValidateAsync(new SetupOrganization(invitationId, "Acme Corp", "Jane", null, "Doe", false, LegalVersion.NotSet));
    }

    [Fact] void should_not_be_valid() => Assert.False(_result.IsValid);

    [Fact]
    void should_say_the_organization_already_exists_on_the_organization_name_field() =>
        Assert.Contains(_result.Errors, e =>
            e.PropertyName == nameof(SetupOrganization.OrganizationName) &&
            e.ErrorMessage == Messages.Get("OrganizationNameExists"));
}
#endif
