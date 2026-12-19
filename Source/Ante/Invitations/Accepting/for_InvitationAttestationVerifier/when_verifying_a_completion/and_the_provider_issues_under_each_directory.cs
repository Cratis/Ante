// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Ante.Invitations.Accepting.for_InvitationAttestationVerifier.given;

namespace Ante.Invitations.Accepting.for_InvitationAttestationVerifier.when_verifying_a_completion;

public class and_the_provider_issues_under_each_directory : a_signed_assertion
{
    const string PersonalAccounts = "https://login.microsoftonline.com/9188040d-6c67-4c5b-b112-36a304b66dad/v2.0";
    VerifiedInvitationAttestation? _fromADirectory;
    VerifiedInvitationAttestation? _fromSomethingElse;
    VerifiedInvitationAttestation? _fromAnotherHost;

    async Task Because()
    {
        _configuration.Attestation.Providers[0].Issuer = "https://login.microsoftonline.com/{tenantid}/v2.0";
        Complete();
        _claims["provider_issuer"] = PersonalAccounts;
        _fromADirectory = await _verifier.Verify($"Bearer {Sign()}", InvitationAttestationPurpose.Complete);

        Complete();
        _claims["jti"] = "another-assertion-0000000000000000000000000";
        _claims["provider_issuer"] = "https://login.microsoftonline.com/common/v2.0";
        _fromSomethingElse = await _verifier.Verify($"Bearer {Sign()}", InvitationAttestationPurpose.Complete);

        Complete();
        _claims["jti"] = "a-third-assertion-000000000000000000000000";
        _claims["provider_issuer"] = "https://login.example.com/9188040d-6c67-4c5b-b112-36a304b66dad/v2.0";
        _fromAnotherHost = await _verifier.Verify($"Bearer {Sign()}", InvitationAttestationPurpose.Complete);
    }

    [Fact] void should_accept_the_issuer_of_a_directory() => Assert.Equal(PersonalAccounts, _fromADirectory?.ProviderIssuer);
    [Fact] void should_reject_a_value_that_is_not_a_directory() => Assert.Null(_fromSomethingElse);
    [Fact] void should_reject_another_host() => Assert.Null(_fromAnotherHost);
}
#endif
