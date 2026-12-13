// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Identity.AccessControl.Contracts;

namespace Ante.Onboarding.AccessControl.for_AccessControlDeclarationSubscriptions.when_initializing;

public class and_a_declaration_store_is_configured : given.a_lobby
{
    void Establish() => _options.Onboarding.AccessControl.DeclarationStores = ["Application"];

    async Task Because()
    {
        await _routing.Initialize(_options);
        await _routing.Initialize(_options);
    }

    [Fact] void should_register_one_reactor_on_the_stores_inbox_for_declarations_only()
    {
        var (id, configure) = Assert.Single(_reactors);
        Assert.Equal(AccessControlDeclarationSubscriptions.ReactorIdFor("Application"), id);
        var builder = Substitute.For<IReactorDefinitionBuilder>();
        builder.OnEventSequence(Arg.Any<EventSequenceId>()).Returns(builder);
        builder.WithEventType(Arg.Any<EventType>()).Returns(builder);
        configure(builder);
        builder.Received(1).OnEventSequence(AccessControlDeclarationSubscriptions.InboxFor("Application"));
        builder.Received(1).WithEventType(Arg.Any<EventType>());
        builder.Received(1).WithEventType(typeof(AccessControlDeclared).GetEventType());
    }

    [Fact] void should_subscribe_once_to_declarations_apart_from_the_host_inbox()
    {
        var subscription = Assert.Single(_subscriptions);
        Assert.Equal(AccessControlDeclarationSubscriptions.SubscriptionIdFor("Application"), subscription.Id);
        Assert.NotEqual("Application", subscription.Id.Value);
        Assert.Equal([typeof(AccessControlDeclared).GetEventType().Id], subscription.EventTypes);
        Assert.Empty(subscription.NamedTags);
    }
}
#endif
