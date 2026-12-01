// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Ante.Contracts.Legal;
using Ante.Invitations.Accepting;
using Ante.Invitations.Receiving;
using Ante.Legal;
using Ante.Organization.Names;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Ante.Invitations.OrganizationSetup.when_setting_up;

/// <summary>
/// The organization name is free text: a space is accepted and derived away, so the recorded tenant name is
/// the safe identifier a host provisions from while the typed name travels on as the display name - both of
/// them all the way to the contract event the host observes.
/// </summary>
public class and_the_organization_name_contains_spaces : Specification
{
    static readonly InvitationId _invitationId = InvitationId.New();
    static readonly Cratis.Chronicle.Subject _subject = new(Guid.NewGuid().ToString());

    readonly CommandScenario<SetupOrganization> _scenario = new();
    CommandResult _result = null!;

    async Task Establish()
    {
        await _scenario.EventLog.Append(_invitationId, new CreateTenantInvitationReceived("jane@example.com", ["Owner"]));
        var pending = new PendingInvitationToCreateOrganization(_invitationId, Guid.NewGuid(), "jane@example.com", ["Owner"]);
        _scenario.Given.ForEventSource(_invitationId).ReadModel(pending);

        var acceptedNames = Substitute.For<IClaimedOrganizationNameSearch>();
        acceptedNames.Contains(Arg.Any<string>()).Returns(false);

        var signedInIdentity = Substitute.For<ISignedInIdentity>();
        signedInIdentity.Resolve(_invitationId, Arg.Any<Cratis.Chronicle.Subject>()).Returns(((IdentityProviderName)"github", _subject));
        signedInIdentity.IsVerifiedOwnerOf(_invitationId).Returns(true);

        _scenario.Services.AddSingleton(acceptedNames);
        _scenario.Services.AddSingleton(signedInIdentity);
        _scenario.Services.AddSingleton<IInvitationAcceptanceFence>(services => new InvitationAcceptanceFence(
            services.GetRequiredService<IEventStore>(), Options.Create(new InvitationExchangeConfig())));
        _scenario.Services.AddSingleton<ILegalDocumentSource>(new NoLegalDocumentSource());
        _scenario.Services.AddSingleton(Substitute.For<IHttpContextAccessor>());
        _scenario.Services.AddSingleton(new OrganizationSetupStatusSubscriptions());
    }

    async Task Because() =>
        _result = await _scenario.Execute(new SetupOrganization(_invitationId, "Acme Corporation", "Jane", null, "Doe", false, LegalVersion.NotSet));

    [Fact] void should_succeed() => _result.ShouldBeSuccessful();

    [Fact]
    async Task should_record_the_derived_tenant_name_and_the_typed_display_name() =>
        await _scenario.ShouldHaveAppendedEvent<SetupOrganization, OrganizationSetupCompleted>(
            _invitationId,
            e => e.TenantName == "Acme-Corporation" && e.DisplayName == "Acme Corporation");

    [Fact]
    void should_carry_both_names_to_the_host()
    {
        var completed = Assert.Single(_scenario.AppendedEvents.Select(e => e.Event.Content).OfType<OrganizationSetupCompleted>());
        var accepted = completed.ToContract();
        Assert.Equal("Acme-Corporation", accepted.TenantName.Value);
        Assert.Equal("Acme Corporation", accepted.DisplayName.Value);
    }
}
#endif
