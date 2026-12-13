// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using System.Collections.Immutable;

namespace Ante.Onboarding.AccessControl.for_AccessControlDeclarationReceiver;

public class when_reading_grantable_roles : Specification
{
    IEventStore _store = null!;

    void Establish()
    {
        _store = Substitute.For<IEventStore>();
        var log = Substitute.For<IEventLog>();
        _store.EventLog.Returns(log);
        Declarations(log, "Application", new AccessControlDeclarationReceived(2, "Production", [new(new("Viewer"), false)]), new AccessControlDeclarationReceived(5, "Production", [new(new("Maintainer"), false), new(new("Operator"), true)]));
        Declarations(log, "Admin", new AccessControlDeclarationReceived(1, "Production", [new(new("Auditor"), false)]));
        Declarations(log, "Silent");
    }

    [Fact]
    async Task should_grant_the_roles_of_each_stores_latest_declaration_that_are_not_operator_only() =>
        Assert.Equal(
            ["Auditor", "Maintainer"],
            (await AccessControlDeclarationReceiver.Grantable(_store, Onboarding(["Application", "Admin", "Silent"])))!.Order(StringComparer.Ordinal));

    [Fact]
    async Task should_grant_nothing_before_a_configured_store_declares() =>
        Assert.Empty((await AccessControlDeclarationReceiver.Grantable(_store, Onboarding(["Silent"])))!);

    [Fact]
    async Task should_not_restrict_by_declaration_when_no_store_is_configured() =>
        Assert.Null(await AccessControlDeclarationReceiver.Grantable(_store, Onboarding(null)));

    static OnboardingOptions Onboarding(string[]? stores) => new() { Enabled = true, AccessControl = new() { DeclarationStores = stores } };

    static void Declarations(IEventLog log, string store, params AccessControlDeclarationReceived[] received) =>
        log.GetForEventSourceIdAndEventTypes(AccessControlDeclarationReceiver.StreamFor(store), Arg.Any<IEnumerable<EventType>>(), Arg.Any<EventStreamType>(), Arg.Any<EventStreamId>(), Arg.Any<EventSourceType>())
            .Returns(Task.FromResult<IImmutableList<AppendedEvent>>(
                received.Select((fact, index) => new AppendedEvent(EventContext.Empty with { SequenceNumber = (ulong)index }, fact)).ToImmutableList()));
}
#endif
