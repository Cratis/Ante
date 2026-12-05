// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
namespace Ante.for_AnteRoutingValidator.when_validating;

public class and_options_are_left_at_their_defaults : Specification
{
    AnteOptions _options = null!;
    Exception? _result;

    void Establish() => _options = new();

    void Because() => _result = Cratis.Specifications.Catch.Exception(() => AnteRoutingValidator.Validate(_options));

    [Fact] void should_refuse_to_start_without_an_audience() => Assert.IsType<AnteAudienceInvalid>(_result);
}
#endif
