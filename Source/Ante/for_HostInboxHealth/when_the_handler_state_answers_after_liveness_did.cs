// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Ante.for_HostInboxHealth;

/// <summary>
/// A Chronicle that always answers, only slower than liveness waits, must never add up to an outage.
/// </summary>
public class when_the_handler_state_answers_after_liveness_did : given.a_handler_state_that_does_not_answer
{
    async Task Because()
    {
        await _liveness.CheckHealthAsync(new());
        await AnswerWithAnActiveHandler();

        // The next state call does not answer in time either.
        _original.GetState().Returns(new TaskCompletionSource<ReactorState>().Task);
        _elapsed = TimeSpan.FromMinutes(4);
        _result = await _liveness.CheckHealthAsync(new());
    }

    [Fact] void should_not_count_the_time_between_the_probes_as_an_outage() => _result.Status.ShouldEqual(HealthStatus.Healthy);
}
#endif
