// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
namespace Ante.for_PathBaseValidator;

public class when_validating : Specification
{
    static Exception? ErrorFor(string pathBase) => Cratis.Specifications.Catch.Exception(() => PathBaseValidator.Validate(new AnteOptions { PathBase = pathBase }));

    [Fact] void should_accept_the_root() => ErrorFor(string.Empty).ShouldBeNull();
    [Fact] void should_accept_a_path() => ErrorFor("/lobby").ShouldBeNull();
    [Fact] void should_accept_nested_segments() => ErrorFor("/onboarding/lobby").ShouldBeNull();
    [Fact] void should_accept_a_path_that_shares_only_part_of_a_reserved_segment() => ErrorFor("/healthz-lobby").ShouldBeNull();

    [Fact]
    void should_normalize_null_to_empty()
    {
        var options = new AnteOptions { PathBase = null! };
        PathBaseValidator.Validate(options);
        options.PathBase.ShouldEqual(string.Empty);
    }

    [Theory]
    [InlineData("/healthz")]
    [InlineData("/Healthz/ready")]
    [InlineData("/_invite")]
    [InlineData("/_invite/exchange")]
    [InlineData("/.well-known/ante")]
    void should_refuse_a_path_that_overlaps_a_root_route(string pathBase) => ErrorFor(pathBase).ShouldBeOfExactType<AntePathBaseInvalid>();

    [Fact] void should_refuse_a_trailing_newline() => ErrorFor("/lobby\n").ShouldBeOfExactType<AntePathBaseInvalid>();
    [Fact] void should_refuse_a_trailing_slash() => ErrorFor("/lobby/").ShouldBeOfExactType<AntePathBaseInvalid>();
    [Fact] void should_refuse_a_path_without_a_leading_slash() => ErrorFor("lobby").ShouldBeOfExactType<AntePathBaseInvalid>();
    [Fact] void should_refuse_another_host() => ErrorFor("//evil.example.com").ShouldBeOfExactType<AntePathBaseInvalid>();
    [Fact] void should_refuse_a_dot_segment() => ErrorFor("/lobby/..").ShouldBeOfExactType<AntePathBaseInvalid>();
    [Fact] void should_refuse_markup() => ErrorFor("/lobby\"><script>").ShouldBeOfExactType<AntePathBaseInvalid>();
}
#endif
