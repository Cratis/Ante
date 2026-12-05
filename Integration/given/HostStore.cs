// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Ante.Contracts.Legal;
using Ante.Contracts.Organization;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.EventStoreSubscriptions;
using Cratis.Chronicle.Registrations;
using Cratis.Serialization;

namespace Ante.Integration.given;

/// <summary>
/// A minimal host product: its own Chronicle event store that publishes Ante's inbound contracts to its outbox and
/// receives Ante's outbound contracts in <c>inbox-{ante store}</c> through an event store subscription - the same
/// wiring a real host (Direct, Studio) has, with nothing but a Chronicle client.
/// </summary>
public sealed class HostStore : IAsyncDisposable
{
    static readonly Type[] _outboundContracts =
    [
        typeof(InvitationTokenIssued),
        typeof(InvitationRejected),
        typeof(InvitationToJoinTenantAccepted),
        typeof(InvitationToCreateTenantAccepted),
        typeof(LegalTermsAccepted),
        typeof(LegalDocumentSetActivated),
        typeof(OrganizationRegistrationCompleted),
        typeof(Ante.Contracts.Onboarding.OnboardingProvisioningConfirmed),
    ];

    // Every request the host sends is addressed to the lobby, and the lobby addresses its replies back to the host.
    public const string LobbyAudience = "lobby";
    public const string HostAudience = "host";

    readonly ChronicleClient _client;
    readonly IEventStore _store;
    readonly string _anteStore;

    HostStore(ChronicleClient client, IEventStore store, string name, string anteStore)
    {
        _client = client;
        _store = store;
        _anteStore = anteStore;
        Name = name;
    }

    public string Name { get; }

    public IEventSequence Outbox => _store.GetEventSequence(EventSequenceId.Outbox);

    public IEventSequence InboxFromAnte => _store.GetEventSequence(new EventSequenceId($"{EventSequenceId.InboxPrefix}{_anteStore}"));

    /// <summary>
    /// Gets the kernel services of this host's connection, which reach any event store on the kernel - including Ante's
    /// while Ante is stopped.
    /// </summary>
    public Cratis.Chronicle.Contracts.IServices KernelServices => KernelObservers.Services(_store);

    public static async Task<HostStore> Connect(ChronicleInfrastructure infrastructure, string name, string anteStore)
    {
        // Camel case, like an Arc host: the kernel stores whatever the producing client serialized, and Ante
        // deserializes host outbox content with its own camel-case serializer.
        var client = new ChronicleClient(
            ChronicleOptions.FromConnectionString(infrastructure.ChronicleConnectionString),
            new HostArtifacts(),
            namingPolicy: new CamelCaseNamingPolicy());
        var store = await client.GetEventStore(name);
        var registration = await store.WaitForRegistration(TimeSpan.FromSeconds(30));
        if (!registration.IsSuccess)
        {
            throw new InvalidOperationException($"Host store {name} did not register its contract event types.", registration.Failure);
        }

        await store.Subscriptions.Subscribe(
            new EventStoreSubscriptionId(anteStore),
            anteStore,
            definition =>
            {
                definition.ForAudience(HostAudience);
                foreach (var type in _outboundContracts)
                {
                    definition.WithEventType(type.GetEventType().Id);
                }
            });

        return new(client, store, name, anteStore);
    }

    public async Task Publish(Guid invitationId, object @event, Guid? subject = default, Guid? correlationId = default)
    {
        var appendedSubject = subject is null ? null : new Subject(subject.Value.ToString());
        using var addressed = Addressed();
        var result = correlationId is null
            ? await Outbox.Append(invitationId.ToString(), @event, subject: appendedSubject)
            : await Outbox.Append(invitationId.ToString(), @event, correlationId: correlationId.Value, subject: appendedSubject);
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException($"Host {Name} failed to publish {@event.GetType().Name} for {invitationId}.");
        }
    }

    public async Task Publish(string rawEventSourceId, object @event)
    {
        using var addressed = Addressed();
        await Outbox.Append(rawEventSourceId, @event);
    }

    static IDisposable Addressed() => new Scopes(EventTags.Audience(LobbyAudience), EventTags.Scope(Ante.Contracts.AudienceTags.From, HostAudience));

    /// <summary>
    /// Everything Ante has delivered to this host for one event source, in delivery order.
    /// </summary>
    public async Task<IReadOnlyList<AppendedEvent>> ReceivedFromAnte(string eventSourceId) =>
        await InboxFromAnte.GetForEventSourceIdAndEventTypes(eventSourceId, _outboundContracts.Select(type => type.GetEventType()));

    public async Task<TEvent> WaitForFromAnte<TEvent>(string eventSourceId, TimeSpan? timeout = default)
    {
        try
        {
            return await Eventually.Get(
                async () => (await ReceivedFromAnte(eventSourceId)).Select(appended => appended.Content).OfType<TEvent>().FirstOrDefault(),
                timeout,
                $"{typeof(TEvent).Name} for {eventSourceId} in {Name}'s inbox");
        }
        catch (TimeoutException timeout_)
        {
            var received = await ReceivedFromAnte(eventSourceId);
            var seen = string.Join(", ", received.Select(appended => $"{appended.Context.EventType} as {appended.Content?.GetType().Name ?? "null"}"));
            throw new TimeoutException($"{timeout_.Message} Received so far: [{seen}].", timeout_);
        }
    }

    /// <summary>
    /// Waits until this host's client reaches the kernel again after a kernel restart.
    /// </summary>
    /// <remarks>
    /// While the kernel is down the client's watchdog keeps reconnecting in the background, and a call made within
    /// the back-off after a failed attempt fails at once with <see cref="ConnectionUnavailable"/> - the client asks
    /// the caller to retry. A host keeps working after an outage by retrying; so does this.
    /// </remarks>
    /// <param name="timeout">How long to wait; <see cref="Eventually.DefaultTimeout"/> by default.</param>
    /// <returns>Awaitable task.</returns>
    public Task WaitUntilConnected(TimeSpan? timeout = default) =>
        Eventually.Until(
            async () =>
            {
                try
                {
                    await ReceivedFromAnte("connection-probe");
                    return true;
                }
                catch (ConnectionUnavailable)
                {
                    return false;
                }
            },
            timeout,
            $"host {Name} reconnecting to the restarted kernel");

    public async ValueTask DisposeAsync()
    {
        await _store.Subscriptions.Unsubscribe(new EventStoreSubscriptionId(_anteStore));
        _client.Dispose();
    }

    sealed class Scopes(params IDisposable[] scopes) : IDisposable
    {
        public void Dispose()
        {
            foreach (var scope in scopes.Reverse())
            {
                scope.Dispose();
            }
        }
    }
}
