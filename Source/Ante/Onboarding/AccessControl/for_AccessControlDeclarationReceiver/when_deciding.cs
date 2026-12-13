// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Identity.AccessControl.Contracts;
using RoleName = Ante.Contracts.Invitations.RoleName;

namespace Ante.Onboarding.AccessControl.for_AccessControlDeclarationReceiver;

public class when_deciding : Specification
{
    static readonly AccessControlDeclared _declared = new(
        "Production",
        [
            new(new Cratis.Identity.AccessControl.Contracts.RoleName("Maintainer"), "Runs the workspace", [], false),
            new(new Cratis.Identity.AccessControl.Contracts.RoleName("Operator"), "Runs the product", [], true),
        ],
        []);

    static readonly AccessControlDeclarationReceived _recorded = new(7, "Production", [new(new RoleName("Maintainer"), false)]);

    [Fact]
    void should_record_the_first_declaration_with_each_role_and_whether_it_is_operator_only()
    {
        var fact = AccessControlDeclarationReceiver.Decide(null, _declared, 3);
        Assert.Equal(
            [new DeclaredRoleReceived(new RoleName("Maintainer"), false), new DeclaredRoleReceived(new RoleName("Operator"), true)],
            fact!.Roles);
    }

    [Fact]
    void should_record_a_later_declaration() =>
        Assert.Equal(8UL, AccessControlDeclarationReceiver.Decide(_recorded, _declared, 8)!.InboxSequenceNumber.Value);

    [Fact]
    void should_record_nothing_for_a_redelivered_or_older_declaration()
    {
        Assert.Null(AccessControlDeclarationReceiver.Decide(_recorded, _declared, 7));
        Assert.Null(AccessControlDeclarationReceiver.Decide(_recorded, _declared, 5));
    }
}
#endif
