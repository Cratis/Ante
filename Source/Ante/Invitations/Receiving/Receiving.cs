// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Ante.Contracts.Legal;
using Ante.Contracts.Onboarding;
using Ante.Contracts.Organization;
using Ante.Invitations.Accepting;
using Ante.Invitations.Issuing;
using Ante.Invitations.OrganizationSetup;
using Ante.Invitations.UserSetup;
using Ante.Legal.Receiving;
using Ante.Onboarding.Provisioning;
using Ante.Organization.Names;
using Ante.Organization.Registration.Review;
using Ante.Outbox;
using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.Reactors;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Ante.Invitations.Receiving;

/// <summary>
/// Event appended locally when a join-tenant invitation is received from the host.
/// </summary>
/// <param name="Email">The email address of the invited user.</param>
/// <param name="TenantName">The name of the existing tenant to join.</param>
/// <param name="Roles">The roles the user is being invited into.</param>
/// <param name="InviteeName">The name of the invited person, when the host gave it.</param>
/// <param name="InviterName">The name of the person who sent the invitation, when the host gave it.</param>
/// <param name="Message">The personal message from the inviter, when the host gave one.</param>
/// <param name="Language">The language to write the invitation email in, when the host gave it.</param>
#pragma warning disable CHR0012 // The details are what the host chose to give with the request.
[EventType]
public record JoinTenantInvitationReceived(
    Email Email,
    TenantName TenantName,
    IReadOnlyList<RoleName> Roles,
    InviteeName? InviteeName = null,
    InviterName? InviterName = null,
    InvitationMessage? Message = null,
    string? Language = null);
#pragma warning restore CHR0012

/// <summary>
/// Event appended locally when a create-tenant invitation is received from the host.
/// </summary>
/// <param name="Email">The email address of the invited user.</param>
/// <param name="Roles">The roles the user will hold in the new tenant.</param>
/// <param name="InviteeName">The name of the invited person, when the host gave it.</param>
/// <param name="InviterName">The name of the person who sent the invitation, when the host gave it.</param>
/// <param name="Message">The personal message from the inviter, when the host gave one.</param>
/// <param name="Language">The language to write the invitation email in, when the host gave it.</param>
#pragma warning disable CHR0012 // The details are what the host chose to give with the request.
[EventType]
public record CreateTenantInvitationReceived(
    Email Email,
    IReadOnlyList<RoleName> Roles,
    InviteeName? InviteeName = null,
    InviterName? InviterName = null,
    InvitationMessage? Message = null,
    string? Language = null);
#pragma warning restore CHR0012

/// <summary>
/// Event appended locally when an invitation revocation is received from the host.
/// </summary>
[EventType]
public record InvitationRevocationReceived;

/// <summary>
/// Event appended locally when the host asks for a fresh token for a pending invitation.
/// </summary>
/// <param name="InboxSequenceNumber">The sequence number of the host's request in its source inbox, so a redelivery is not mistaken for a second request.</param>
/// <param name="SourceStore">The source store whose inbox delivered the request.</param>
[EventType]
public record InvitationReissueReceived(EventSequenceNumber InboxSequenceNumber, string SourceStore);

/// <summary>
/// Identifies the host inbox event that created a local invitation receipt, so a retry of the same
/// delivery is not mistaken for a new invitation using the same id.
/// </summary>
/// <param name="InboxSequenceNumber">The sequence number of the original host inbox event.</param>
[EventType]
public record InvitationInboxEventRecorded(EventSequenceNumber InboxSequenceNumber);

/// <summary>Identifies an inbox receipt from a non-Direct host store.</summary>
/// <param name="InboxSequenceNumber">The sequence number within that source inbox.</param>
/// <param name="SourceStore">The source store that owns the inbox.</param>
[EventType]
public record InvitationSourceInboxEventRecorded(EventSequenceNumber InboxSequenceNumber, string SourceStore);

/// <summary>
/// Handles invitations delivered by a runtime reactor from one configured host inbox.
/// This is not a discovered Chronicle reactor; <see cref="IncomingInvitationSubscriptions"/> owns observation.
/// </summary>
/// <param name="eventStore">Ante's event store for recording receipts and publishing rejections.</param>
/// <param name="logger">The warning logger for invalid invitation ids.</param>
/// <param name="exchange">The selected exchange mode.</param>
/// <param name="sourceStore">The host store whose inbox delivered this event.</param>
/// <param name="legalReceiver">The optional legal-set receiver for configured inbox deliveries.</param>
/// <param name="reviewReceiver">The optional receiver of review decisions, present when sign-ups are held for review.</param>
/// <param name="provisioningReceiver">The receiver of host provisioning confirmations.</param>
/// <param name="operatorAudience">The audience to address a rejection to when the request names no requester; <see langword="null"/> leaves it unaddressed.</param>
/// <param name="hostProvisioningReceiver">The receiver of host-signed provisioning outcomes, present when durable host outcomes are required.</param>
/// <param name="erasureReceiver">Erases an invitation's copy in Ante when the host asks; without it an erasure request is not deliverable.</param>
public class IncomingInvitationReactor(IEventStore eventStore, ILogger<IncomingInvitationReactor> logger, IOptions<InvitationExchangeConfig> exchange, string sourceStore = InboxSourceStore.Name, LegalDocumentSetReceiver? legalReceiver = null, RegistrationReviewReceiver? reviewReceiver = null, ProvisioningCompletionReceiver? provisioningReceiver = null, string? operatorAudience = null, HostProvisioningOutcomeReceiver? hostProvisioningReceiver = null, InvitationErasureReceiver? erasureReceiver = null)
{
    static readonly Type[] _deliverableEventTypes =
    [
        typeof(UserInvitedToJoinTenant),
        typeof(UserInvitedToCreateTenant),
        typeof(InvitationRevoked),
        typeof(InvitationReissueRequested),
        typeof(InvitationErasureRequested),
        typeof(OrganizationNameReserved),
        typeof(OrganizationNameReleased),
        typeof(LegalDocumentSetPublished),
        typeof(OrganizationRegistrationApproved),
        typeof(OrganizationRegistrationDeclineRequested),
        typeof(OnboardingProvisioningCompleted),
        typeof(HostProvisioningAttemptStarted),
        typeof(HostProvisioningSucceeded),
        typeof(HostProvisioningFailed),
        typeof(HostProvisioningRequiresNewInvitation),
    ];

    static readonly EventType[] _decisionEventTypes =
    [
        typeof(InvitationInboxEventRecorded).GetEventType(),
        typeof(InvitationSourceInboxEventRecorded).GetEventType(),
        typeof(JoinTenantInvitationReceived).GetEventType(),
        typeof(CreateTenantInvitationReceived).GetEventType(),
        typeof(InvitationRevocationReceived).GetEventType(),
        typeof(UserSetupCompleted).GetEventType(),
        typeof(OrganizationSetupCompleted).GetEventType(),
        typeof(InvitationToJoinTenantAccepted).GetEventType(),
        typeof(InvitationToCreateTenantAccepted).GetEventType(),
    ];

    /// <summary>
    /// Handles join-tenant invitation events by recording them in the local event log.
    /// </summary>
    /// <param name="event">The event.</param>
    /// <param name="context">The event context.</param>
    public async Task<EventsWithConcurrencyScopes?> On(UserInvitedToJoinTenant @event, EventContext context)
    {
        if (!InvitationIdentifier.TryParseCanonical(context.EventSourceId.Value, out _))
        {
            await Reject(context, InvitationRejectionReason.InvalidInvitationId);
            return null;
        }

        var receipt = new JoinTenantInvitationReceived(@event.Email, @event.TenantName, @event.Roles, @event.InviteeName, @event.InviterName, @event.Message, @event.Language);
        var scope = await ScopeForNewInvitation(context, receipt);
        return scope is null ? null : new EventsWithConcurrencyScopes(
            [
                new(context.EventSourceId, receipt) { Subject = context.Subject },
                new(context.EventSourceId, ReceiptMarker(context)),
            ],
            [new(context.EventSourceId, scope)]);
    }

    /// <summary>
    /// Handles create-tenant invitation events by recording them in the local event log.
    /// </summary>
    /// <param name="event">The event.</param>
    /// <param name="context">The event context.</param>
    public async Task<EventsWithConcurrencyScopes?> On(UserInvitedToCreateTenant @event, EventContext context)
    {
        if (!InvitationIdentifier.TryParseCanonical(context.EventSourceId.Value, out _))
        {
            await Reject(context, InvitationRejectionReason.InvalidInvitationId);
            return null;
        }

        var receipt = new CreateTenantInvitationReceived(@event.Email, @event.Roles, @event.InviteeName, @event.InviterName, @event.Message, @event.Language);
        var scope = await ScopeForNewInvitation(context, receipt);
        return scope is null ? null : new EventsWithConcurrencyScopes(
            [
                new(context.EventSourceId, receipt) { Subject = context.Subject },
                new(context.EventSourceId, ReceiptMarker(context)),
            ],
            [new(context.EventSourceId, scope)]);
    }

    /// <summary>
    /// Handles invitation revocation events by recording the revocation locally, which causes the
    /// pending invitation to be removed from the read model.
    /// </summary>
    /// <param name="event">The event.</param>
    /// <param name="context">The event context.</param>
    public InvitationRevocationReceived? On(InvitationRevoked @event, EventContext context) =>
        InvitationIdentifier.TryParseCanonical(context.EventSourceId.Value, out _) ? new() : null;

    /// <summary>Deserializes a delivered host fact and acknowledges it only after its local effect succeeds.</summary>
    /// <param name="delivery">The raw event and its context.</param>
    /// <param name="serializer">Chronicle's scoped event serializer, including concept converters.</param>
    /// <exception cref="InvalidOperationException">The delivered generation or local append was not successful.</exception>
    public async Task Handle(ReactorEvent delivery, IEventSerializer serializer)
    {
        var context = delivery.Context;

        // Everything appended while handling the request remembers who sent it, so the replies can be addressed back.
        using var requester = ReplyAudience.Inbound(context);

        // Delegate reactors do not select a generation or run typed-reactor middleware.
        // These contracts currently have one generation; fail delivery rather than acknowledge an unknown one.
        var content = await Deserialize(delivery, serializer);

        switch (content)
        {
            case LegalDocumentSetPublished published:
                await ReceiveLegal(published, context);
                break;
            case OrganizationNameReserved reserved:
                await Reserve(reserved, context);
                break;
            case OrganizationNameReleased released:
                await Release(released, context);
                break;
            default:
                await ReceiveInvitation(content, context);
                break;
        }
    }

    static bool SameReceipt(object existing, object incoming) => (existing, incoming) switch
    {
        (JoinTenantInvitationReceived first, JoinTenantInvitationReceived second) =>
            first.Email == second.Email && first.TenantName == second.TenantName && first.Roles.SequenceEqual(second.Roles),
        (CreateTenantInvitationReceived first, CreateTenantInvitationReceived second) =>
            first.Email == second.Email && first.Roles.SequenceEqual(second.Roles),
        _ => false,
    };

    static bool IsPending(IReadOnlyList<AppendedEvent> history) =>
        history.Any(entry => entry.Content is JoinTenantInvitationReceived or CreateTenantInvitationReceived) && !HasConcluded(history);

    static bool HasConcluded(IReadOnlyList<AppendedEvent> history) =>
        history.Any(entry => entry.Content is InvitationRevocationReceived or InvitationToJoinTenantAccepted or InvitationToCreateTenantAccepted or
            UserSetupCompleted or OrganizationSetupCompleted);

    static bool IsOnlyUniqueNameViolation(AppendResult result) =>
        result.HasConstraintViolations && !result.HasErrors && !result.HasConcurrencyViolations &&
        result.ConstraintViolations.All(violation => violation.ConstraintName == OrganizationSetupConstraintNames.UniqueOrganizationName);

    static AppendedEvent[] LegacyReceipts(IReadOnlyList<AppendedEvent> history)
    {
        // Before markers existed, the receipt's persisted reactor causation already named its
        // originating inbox sequence and number. Count-based matching can mistake a later inbox
        // delivery for a receipt, particularly when a historical delivery was recorded twice.
        // The first marker follows its receipt in the same append, so that receipt is not legacy.
        var legacy = history.TakeWhile(entry => entry.Content is not (InvitationInboxEventRecorded or InvitationSourceInboxEventRecorded)).ToArray();
        var endsWithMarkedReceipt = legacy.Length < history.Count && legacy.Length > 0 &&
            legacy[^1].Content is JoinTenantInvitationReceived or CreateTenantInvitationReceived;
        return endsWithMarkedReceipt ? legacy[..^1] : legacy;
    }

    static EventType ReceiptTypeFor(EventType deliveredType)
    {
        if (deliveredType == typeof(UserInvitedToJoinTenant).GetEventType())
        {
            return typeof(JoinTenantInvitationReceived).GetEventType();
        }

        return deliveredType == typeof(UserInvitedToCreateTenant).GetEventType()
            ? typeof(CreateTenantInvitationReceived).GetEventType()
            : EventType.Unknown;
    }

    static bool CausedByInboxDelivery(Causation cause, string inboxId, EventContext context)
    {
        if (cause.Type != ReactorHandler.CausationType)
        {
            return false;
        }

        return CausationProperty(cause, ReactorHandler.CausationEventSequenceIdProperty) == inboxId &&
            CausationProperty(cause, ReactorHandler.CausationEventSequenceNumberProperty) == context.SequenceNumber.ToString() &&
            CausationProperty(cause, ReactorHandler.CausationEventTypeIdProperty) == context.EventType.Id.ToString();
    }

    static string? CausationProperty(Causation cause, string name) => cause.Properties.TryGetValue(name, out var value) ? value : null;

    static Task<object> Deserialize(ReactorEvent delivery, IEventSerializer serializer)
    {
        var clrType = _deliverableEventTypes.FirstOrDefault(type => delivery.Context.EventType == type.GetEventType())
            ?? throw new InvalidOperationException($"Unexpected incoming invitation event type {delivery.Context.EventType}.");
        return serializer.Deserialize(clrType, delivery.Content);
    }

    async Task ReceiveInvitation(object content, EventContext context)
    {
        switch (content)
        {
            case UserInvitedToJoinTenant join:
                await AppendReceipt(await On(join, context), context);
                break;
            case UserInvitedToCreateTenant create:
                await AppendReceipt(await On(create, context), context);
                break;
            case InvitationReissueRequested:
                await Reissue(context);
                break;
            case InvitationErasureRequested:
                await Erase(context);
                break;
            case InvitationRevoked revoked:
                await AppendRevocation(revoked, context);
                break;
            default:
                await ReceiveOnboardingOutcome(content, context);
                break;
        }
    }

    async Task ReceiveOnboardingOutcome(object content, EventContext context)
    {
        switch (content)
        {
            case OnboardingProvisioningCompleted:
                await (provisioningReceiver ?? throw new InvalidOperationException("Provisioning completion receiver is not registered.")).Receive(context);
                break;
            case HostProvisioningAttemptStarted or HostProvisioningSucceeded or HostProvisioningFailed or HostProvisioningRequiresNewInvitation:
                await ReceiveHostProvisioningOutcome(content, context);
                break;
            case OrganizationRegistrationApproved:
                await RequireReviewReceiver().Approve(context);
                break;
            case OrganizationRegistrationDeclineRequested declined:
                await RequireReviewReceiver().Decline(declined, context);
                break;
        }
    }

    async Task ReceiveHostProvisioningOutcome(object content, EventContext context)
    {
        // Without durable host outcomes these are not subscribed; a stray one changes nothing.
        if (hostProvisioningReceiver is not null)
        {
            await hostProvisioningReceiver.Receive(content, context);
        }
    }

    RegistrationReviewReceiver RequireReviewReceiver() =>
        reviewReceiver ?? throw new InvalidOperationException("Registration review is not enabled.");

    async Task ReceiveLegal(LegalDocumentSetPublished published, EventContext context)
    {
        if (legalReceiver is null)
        {
            throw new InvalidOperationException("Legal inbox receiver is not registered.");
        }

        await legalReceiver.Receive(published, context, sourceStore);
    }

    async Task AppendRevocation(InvitationRevoked revoked, EventContext context)
    {
        if (On(revoked, context) is not { } receipt)
        {
            return;
        }

        var result = await eventStore.EventLog.Append(
            context.EventSourceId,
            receipt,
            correlationId: context.CorrelationId,
            occurred: context.Occurred,
            subject: context.Subject);
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException($"Failed to record invitation revocation from {sourceStore} for {context.EventSourceId}.");
        }
    }

    async Task AppendReceipt(EventsWithConcurrencyScopes? receipt, EventContext context)
    {
        if (receipt is null)
        {
            return; // Existing receipt or a rejection already durably published to the outbox.
        }

        var result = await eventStore.EventLog.AppendMany(
            receipt.Events,
            correlationId: context.CorrelationId,
            concurrencyScopes: receipt.ConcurrencyScopes.ToDictionary());
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException($"Failed to record invitation from {sourceStore} for {context.EventSourceId}.");
        }
    }

    async Task Erase(EventContext context)
    {
        if (!InvitationIdentifier.TryParseCanonical(context.EventSourceId.Value, out var invitationGuid))
        {
            await Reject(context, InvitationRejectionReason.InvalidInvitationId);
            return;
        }

        var receiver = erasureReceiver ?? throw new InvalidOperationException("Invitation erasure receiver is not registered.");
        await receiver.Erase(new InvitationId(invitationGuid), context);

        // The acknowledgement is published last and once per delivery, so a request interrupted anywhere earlier is
        // retried from the top - every step is idempotent - and the host never hears "done" before it is.
        var delivery = ReactorDelivery.For(
            IncomingInvitationSubscriptions.ReactorIdFor(sourceStore),
            IncomingInvitationSubscriptions.InboxFor(sourceStore),
            context);
        await eventStore.PublishToOutbox(delivery, context, new InvitationErasureAcknowledged(), [], logger, operatorAudience: operatorAudience);
    }

    async Task Reissue(EventContext context)
    {
        if (!InvitationIdentifier.TryParseCanonical(context.EventSourceId.Value, out _))
        {
            await Reject(context, InvitationRejectionReason.InvalidInvitationId);
            return;
        }

        var history = await eventStore.EventLog.GetForEventSourceIdAndEventTypes(
            context.EventSourceId,
            [.. _decisionEventTypes, typeof(InvitationReissueReceived).GetEventType()]);
        if (history.Any(entry => IsHonoredReissue(entry, context)))
        {
            return; // A redelivery of a request that was already honored.
        }

        if (!IsPending(history))
        {
            await Reject(context, InvitationRejectionReason.InvitationNotPending);
            return;
        }

        var tail = history[^1].Context.SequenceNumber;
        var result = await eventStore.EventLog.Append(
            context.EventSourceId,
            new InvitationReissueReceived(context.SequenceNumber, sourceStore),
            correlationId: context.CorrelationId,
            concurrencyScope: new(tail, context.EventSourceId, EventTypes: [.. _decisionEventTypes, typeof(InvitationReissueReceived).GetEventType()]));
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException($"Failed to record invitation reissue from {sourceStore} for {context.EventSourceId}.");
        }
    }

    bool IsHonoredReissue(AppendedEvent entry, EventContext context) => entry.Content is InvitationReissueReceived received &&
        received.SourceStore == sourceStore && received.InboxSequenceNumber == context.SequenceNumber;

    async Task Reserve(OrganizationNameReserved reserved, EventContext context)
    {
        if (string.IsNullOrWhiteSpace(reserved.TenantName?.Value))
        {
            return;
        }

        var result = await eventStore.EventLog.Append(
            ClaimedOrganizationNames.ReservationSourceFor(reserved.TenantName.Value),
            new OrganizationNameReservationReceived(reserved.TenantName),
            correlationId: context.CorrelationId);

        // The name being held already - by an onboarding or an earlier reservation - is exactly what the
        // host is telling us, so the uniqueness rejection is the expected outcome, not a failure.
        if (!result.IsSuccess && !IsOnlyUniqueNameViolation(result))
        {
            throw new InvalidOperationException($"Failed to record organization name reservation from {sourceStore}.");
        }
    }

    async Task Release(OrganizationNameReleased released, EventContext context)
    {
        if (string.IsNullOrWhiteSpace(released.TenantName?.Value))
        {
            return;
        }

        var name = released.TenantName.Value.Trim();

        foreach (var claim in await eventStore.ReadModels.GetInstances<OrganizationNameClaim>())
        {
            var claimed = await ClaimedOrganizationNames.NameOf(claim, eventStore.EventLog);
            if (claimed is null || !string.Equals(claimed.Value.Trim(), name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var result = await eventStore.EventLog.Append(
                claim.Id,
                new OrganizationNameReleaseReceived(claimed),
                correlationId: context.CorrelationId);
            if (!result.IsSuccess)
            {
                throw new InvalidOperationException($"Failed to release organization name from {sourceStore}.");
            }
        }
    }

    object ReceiptMarker(EventContext context) => sourceStore == InboxSourceStore.Name
        ? new InvitationInboxEventRecorded(context.SequenceNumber)
        : new InvitationSourceInboxEventRecorded(context.SequenceNumber, sourceStore);

    async Task<ConcurrencyScope?> ScopeForNewInvitation(EventContext context, object receipt)
    {
        // The local event log is authoritative even while the pending-invitation projection lags.
        // Read exactly the types in the optimistic scope: if an acceptance arrives before the
        // receipt is appended, the append fails and Chronicle retries against the new history.
        var history = await eventStore.EventLog.GetForEventSourceIdAndEventTypes(context.EventSourceId, _decisionEventTypes);
        if (IsRedelivery(history, context))
        {
            return null;
        }

        if (IsReusedByAnotherSource(history))
        {
            await Reject(context, InvitationRejectionReason.InvitationIdReused);
            return null;
        }

        if (HasLegacyReceiptFor(history, context))
        {
            return null;
        }

        if (HasConcluded(history))
        {
            await Reject(context, InvitationRejectionReason.InvitationIdReused);
            return null;
        }

        if (exchange.Value.Mode == InvitationExchangeMode.Attested && await RejectsAttestedRedelivery(history, context, receipt))
        {
            return null;
        }

        var tail = history.Count > 0 ? history[^1].Context.SequenceNumber : EventSequenceNumber.BeforeFirst;
        return new(tail, context.EventSourceId, EventTypes: _decisionEventTypes);
    }

    bool IsRedelivery(IReadOnlyList<AppendedEvent> history, EventContext context) => history.Any(entry => entry.Content switch
    {
        InvitationInboxEventRecorded recorded => sourceStore == InboxSourceStore.Name && recorded.InboxSequenceNumber == context.SequenceNumber,
        InvitationSourceInboxEventRecorded recorded => recorded.SourceStore == sourceStore && recorded.InboxSequenceNumber == context.SequenceNumber,
        _ => false,
    });

    bool IsReusedByAnotherSource(IReadOnlyList<AppendedEvent> history) => history.Any(entry => entry.Content switch
    {
        InvitationInboxEventRecorded => sourceStore != InboxSourceStore.Name,
        InvitationSourceInboxEventRecorded marker => marker.SourceStore != sourceStore,
        _ => false,
    });

    bool HasLegacyReceiptFor(IReadOnlyList<AppendedEvent> history, EventContext context)
    {
        var receiptType = ReceiptTypeFor(context.EventType);
        var inboxId = $"{EventSequenceId.InboxPrefix}{sourceStore}";
        return LegacyReceipts(history).Any(entry => entry.Context.EventType == receiptType &&
            entry.Context.Causation.Any(cause => CausedByInboxDelivery(cause, inboxId, context)));
    }

    async Task<bool> RejectsAttestedRedelivery(IReadOnlyList<AppendedEvent> history, EventContext context, object receipt)
    {
        var receipts = history.Select(entry => entry.Content)
            .Where(content => content is JoinTenantInvitationReceived or CreateTenantInvitationReceived).ToArray();
        if (receipts.Length == 0)
        {
            return false;
        }

        if (receipts.Length != 1 || !SameReceipt(receipts[0], receipt))
        {
            await Reject(context, InvitationRejectionReason.InvitationIdReused);
        }

        return true; // An identical pending redelivery cannot issue a second token.
    }

    async Task Reject(EventContext context, InvitationRejectionReason reason)
    {
        if (reason == InvitationRejectionReason.InvalidInvitationId)
        {
            logger.LogInvalidInvitationId();
        }

        // A rejection lost before the outbox append is retried on redelivery or replay; one already published for
        // this inbox delivery is not published again.
        var delivery = ReactorDelivery.For(
            IncomingInvitationSubscriptions.ReactorIdFor(sourceStore),
            IncomingInvitationSubscriptions.InboxFor(sourceStore),
            context);
        await eventStore.PublishToOutbox(delivery, context, new InvitationRejected(reason), [], logger, operatorAudience: operatorAudience);
    }
}

/// <summary>
/// Read model for a pending invitation to create a new organization.
/// </summary>
/// <param name="Id">The invitation identifier.</param>
/// <param name="Subject">The invitation subject used for compliance encryption.</param>
/// <param name="Email">The email address of the invited user.</param>
/// <param name="Roles">The roles the user will hold in the new organization.</param>
[ReadModel]
[FromEvent<CreateTenantInvitationReceived>]
[RemovedWith<InvitationRevocationReceived>]
[RemovedWith<InvitationToCreateTenantAccepted>]
[RemovedWith<OrganizationSetupCompleted>]
public record PendingInvitationToCreateOrganization(InvitationId Id, [SetFromContext<CreateTenantInvitationReceived>("Subject")] Guid Subject, Email Email, IReadOnlyList<RoleName> Roles)
{
    /// <summary>
    /// Gets only the pending create-organization invitation owned by this request.
    /// </summary>
    /// <param name="eventStore">The scoped event store used to release personal data in the read model.</param>
    /// <param name="signedInIdentity">The current invitation identity.</param>
    /// <returns>The caller's invitation, or null when no owned pending invitation exists.</returns>
    public static async Task<PendingInvitationToCreateOrganization?> PendingCreateOrganizationForCurrentInvitee(
        IEventStore eventStore,
        ISignedInIdentity signedInIdentity)
    {
        var invitationId = signedInIdentity.CurrentInvitationId();
        if (!signedInIdentity.IsVerifiedOwnerOf(invitationId))
        {
            return null;
        }

        return await eventStore.ReadModels.GetInstanceById<PendingInvitationToCreateOrganization>(invitationId.Value);
    }
}

/// <summary>
/// Read model for a pending invitation to join an existing tenant.
/// </summary>
/// <param name="Id">The invitation identifier.</param>
/// <param name="Subject">The invitation subject used for compliance encryption.</param>
/// <param name="Email">The email address of the invited user.</param>
/// <param name="TenantName">The name of the existing tenant the user is being invited to join.</param>
/// <param name="Roles">The roles the user is being invited into.</param>
[ReadModel]
[FromEvent<JoinTenantInvitationReceived>]
[RemovedWith<InvitationRevocationReceived>]
[RemovedWith<InvitationToJoinTenantAccepted>]
[RemovedWith<UserSetupCompleted>]
public record PendingInvitationToJoin(InvitationId Id, [SetFromContext<JoinTenantInvitationReceived>("Subject")] Guid Subject, Email Email, TenantName TenantName, IReadOnlyList<RoleName> Roles)
{
    /// <summary>
    /// Gets only the pending join invitation owned by this request.
    /// </summary>
    /// <param name="eventStore">The scoped event store used to release personal data in the read model.</param>
    /// <param name="signedInIdentity">The current invitation identity.</param>
    /// <returns>The caller's invitation, or null when no owned pending invitation exists.</returns>
    public static async Task<PendingInvitationToJoin?> PendingJoinForCurrentInvitee(
        IEventStore eventStore,
        ISignedInIdentity signedInIdentity)
    {
        var invitationId = signedInIdentity.CurrentInvitationId();
        if (!signedInIdentity.IsVerifiedOwnerOf(invitationId))
        {
            return null;
        }

        return await eventStore.ReadModels.GetInstanceById<PendingInvitationToJoin>(invitationId.Value);
    }
}
