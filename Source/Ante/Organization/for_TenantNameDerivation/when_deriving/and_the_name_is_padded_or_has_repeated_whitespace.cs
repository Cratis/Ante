// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
namespace Ante.Organization.for_TenantNameDerivation.when_deriving;

public class and_the_name_is_padded_or_has_repeated_whitespace : Specification
{
    [Fact]
    void should_trim_the_padding() =>
        Assert.Equal("Acme-Corporation", TenantNameDerivation.From("   Acme Corporation   ").Value);

    [Fact]
    void should_turn_a_whole_run_of_whitespace_into_one_separator() =>
        Assert.Equal("Acme-Corporation", TenantNameDerivation.From("Acme   Corporation").Value);

    [Fact]
    void should_leave_nothing_when_nothing_was_typed() =>
        Assert.Equal(TenantName.NotSet, TenantNameDerivation.From("   "));
}
#endif
