// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Ante.Invitations.Accepting.for_AttestedInvitationCompletion.given;

namespace Ante.Invitations.Accepting.for_AttestedInvitationCompletion.when_completing;

public class and_no_email_evidence_is_asserted_but_required : a_staged_completion
{
    void Establish() => _configuration.RequireRecipientEmailEvidence = true;

    async Task Because()
    {
        _claims.Remove("email");
        _claims.Remove("email_verified");
        await Exchange();
    }

    [Fact] void should_reject_without_committing() => ShouldRejectWithoutCommitting();
}
#endif
