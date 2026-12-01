// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
namespace Ante.Organization.for_TenantNameDerivation.when_deriving;

public class and_the_name_contains_characters_a_namespace_cannot_hold : Specification
{
    [Theory]
    [InlineData('/')]
    [InlineData('\\')]
    [InlineData('.')]
    [InlineData('"')]
    [InlineData('$')]
    [InlineData('*')]
    [InlineData('<')]
    [InlineData('>')]
    [InlineData(':')]
    [InlineData('|')]
    [InlineData('?')]
    [InlineData('+')]
    [InlineData('\0')]
    void should_map_it_one_for_one_to_a_separator(char character) =>
        Assert.Equal("Acme-Corp", TenantNameDerivation.From($"Acme{character}Corp").Value);

    [Fact]
    void should_map_each_occurrence_separately_rather_than_collapsing_them() =>
        Assert.Equal("Acme--Corp", TenantNameDerivation.From("Acme/.Corp").Value);
}
#endif
