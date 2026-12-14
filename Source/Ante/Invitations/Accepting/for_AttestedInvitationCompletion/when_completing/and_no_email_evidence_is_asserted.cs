// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Ante.Invitations.Accepting.for_AttestedInvitationCompletion.given;

namespace Ante.Invitations.Accepting.for_AttestedInvitationCompletion.when_completing;

/// <summary>
/// The invitation capability is the recipient authority: AuthProxy was not asked to prove the account's address,
/// so the signed completion carries none, and the account that accepts need not own the invited address.
/// </summary>
public class and_no_email_evidence_is_asserted : a_staged_completion
{
    async Task Because()
    {
        _claims.Remove("email");
        _claims.Remove("email_verified");
        await Exchange();
    }

    [Fact] void should_record_a_session() => Assert.True(Result);
    [Fact] async Task should_commit_the_verified_actor_without_an_email() => await Sessions.Received(1).Complete(
        Stage, Arg.Is<VerifiedInvitationAttestation>(actor => actor.ProviderSubject == "CaseSensitiveSubject" && actor.Email == null));
}
#endif
