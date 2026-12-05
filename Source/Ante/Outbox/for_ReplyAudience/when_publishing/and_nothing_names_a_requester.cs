// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
namespace Ante.Outbox.for_ReplyAudience.when_publishing;

public class and_nothing_names_a_requester : given.an_outbox_capturing_tags
{
    Exception? _error;

    async Task Because()
    {
        try
        {
            await Publish();
        }
        catch (Exception error)
        {
            _error = error;
        }
    }

    [Fact] void should_refuse_to_publish_an_unaddressed_reply() => Assert.IsType<MissingAudience>(_error);
}
#endif
