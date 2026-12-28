// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
namespace Ante.for_HostInboxHealth.given;

public class a_handler_state_that_does_not_answer : registered_health_checks
{
    readonly TaskCompletionSource<ReactorState> _pending = new(TaskCreationOptions.RunContinuationsAsynchronously);

    void Establish() => _original.GetState().Returns(_pending.Task);

    protected async Task AnswerWithAnActiveHandler()
    {
        // The checks share the one probe in flight, so this is the probe they gave up waiting for.
        var probe = _routing.GetReadinessFailure(_options);
        _pending.SetResult(ActiveState());
        await probe;
    }

    void Destroy() => _pending.TrySetResult(ActiveState());
}
#endif
