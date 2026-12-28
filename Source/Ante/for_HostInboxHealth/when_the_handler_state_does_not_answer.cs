// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using System.Diagnostics;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Ante.for_HostInboxHealth;

public class when_the_handler_state_does_not_answer : given.a_handler_state_that_does_not_answer
{
    TimeSpan _answeredIn;
    HealthCheckResult _afterGracePeriod;

    async Task Because()
    {
        var started = Stopwatch.GetTimestamp();
        _result = await _liveness.CheckHealthAsync(new());
        _answeredIn = Stopwatch.GetElapsedTime(started);

        _elapsed = TimeSpan.FromMinutes(3) + TimeSpan.FromTicks(1);
        _afterGracePeriod = await _liveness.CheckHealthAsync(new());
    }

    [Fact] void should_stay_live_within_the_grace_period() => _result.Status.ShouldEqual(HealthStatus.Healthy);
    [Fact] void should_not_wait_for_the_readiness_bound() => (_answeredIn < AnteHealthChecks.DependencyTimeout - TimeSpan.FromSeconds(1)).ShouldBeTrue();
    [Fact] void should_request_a_restart_after_the_grace_period() => _afterGracePeriod.Status.ShouldEqual(HealthStatus.Unhealthy);
}
#endif
