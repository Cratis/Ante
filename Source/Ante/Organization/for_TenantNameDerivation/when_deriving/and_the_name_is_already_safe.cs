// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
namespace Ante.Organization.for_TenantNameDerivation.when_deriving;

/// <summary>
/// The invariant every stored claim, host reservation and provisioned tenant depends on: deriving a name
/// the character rule already accepted changes nothing about it. Deliberately includes the shapes a
/// "tidier" derivation would have altered - mixed casing, a repeated separator and a leading separator.
/// </summary>
public class and_the_name_is_already_safe : Specification
{
    [Theory]
    [InlineData("Acme")]
    [InlineData("acme-corp")]
    [InlineData("ACME")]
    [InlineData("a--b")]
    [InlineData("-acme")]
    [InlineData("acme-")]
    [InlineData("Zoë")]
    [InlineData("田中")]
    [InlineData("O'Brien")]
    [InlineData("acme_corp")]
    [InlineData("acme123")]
    void should_return_the_name_unchanged(string name) =>
        Assert.Equal(name, TenantNameDerivation.From(name).Value);
}
#endif
