// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Ante.Contracts.Legal;
using Ante.Invitations.Accepting;
using Ante.Legal;
using Ante.Organization.Names;

namespace Ante.Invitations.OrganizationSetup.when_setting_up;

/// <summary>
/// The regression for the other three fields Cratis/Ante#268 names. First, middle and last name have always
/// accepted a space and punctuation, and moving the organization name onto the same shared policy must not
/// have narrowed them.
/// </summary>
public class and_personal_names_contain_spaces_and_punctuation : Specification
{
    FluentValidation.Results.ValidationResult _result = null!;

    async Task Because()
    {
        var invitationId = InvitationId.New();

        var acceptedNames = Substitute.For<IClaimedOrganizationNameSearch>();
        acceptedNames.Contains(Arg.Any<string>()).Returns(false);

        var signedInIdentity = Substitute.For<ISignedInIdentity>();
        signedInIdentity.IsVerifiedOwnerOf(invitationId).Returns(true);

        var validator = new SetupOrganizationValidator(new NoLegalDocumentSource(), acceptedNames, signedInIdentity, Options.Create(new AnteOptions()));
        _result = await validator.ValidateAsync(new SetupOrganization(
            invitationId, "Acme Corporation", "Mary Jane", "van der", "O'Brien-Smith Jr.", false, LegalVersion.NotSet));
    }

    [Fact] void should_be_valid() => Assert.True(_result.IsValid);
}
#endif
