// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Ante.Invitations.Issuing;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.Testing.Reactors;
using Cratis.Execution;
using Microsoft.Extensions.DependencyInjection;

namespace Ante.Invitations.Receiving.for_InvitationTokenIssuingReactor.when_an_invitation_is_received;

public class and_the_host_gave_what_the_email_needs : Specification
{
    static readonly Guid _joinGuid = Guid.NewGuid();
    static readonly Guid _createGuid = Guid.NewGuid();

    IEventSequence _outbox = null!;
    List<InvitationTokenIssued> _published = null!;
    ReactorScenario<InvitationTokenIssuingReactor> _scenario = null!;

    void Establish()
    {
        _published = [];
        var eventStore = Substitute.For<IEventStore>();
        _outbox = Substitute.For<IEventSequence>();
        eventStore.GetEventSequence(EventSequenceId.Outbox).Returns(_outbox);
        _outbox.Append(
            Arg.Any<EventSourceId>(),
            Arg.Any<object>(),
            Arg.Any<EventStreamType>(),
            Arg.Any<EventStreamId>(),
            Arg.Any<EventSourceType>(),
            Arg.Any<CorrelationId>(),
            Arg.Any<IEnumerable<string>>(),
            Arg.Any<ConcurrencyScope>(),
            Arg.Any<DateTimeOffset?>(),
            Arg.Any<Cratis.Chronicle.Subject>())
            .Returns(call =>
            {
                if (call.ArgAt<object>(1) is InvitationTokenIssued issued)
                {
                    _published.Add(issued);
                }

                return AppendResult.Success(CorrelationId.New(), 1);
            });

        var tokenIssuer = Substitute.For<IInvitationTokenIssuer>();
        tokenIssuer.IssueJoinTenantInvitation(_joinGuid, "jane@example.com").Returns(new IssuedInvitationToken("join-token", DateTimeOffset.FromUnixTimeSeconds(1_900_000_000)));
        tokenIssuer.IssueCreateTenantInvitation(_createGuid, "omar@example.com").Returns(new IssuedInvitationToken("create-token", DateTimeOffset.FromUnixTimeSeconds(1_900_000_000)));

        _scenario = new(new ServiceCollection()
            .AddSingleton(eventStore)
            .AddSingleton(tokenIssuer)
            .AddLogging()
            .Configure<InvitationTokenConfig>(config => config.PrivateKeyPem = "a configured key")
            .BuildServiceProvider());
    }

    async Task Because()
    {
        await _scenario.Given.ForEventSource((EventSourceId)_joinGuid.ToString())
            .Events(new JoinTenantInvitationReceived("jane@example.com", "Acme", ["Member"], "Jane Roe", "Sam Poe", "Welcome aboard", "nb-NO"));
        await _scenario.Given.ForEventSource((EventSourceId)_createGuid.ToString())
            .Events(new CreateTenantInvitationReceived("omar@example.com", ["Owner"], "Omar Ali", null, null, "en-GB"));
    }

    [Fact] void should_publish_both_tokens() => _published.Count.ShouldEqual(2);
    [Fact] void should_echo_the_recipient_and_the_tenant_on_a_join_invitation() => (_published[0].Email!.Value, _published[0].TenantName!.Value).ShouldEqual(("jane@example.com", "Acme"));
    [Fact] void should_echo_the_names_the_message_and_the_language_on_a_join_invitation() =>
        (_published[0].InviteeName!.Value, _published[0].InviterName!.Value, _published[0].Message!.Value, _published[0].Language).ShouldEqual(("Jane Roe", "Sam Poe", "Welcome aboard", "nb-NO"));
    [Fact] void should_echo_the_recipient_on_a_create_invitation() => _published[1].Email!.Value.ShouldEqual("omar@example.com");
    [Fact] void should_not_name_a_tenant_on_a_create_invitation() => _published[1].TenantName.ShouldBeNull();
    [Fact] void should_leave_out_what_the_host_did_not_give() => (_published[1].InviterName is null && _published[1].Message is null).ShouldBeTrue();
    [Fact] void should_echo_the_language_of_a_create_invitation() => _published[1].Language.ShouldEqual("en-GB");
}
#endif
