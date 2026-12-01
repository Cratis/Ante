// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
namespace Ante.Organization.for_TenantNameDerivation.when_deriving;

public class and_the_name_contains_spaces : Specification
{
    [Fact]
    void should_turn_each_space_into_a_separator() =>
        Assert.Equal("Acme-Corporation", TenantNameDerivation.From("Acme Corporation").Value);

    [Fact]
    void should_keep_every_other_character_as_typed() =>
        Assert.Equal("Zoë-&-Sons", TenantNameDerivation.From("Zoë & Sons").Value);
}
#endif
