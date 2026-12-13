// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
namespace Ante.Onboarding.AccessControl.for_AccessControlDeclarationSubscriptions.when_initializing;

public class and_no_declaration_store_is_configured : given.a_lobby
{
    Task Because() => _routing.Initialize(_options);

    [Fact] void should_register_no_reactor() => Assert.Empty(_reactors);

    [Fact] void should_subscribe_to_nothing() => Assert.Empty(_subscriptions);

    [Fact] async Task should_be_ready() => Assert.Null(await _routing.GetReadinessFailure(_options));
}
#endif
