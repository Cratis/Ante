// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;
using AccessControlDeclared = Cratis.Identity.AccessControl.Contracts.AccessControlDeclared;

namespace Ante.Onboarding.AccessControl;

/// <summary>
/// A role the application declares, as Ante keeps it.
/// </summary>
/// <param name="Name">The role, compared ordinally.</param>
/// <param name="OperatorOnly">Whether only the operator may grant it; an invitation never can.</param>
public record DeclaredRoleReceived(RoleName Name, bool OperatorOnly);

/// <summary>
/// The latest access-control declaration Ante has received from one declaration store, recorded on Ante's own event log
/// under <see cref="AccessControlDeclarationReceiver.StreamFor"/>.
/// </summary>
/// <param name="InboxSequenceNumber">The declaration's sequence number within the store's inbox.</param>
/// <param name="Environment">The environment the application reported the declaration for.</param>
/// <param name="Roles">The declared roles.</param>
[EventType]
public record AccessControlDeclarationReceived(EventSequenceNumber InboxSequenceNumber, string Environment, IReadOnlyList<DeclaredRoleReceived> Roles);

/// <summary>
/// Keeps the latest <see cref="AccessControlDeclared"/> per declaration store on Ante's event log, and reads the declared roles
/// an invitation may grant from it.
/// </summary>
/// <param name="store">Ante's event store.</param>
/// <param name="logger">Logs recorded declarations.</param>
public class AccessControlDeclarationReceiver(IEventStore store, ILogger<AccessControlDeclarationReceiver> logger)
{
    static readonly EventType[] _eventTypes = [typeof(AccessControlDeclarationReceived).GetEventType()];

    /// <summary>
    /// Gets the local stream holding the declarations received from a store.
    /// </summary>
    /// <param name="sourceStore">The declaration store.</param>
    /// <returns>The event source id.</returns>
    public static EventSourceId StreamFor(string sourceStore) => new($"access-control-declaration:{sourceStore}");

    /// <summary>
    /// Decides what to record for a delivered declaration: nothing when the latest recorded one is the same delivery or a later
    /// one, so a redelivery or replay changes nothing and an older declaration never replaces a newer one.
    /// </summary>
    /// <param name="latest">The latest declaration recorded for the store, if any.</param>
    /// <param name="declared">The delivered declaration.</param>
    /// <param name="inboxNumber">The delivery's sequence number within the store's inbox.</param>
    /// <returns>The fact to record, or null.</returns>
    public static AccessControlDeclarationReceived? Decide(AccessControlDeclarationReceived? latest, AccessControlDeclared declared, EventSequenceNumber inboxNumber)
    {
        if (latest is not null && latest.InboxSequenceNumber.Value >= inboxNumber.Value)
        {
            return null;
        }

        var roles = (declared.Roles ?? [])
            .Where(role => !string.IsNullOrWhiteSpace(role.Name?.Value))
            .Select(role => new DeclaredRoleReceived(new RoleName(role.Name.Value), role.OperatorOnly))
            .ToArray();
        return new(inboxNumber, declared.Environment ?? string.Empty, roles);
    }

    /// <summary>
    /// Gets the declared roles an invitation may grant: those not operator only in the latest declaration of every configured
    /// store.
    /// </summary>
    /// <param name="eventStore">Ante's event store.</param>
    /// <param name="onboarding">The onboarding contract.</param>
    /// <returns>The grantable declared roles, empty until a declaration arrives, or null when no declaration store is configured.</returns>
    public static async Task<IReadOnlySet<string>?> Grantable(IEventStore eventStore, OnboardingOptions onboarding)
    {
        var stores = AccessControlOnboardingOptions.StoresOf(onboarding);
        if (stores.Count == 0)
        {
            return null;
        }

        var grantable = new HashSet<string>(StringComparer.Ordinal);
        foreach (var source in stores)
        {
            var history = await eventStore.EventLog.GetForEventSourceIdAndEventTypes(StreamFor(source), _eventTypes);
            if (Latest(history) is { } latest)
            {
                grantable.UnionWith(latest.Roles.Where(role => !role.OperatorOnly).Select(role => role.Name.Value));
            }
        }

        return grantable;
    }

    /// <summary>
    /// Records a delivered declaration as the store's latest, unless a later one is already recorded.
    /// </summary>
    /// <param name="declared">The delivered declaration.</param>
    /// <param name="context">The inbox delivery's context.</param>
    /// <param name="sourceStore">The declaration store whose inbox delivered it.</param>
    /// <exception cref="AccessControlDeclarationNotRecorded">The local append did not commit; Chronicle must retry.</exception>
    /// <returns>Awaitable task.</returns>
    public async Task Receive(AccessControlDeclared declared, EventContext context, string sourceStore)
    {
        var stream = StreamFor(sourceStore);
        var history = await store.EventLog.GetForEventSourceIdAndEventTypes(stream, _eventTypes);
        var fact = Decide(Latest(history), declared, context.SequenceNumber);
        if (fact is null)
        {
            return;
        }

        var tail = history.Count == 0 ? EventSequenceNumber.BeforeFirst : history[^1].Context.SequenceNumber;
        var result = await store.EventLog.Append(stream, fact, concurrencyScope: new(tail, stream, EventTypes: _eventTypes));
        if (!result.IsSuccess)
        {
            throw new AccessControlDeclarationNotRecorded(sourceStore);
        }

        logger.LogDeclarationRecorded(sourceStore, fact.Environment, fact.Roles.Count);
    }

    static AccessControlDeclarationReceived? Latest(IReadOnlyList<AppendedEvent> history) =>
        history.Select(entry => entry.Content).OfType<AccessControlDeclarationReceived>().LastOrDefault();
}

/// <summary>
/// The exception that is thrown when a delivered declaration could not be recorded; the delivery must retry.
/// </summary>
/// <param name="sourceStore">The declaration store.</param>
public class AccessControlDeclarationNotRecorded(string sourceStore) : Exception($"Could not record the access-control declaration from store '{sourceStore}'.");
