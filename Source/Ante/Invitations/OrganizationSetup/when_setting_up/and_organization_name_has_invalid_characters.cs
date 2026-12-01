// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Ante.Contracts.Legal;
using Ante.Invitations.Accepting;
using Ante.Legal;
using Ante.Organization.Names;

namespace Ante.Invitations.OrganizationSetup.when_setting_up;

/// <summary>
/// The organization name is free text, so a space and the characters a namespace cannot hold are derived
/// away rather than refused. A text-direction override is still refused: it would make the name render
/// differently than it is stored, including on a reviewer's screen.
/// </summary>
public class and_organization_name_has_invalid_characters : Specification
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

        // U+202E, the right-to-left override, written as a cast so it is visible in the source.
        var name = $"Acme{(char)0x202E}Corp";
        _result = await validator.ValidateAsync(new SetupOrganization(invitationId, name, "Jane", null, "Doe", false, LegalVersion.NotSet));
    }

    [Fact] void should_not_be_valid() => Assert.False(_result.IsValid);

    [Fact]
    void should_report_the_organization_name_field() =>
        Assert.Contains(_result.Errors, e => e.PropertyName == nameof(SetupOrganization.OrganizationName));
}
#endif
