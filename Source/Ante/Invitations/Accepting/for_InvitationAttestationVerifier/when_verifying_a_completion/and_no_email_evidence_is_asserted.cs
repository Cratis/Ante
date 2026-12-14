// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Ante.Invitations.Accepting.for_InvitationAttestationVerifier.given;

namespace Ante.Invitations.Accepting.for_InvitationAttestationVerifier.when_verifying_a_completion;

public class and_no_email_evidence_is_asserted : a_signed_assertion
{
    VerifiedInvitationAttestation? _result;

    async Task Because()
    {
        Complete();
        _claims.Remove("email");
        _claims.Remove("email_verified");
        _result = await _verifier.Verify($"Bearer {Sign()}", InvitationAttestationPurpose.Complete);
    }

    [Fact] void should_validate_the_completion() => Assert.Equal(InvitationAttestationPurpose.Complete, _result?.Purpose);
    [Fact] void should_carry_no_email() => Assert.Null(_result!.Email);
    [Fact] void should_preserve_the_provider_subject() => Assert.Equal("CaseSensitiveSubject", _result!.ProviderSubject);
}
#endif
