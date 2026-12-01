// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Ante.Integration.given;

namespace Ante.Integration.Invitations.when_an_invited_user_sets_up_an_organization;

/// <summary>
/// The invited flow carries both names across the host boundary too: the derived tenant name the host
/// provisions from, and the free text the invitee typed.
/// </summary>
[Collection(ChronicleCollection.Name)]
public class and_the_name_contains_spaces : a_running_ante
{
    readonly Guid _invitationId = NewInvitationId();
    readonly string _subject = $"owner-{Guid.NewGuid():N}";
    readonly string _suffix = Guid.NewGuid().ToString("N")[..8];
    readonly UserInvitedToCreateTenant _invitation = CreateInvitation();
    InvitationTokenIssued _issued;
    JsonDocument _result;
    InvitationToCreateTenantAccepted _accepted;

    string Typed => $"Spaced {_suffix} Corp";
    string Derived => $"Spaced-{_suffix}-Corp";

    async Task Establish()
    {
        _issued = await Invite(Host, _invitationId, _invitation);
        using var _ = await Ante.ExchangeInvitation(_issued.Token, _subject);
    }

    async Task Because()
    {
        _result = await ExecuteOnceProjected(
            "/api/invitations/organization-setup",
            new { invitationId = _invitationId, organizationName = Typed, firstName = "Ada", middleName = "M", lastName = "Lovelace", acceptedLegalTerms = false, acceptedLegalVersion = string.Empty },
            _subject);
        _accepted = await Host.WaitForFromAnte<InvitationToCreateTenantAccepted>(_invitationId.ToString());
    }

    [Fact] void should_accept_a_name_with_spaces() => IsSuccess(_result).ShouldBeTrue();
    [Fact] void should_publish_the_derived_tenant_name() => _accepted.TenantName.Value.ShouldEqual(Derived);
    [Fact] void should_publish_the_name_the_person_typed() => _accepted.DisplayName.Value.ShouldEqual(Typed);
}
