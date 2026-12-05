// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
namespace Ante.for_AnteRoutingValidator.when_validating;

public class and_the_audience_is_invalid : Specification
{
    [Theory]
    [InlineData(null, "operator")]
    [InlineData("", "operator")]
    [InlineData("  ", "operator")]
    [InlineData(" lobby", "operator")]
    [InlineData("lobby", null)]
    [InlineData("lobby", "")]
    [InlineData("lobby", "  ")]
    [InlineData("lobby", "operator ")]
    void should_reject_missing_blank_or_padded_audiences(string? audience, string? operatorAudience)
    {
        var options = new AnteOptions { Audience = audience, OperatorAudience = operatorAudience };
        Assert.Throws<AnteAudienceInvalid>(() => AnteRoutingValidator.Validate(options));
    }

    [Fact]
    void should_accept_named_audiences() => AnteRoutingValidator.Validate(new AnteOptions { Audience = "lobby", OperatorAudience = "operator" });
}
#endif
