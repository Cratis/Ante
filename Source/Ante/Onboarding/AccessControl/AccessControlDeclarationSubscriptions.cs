// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventStoreSubscriptions;
using Cratis.Chronicle.Registrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using AccessControlDeclared = Cratis.Identity.AccessControl.Contracts.AccessControlDeclared;

namespace Ante.Onboarding.AccessControl;

/// <summary>
/// Binds the outbox of each configured declaration store to its own runtime reactor on Ante's configured store and namespace,
/// which keeps the store's latest <see cref="AccessControlDeclared"/> through <see cref="AccessControlDeclarationReceiver"/>.
/// Initialized in the background after Chronicle connects, like the host inboxes; the client retains runtime registrations
/// across reconnects. Nothing is registered when no declaration store is configured.
/// </summary>
/// <param name="client">The Chronicle client for Ante's configured event store.</param>
/// <param name="scopeFactory">Creates a scope per delivery for Chronicle's event serializer.</param>
/// <param name="logger">The receiver's logger.</param>
public class AccessControlDeclarationSubscriptions(
    IChronicleClient client,
    IServiceScopeFactory scopeFactory,
    ILogger<AccessControlDeclarationReceiver> logger)
{
    const string ReactorIdPrefix = "Ante.Onboarding.AccessControl.AccessControlDeclarationReactor";
    readonly HashSet<string> _registeredReactors = [with(StringComparer.Ordinal)];
    readonly HashSet<string> _subscribed = [with(StringComparer.Ordinal)];
    readonly Lock _readinessLock = new();
    IEventStore? _registeredStore;
    bool _initialized;
    Task<string?>? _readinessProbe;

    /// <summary>Gets the stable cursor identity for a declaration store.</summary>
    /// <param name="source">The declaration store.</param>
    /// <returns>The reactor id.</returns>
    public static ReactorId ReactorIdFor(string source) => new($"{ReactorIdPrefix}.{source}");

    /// <summary>Gets the store's inbox sequence, shared with any host inbox from the same store.</summary>
    /// <param name="source">The declaration store.</param>
    /// <returns>The inbox id.</returns>
    public static EventSequenceId InboxFor(string source) => new($"{EventSequenceId.InboxPrefix}{source}");

    /// <summary>
    /// Gets the durable subscription identity. It differs from the host inbox subscription of the same store, so each keeps its
    /// own event types and audience filter.
    /// </summary>
    /// <param name="source">The declaration store.</param>
    /// <returns>The subscription id.</returns>
    public static EventStoreSubscriptionId SubscriptionIdFor(string source) => new($"{source}.AccessControlDeclarations");

    /// <summary>Describes the configured declaration inboxes without including dependency error details.</summary>
    /// <param name="options">Validated startup options.</param>
    /// <param name="reason">The safe reason for unavailability.</param>
    /// <returns>The configured store and reactor identities.</returns>
    public static string UnavailableInboxes(AnteOptions options, string reason = "handler missing or registration incomplete") =>
        string.Join("; ", AccessControlOnboardingOptions.StoresOf(options.Onboarding).Select(source => Describe(source, reason)));

    /// <summary>Registers the reactor and subscription of every declaration store once for the client store instance.</summary>
    /// <param name="options">Validated startup options.</param>
    /// <param name="cancellationToken">Stops waiting when the host shuts down.</param>
    /// <returns>Awaitable registration.</returns>
    /// <exception cref="InvalidOperationException">Chronicle artifact registration failed.</exception>
    public async Task Initialize(AnteOptions options, CancellationToken cancellationToken = default)
    {
        var stores = AccessControlOnboardingOptions.StoresOf(options.Onboarding);
        lock (_readinessLock)
        {
            _initialized = false;
            _readinessProbe = null;
        }

        if (stores.Count == 0)
        {
            lock (_readinessLock)
            {
                _initialized = true;
            }

            return;
        }

        var store = await client.GetEventStore(options.EventStore, options.Namespace).WaitAsync(cancellationToken);
        var outcome = await store.WaitForRegistration(TimeSpan.FromSeconds(30)).WaitAsync(cancellationToken);
        if (!outcome.IsSuccess)
        {
            throw new InvalidOperationException("Chronicle artifact registration did not succeed for the access-control declarations.", outcome.Failure);
        }

        lock (_readinessLock)
        {
            if (!ReferenceEquals(_registeredStore, store))
            {
                _registeredStore = store;
                _registeredReactors.Clear();
                _subscribed.Clear();
            }
        }

        foreach (var source in stores)
        {
            if (!_registeredReactors.Contains(source))
            {
                await RegisterReactor(store, source, cancellationToken);
                lock (_readinessLock)
                {
                    _registeredReactors.Add(source);
                }
            }

            if (_subscribed.Contains(source))
            {
                continue;
            }

            // Registration opens the observation stream; subscribing after it prevents delivering before there is a consumer.
            await store.Subscriptions.Subscribe(SubscriptionIdFor(source), source, definition => definition.WithEventType<AccessControlDeclared>())
                .WaitAsync(cancellationToken);
            lock (_readinessLock)
            {
                _subscribed.Add(source);
            }
        }

        lock (_readinessLock)
        {
            _initialized = true;
        }
    }

    /// <summary>Gets a safe description of an unavailable declaration inbox, or null when ready or none is configured.</summary>
    /// <param name="options">Validated startup options.</param>
    /// <returns>The declaration store, reactor and reason for unavailability.</returns>
    public Task<string?> GetReadinessFailure(AnteOptions options)
    {
        if (AccessControlOnboardingOptions.StoresOf(options.Onboarding).Count == 0)
        {
            return Task.FromResult<string?>(null);
        }

        // One state call at a time: the handler's GetState takes no cancellation token.
        lock (_readinessLock)
        {
            if (!_initialized)
            {
                return Task.FromResult<string?>(UnavailableInboxes(options));
            }

            if (_readinessProbe?.IsCompleted != false)
            {
                _readinessProbe = Task.Run(() => CheckReadiness(options));
            }

            return _readinessProbe;
        }
    }

    static string Describe(string source, string reason) => $"Access-control declaration store '{source}', reactor '{ReactorIdFor(source)}': {reason}.";

    static async Task<string?> CheckInbox(IEventStore store, string source)
    {
        try
        {
            // Synchronous lookup, as for the host inboxes: substitutes cannot stub the default interface overload.
#pragma warning disable MA0042 // Do not use blocking calls in an async method
            var handler = store.Reactors.GetHandlerById(ReactorIdFor(source));
#pragma warning restore MA0042
            var state = await handler.GetState();
            return state.IsSubscribed && state.RunningState is ObserverRunningState.Active or ObserverRunningState.Replaying
                ? null
                : Describe(source, $"handler not running (subscribed: {state.IsSubscribed}, state: {state.RunningState})");
        }
        catch (UnknownReactorId)
        {
            return Describe(source, "handler missing");
        }
        catch (Exception)
        {
            // Dependency exception text may contain connection details. Report only the route identity.
            return Describe(source, "handler state unavailable");
        }
    }

    Task<IReactorHandler> RegisterReactor(IEventStore store, string source, CancellationToken cancellationToken)
    {
        var receiver = new AccessControlDeclarationReceiver(store, logger);
        return store.Reactors.Register(
            ReactorIdFor(source),
            definition => definition.OnEventSequence(InboxFor(source))
                .WithEventType(store.EventTypes.GetEventTypeFor(typeof(AccessControlDeclared))),
            async (delivery, _) =>
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var serializer = scope.ServiceProvider.GetRequiredService<IEventSerializer>();
                var declared = (AccessControlDeclared)await serializer.Deserialize(typeof(AccessControlDeclared), delivery.Content);
                await receiver.Receive(declared, delivery.Context, source);
            }).WaitAsync(cancellationToken);
    }

    async Task<string?> CheckReadiness(AnteOptions options)
    {
        IEventStore store;
        var stores = AccessControlOnboardingOptions.StoresOf(options.Onboarding);
        lock (_readinessLock)
        {
            if (!_initialized || _registeredReactors.Count != stores.Count)
            {
                return UnavailableInboxes(options);
            }

            store = _registeredStore!;
        }

        foreach (var source in stores)
        {
            // Chronicle replaces registered handlers on reconnect; resolve the current one each time.
            if (await CheckInbox(store, source) is { } failure)
            {
                return failure;
            }
        }

        return null;
    }
}
