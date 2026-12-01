// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Ante.Contracts.Legal;
using Ante.Contracts.Organization;
using Ante.IdentityProviders;
using Ante.Invitations;
using Ante.Invitations.OrganizationSetup;
using Ante.Invitations.Receiving;
using Ante.Invitations.UserSetup;
using Ante.Legal;
using Ante.Organization.Names;
using Ante.Organization.Registration.Review;
using Ante.Organization.Registration.Start;
using Ante.Outbox;
using Ante.Resources;
using Cratis.Arc.Chronicle.ReadModels;
using Cratis.Arc.Validation;
using Cratis.Types;
using Microsoft.AspNetCore.Http;

namespace Ante.Organization.Registration;

/// <summary>
/// Validator for the <see cref="RegisterOrganization"/> command.
/// </summary>
public class RegisterOrganizationValidator : CommandValidator<RegisterOrganization>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RegisterOrganizationValidator"/> class.
    /// </summary>
    /// <param name="legalDocumentSource">The legal document source the registering user has to accept, when the host has configured one.</param>
    /// <param name="acceptedOrganizationNames">The organization names already claimed by accepted invitations.</param>
    /// <param name="httpContextAccessor">Accessor for the current sign-in.</param>
    /// <param name="identityProviderResolver">Resolver of the current sign-in provider.</param>
    /// <param name="eventStore">The current namespace's read models for checking prior use of the registration id.</param>
    /// <param name="options">The deployment's options, deciding whether registration is offered and which names are reserved.</param>
    public RegisterOrganizationValidator(
        ILegalDocumentSource legalDocumentSource,
        IClaimedOrganizationNameSearch acceptedOrganizationNames,
        IHttpContextAccessor httpContextAccessor,
        IIdentityProviderResolver identityProviderResolver,
        IEventStore eventStore,
        IOptions<AnteOptions> options)
    {
        RuleFor(c => c)
            .Must(_ => options.Value.Registration.Enabled)
            .WithMessage(_ => Messages.Get("RegistrationClosed"));

        RuleFor(c => (string)c.OrganizationName)
            .MustBeAValidOrganizationName();

        // Reserved and claimed names are compared against the derived tenant name, not the typed one:
        // the derived name is the identity, so a differently-punctuated spelling of an existing or
        // reserved name must be refused as well.
        RuleFor(c => (string)c.OrganizationName)
            .Must(organizationName => !ReservedOrganizationNames.IsReserved(options.Value, organizationName))
            .WithMessage(_ => Messages.Get("OrganizationNameReserved"));

        // Expressed as a rule rather than only as a handler check so the wizard's eager server
        // validation reaches it: the validator is what the /validate endpoint runs, and a failure it
        // reports is attributed to the organization name field, so the rejection lands on the step that
        // owns the field instead of only surfacing once the final submit has already failed.
        RuleFor(c => (string)c.OrganizationName)
            .MustAsync(async (organizationName, _) => !await acceptedOrganizationNames.Contains(TenantNameDerivation.From(organizationName)))
            .WithMessage(_ => Messages.Get("OrganizationNameExists"));

        RuleFor(c => (string)c.FirstName).MustBeARequiredName("First name");
        RuleFor(c => (string)c.LastName).MustBeARequiredName("Last name");

        // Compares against null and casts rather than coalescing against MiddleName.NotSet, so the
        // selector never reads a static member of the concept type itself - a shape ARC0013 cannot tell
        // apart from dereferencing a possibly-null concept (false positive: Cratis/Arc#2658). The lambda
        // also can't yield a member name FluentValidation can infer, so OverridePropertyName pins the
        // failure to the field the wizard actually renders instead of leaving it unattributed.
        RuleFor(c => c.MiddleName == null ? string.Empty : (string)c.MiddleName)
            .MustBeAValidName("Middle name")
            .OverridePropertyName(nameof(RegisterOrganization.MiddleName));

        LegalTermsRules.Apply(this, legalDocumentSource, c => c.AcceptedLegalTerms, c => c.AcceptedLegalVersion);

        RuleFor(c => c)
            .Must(_ => RegistrationOwner.Resolve(httpContextAccessor, identityProviderResolver) is { } owner &&
                !string.IsNullOrWhiteSpace(owner.Provider.Value))
            .WithMessage(_ => Messages.Get("RegisterIdentityRequired"));

        RuleFor(c => c.RegistrationId)
            .MustAsync(async (id, _) => await RegistrationStartHistory.BelongsTo(
                id, RegistrationOwner.Resolve(httpContextAccessor, identityProviderResolver), eventStore))
            .WithMessage(_ => Messages.Get("RegistrationOwnedByAnotherSignIn"));

        RuleFor(c => c.RegistrationId)
            .MustAsync(async (id, _) => await RegistrationSourceAvailability.IsAvailable(id, eventStore))
            .WithMessage(_ => Messages.Get("AttemptAlreadySubmitted"))
            .WithState(_ => OnboardingAttemptConstraintNames.OneUseAttempt);
    }
}

/// <summary>
/// Command for self-service organization registration, used when a user signs in via the host's
/// <c language="csharp">/register</c> entry point without an invitation.
/// </summary>
/// <param name="RegistrationId">
/// A client-generated identifier used as the event source id and as the key for polling
/// setup status (not the correlation id, which is separate event metadata) - reuses <see cref="InvitationId"/>'s shape since self-service registration
/// shares the same "submit, then watch status" flow as an invitation acceptance.
/// </param>
/// <param name="OrganizationName">
/// The name of the organization to create, as the person typed it: free text. The tenant name a host
/// provisions from is derived from it server-side by <see cref="TenantNameDerivation"/>; the typed value
/// travels on as the registration's display name.
/// </param>
/// <param name="FirstName">The first name of the registering user.</param>
/// <param name="MiddleName">The middle name of the registering user.</param>
/// <param name="LastName">The last name of the registering user.</param>
/// <param name="AcceptedLegalTerms">Whether the user has accepted the terms and conditions and the privacy policy.</param>
/// <param name="AcceptedLegalVersion">The version of the legal document set that was presented and accepted.</param>
/// <param name="SignupContext">
/// Host-supplied context carried from the registration link (for example the offer or campaign). Keys not in
/// <c language="csharp">Ante:Registration:ContextKeys</c> are dropped; the host must treat what remains as untrusted input.
/// </param>
[Command]
[Unprotected("Start ownership is immutable under OneRegistrationStart; unique constraints and explicit onboarding, legal and quota scopes guard the append.")]
public record RegisterOrganization(InvitationId RegistrationId, TenantDisplayName OrganizationName, FirstName FirstName, MiddleName? MiddleName, LastName LastName, bool AcceptedLegalTerms, LegalVersion AcceptedLegalVersion, IEnumerable<SignupContextEntry>? SignupContext = null)
{
    /// <summary>
    /// Handles the command by producing an <see cref="OrganizationRegistrationCompleted"/> event and,
    /// when the host has a legal document source configured, the <see cref="LegalTermsAccepted"/>
    /// record of what the registering user agreed to.
    /// </summary>
    /// <param name="httpContextAccessor">Accessor for resolving the current user's identity claims.</param>
    /// <param name="acceptedOrganizationNames">The organization names already claimed by accepted invitations.</param>
    /// <param name="identityProviderResolver">Resolver used to attribute the sign-in to a configured provider.</param>
    /// <param name="legalDocumentSource">The legal document source to resolve authoritative acceptance evidence against.</param>
    /// <param name="eventStore">The event store used to check whether the registration id belongs to an invitation.</param>
    /// <param name="options">The deployment's options.</param>
    /// <param name="timeProvider">The clock used for the per-sign-in registration window.</param>
    /// <returns>
    /// A <see cref="Result{T0, T1}"/> containing either a failed <see cref="ValidationResult"/> or the
    /// events to append.
    /// </returns>
    /// <remarks>
    /// Does not mark the registration as accepted here - that would be a pre-append success signal,
    /// visible to a polling client before the event this method returns has even been appended, let alone
    /// forwarded to the outbox. <see cref="OrganizationRegistrationOutbox"/> marks it once registration is
    /// verifiably durable in Ante's own outbox instead.
    /// </remarks>
    public async Task<Result<ValidationResult, EventsWithConcurrencyScopes>> Handle(
        IHttpContextAccessor httpContextAccessor,
        IClaimedOrganizationNameSearch acceptedOrganizationNames,
        IIdentityProviderResolver identityProviderResolver,
        ILegalDocumentSource legalDocumentSource,
        IEventStore eventStore,
        IOptions<AnteOptions> options,
        TimeProvider timeProvider)
    {
        var availabilityError = ValidateAvailability(options.Value);
        if (availabilityError is not null)
        {
            return availabilityError;
        }

        var httpContext = httpContextAccessor.HttpContext;
        var user = httpContext?.User;
        var owner = RegistrationOwner.Resolve(httpContextAccessor, identityProviderResolver);
        var email = SignedInEmail.Resolve(user, httpContext?.Request.Headers);

        // Derived once, here, and never accepted from a client: this is the value a host provisions a
        // namespace from and the one Ante substitutes into the host application's URL as a DNS label.
        var tenantName = TenantNameDerivation.From(OrganizationName);

        // Re-read rather than trust the validator: the name can be claimed between the two, and this is
        // the last look before the events are composed. The member is named the way the client names
        // it, because a result composed here is passed through as written - only failures a validator
        // reports get camelCased for the client - and without it the wizard cannot put the message on
        // the field.
        if (await acceptedOrganizationNames.Contains(tenantName))
        {
            return ValidationResult.Error(Messages.Get("OrganizationNameInUse"), ["organizationName"]);
        }

        if (IsMissingOwner(owner))
        {
            return ValidationResult.Error(Messages.Get("RegisterIdentityRequired"));
        }

        var startError = await ValidateStart(owner, eventStore);
        if (startError is not null)
        {
            return startError;
        }

        var quota = await RegistrationQuota.Check(eventStore, options.Value.Registration, owner, timeProvider.GetUtcNow());
        if (!quota.IsAllowed)
        {
            return ValidationResult.Error(Messages.Get("RegistrationLimitReached"));
        }

        var subject = owner.Subject.Value;
        var identityProviderValue = owner.Provider;
        var issuer = IdentityIssuerEvidence.FromClaims(
            user?.Claims.Select(claim => new KeyValuePair<string, string>(claim.Type, claim.Value)) ?? []);
        var legalResolution = await LegalAcceptanceEvidence.ResolveWithScope(
            legalDocumentSource,
            AcceptedLegalTerms,
            AcceptedLegalVersion,
            tenantName,
            identityProviderValue,
            subject,
            issuer);
        if (!legalResolution.TryGetResult(out var legalEvidence))
        {
            legalResolution.TryGetError(out var legalError);
            return legalError;
        }

        var events = CreateEvents(tenantName, owner, email, issuer, options.Value.Registration, legalEvidence);
        var append = await LegalAcceptanceEvidence.ForAppend(eventStore, RegistrationId, events, legalEvidence);
        return new EventsWithConcurrencyScopes(
            [.. append.Events, new EventForEventSourceId(quota.Key, new RegistrationQuotaConsumed())],
            [.. append.ConcurrencyScopes, new(quota.Key, quota.Scope)]);
    }

    ValidationResult? ValidateAvailability(AnteOptions options)
    {
        if (!options.Registration.Enabled)
        {
            return ValidationResult.Error(Messages.Get("RegistrationClosed"));
        }

        return ReservedOrganizationNames.IsReserved(options, OrganizationName)
            ? ValidationResult.Error(Messages.Get("OrganizationNameReserved"), ["organizationName"])
            : null;
    }

    static bool IsMissingOwner([NotNullWhen(false)] RegistrationOwner? owner) =>
        owner is null || string.IsNullOrWhiteSpace(owner.Provider.Value);

    async Task<ValidationResult?> ValidateStart(RegistrationOwner owner, IEventStore eventStore)
    {
        if (!await RegistrationSourceAvailability.IsAvailable(RegistrationId, eventStore))
        {
            return ValidationResult.Error(Messages.Get("AttemptAlreadySubmitted"), reasonDetail: OnboardingAttemptConstraintNames.OneUseAttempt);
        }

        // Recheck the authoritative start at submission, not merely during /validate. A registration
        // id is browser-generated and therefore cannot establish ownership without this local fact.
        if (!await RegistrationStartHistory.BelongsTo(RegistrationId, owner, eventStore))
        {
            return ValidationResult.Error(Messages.Get("RegistrationOwnedByAnotherSignIn"));
        }

        return null;
    }

    List<object> CreateEvents(TenantName tenantName, RegistrationOwner owner, Email email, IdentityIssuerEvidence issuer, RegistrationOptions options, LegalAcceptanceSnapshot legalEvidence)
    {
        var recorded = new OrganizationRegistrationRecorded(
            tenantName,
            owner.Subject.Value,
            owner.Provider,
            FirstName,
            MiddleName ?? MiddleName.NotSet,
            LastName,
            email,
            SignupContextRules.Filter(options, SignupContext))
        {
            IdentityProviderKey = issuer.Key,
            IdentityIssuer = issuer.IssuerValue,
            DisplayName = ((string)OrganizationName).Trim(),
        };
        var events = new List<object>
        {
            new OnboardingAttemptClaimed(),

            // A sign-up held for review is not a registration yet: nothing is published to the host until a reviewer approves it.
            options.Review ? recorded.ToHeld() : recorded,
            new RegistrationOwnerRecorded(owner.Subject, owner.Provider),
        };
        events.AddRange(legalEvidence.Events);
        return events;
    }
}

/// <summary>
/// Rejects ids already associated with an invitation or an older registration that predates the
/// shared one-use marker. The append-time marker enforces the same rule for concurrent new writes.
/// </summary>
public static class RegistrationSourceAvailability
{
    /// <summary>
    /// Checks whether the event source can start a self-service registration.
    /// </summary>
    /// <param name="registrationId">The proposed registration id.</param>
    /// <param name="eventStore">The authoritative local event store.</param>
    /// <returns>True if no prior invitation, submission, or completed registration claims this id.</returns>
    public static async Task<bool> IsAvailable(InvitationId registrationId, IEventStore eventStore)
    {
        // A RegistrationStarted must not make the id unavailable. Inspect facts, not read-model
        // existence: registration begins before submission, and projections may lag either write.
        var events = await eventStore.EventLog.GetForEventSourceIdAndEventTypes(
            (EventSourceId)registrationId.Value.ToString("D"),
            [
                typeof(JoinTenantInvitationReceived).GetEventType(),
                typeof(CreateTenantInvitationReceived).GetEventType(),
                typeof(InvitationToJoinTenantAccepted).GetEventType(),
                typeof(InvitationToCreateTenantAccepted).GetEventType(),
                typeof(OnboardingAttemptClaimed).GetEventType(),
                typeof(OrganizationRegistrationCompleted).GetEventType(),
                typeof(OrganizationRegistrationRecorded).GetEventType(),
                typeof(OrganizationRegistrationHeld).GetEventType(),
                typeof(OrganizationSetupCompleted).GetEventType(),
                typeof(UserSetupCompleted).GetEventType(),
                typeof(RegistrationOwnerRecorded).GetEventType(),
            ]);
        return events.Count == 0;
    }
}

/// <summary>
/// Forwards <see cref="OrganizationRegistrationCompleted"/> to the outbox so the host can subscribe.
/// </summary>
/// <remarks>
/// Pinned to the event log deliberately - see the remarks on <c language="csharp">LegalTermsAcceptanceOutbox</c>
/// for why an unattributed reactor handling a <c language="csharp">Cratis.Ante.Contracts</c> event is unsafe to route once a
/// deployment renames its store away from the compiled "Ante" literal.
/// </remarks>
/// <param name="eventStore">The event store.</param>
/// <param name="notifiers">Every registered <see cref="IPublicationStatusNotifier"/>, given a chance to accelerate a live status subscription once this fact is durably published.</param>
/// <param name="logger">The logger.</param>
/// <param name="ante">The deployment options; <c language="csharp">OperatorAudience</c> addresses replies whose request named no requester. When absent such replies are unaddressed.</param>
[Reactor(eventSequence: EventSequenceId.LogId)]
public class OrganizationRegistrationOutbox(IEventStore eventStore, IInstancesOf<IPublicationStatusNotifier> notifiers, ILogger<OrganizationRegistrationOutbox> logger, IOptions<AnteOptions>? ante = null) : IReactor
{
    public Task On(OrganizationRegistrationRecorded @event, EventContext context, ReactorDelivery delivery) =>
        eventStore.PublishToOutbox(delivery, context, @event.ToContract(), notifiers, logger, announceRecorded: true, operatorAudience: ante?.Value.OperatorAudience);

    /// <summary>
    /// Forwards the registration completed event to the outbox.
    /// </summary>
    /// <param name="event">The event.</param>
    /// <param name="context">The event context.</param>
    /// <param name="delivery">The delivery being handled; a redelivery of it does not publish the fact again.</param>
    public async Task On(OrganizationRegistrationCompleted @event, EventContext context, ReactorDelivery delivery) =>
        await eventStore.PublishToOutbox(delivery, context, @event, notifiers, logger, announceRecorded: true, operatorAudience: ante?.Value.OperatorAudience);

    /// <summary>
    /// Forwards the held registration to the outbox as <see cref="OrganizationRegistrationAwaitingReview"/>, so the host's reviewer can decide.
    /// </summary>
    /// <param name="event">The event.</param>
    /// <param name="context">The event context.</param>
    /// <param name="delivery">The delivery being handled; a redelivery of it does not publish the fact again.</param>
    public Task On(OrganizationRegistrationHeld @event, EventContext context, ReactorDelivery delivery) =>
        eventStore.PublishToOutbox(delivery, context, @event.ToContract(), notifiers, logger, operatorAudience: ante?.Value.OperatorAudience);

    /// <summary>
    /// Forwards the decision to decline a held registration to the outbox as <see cref="OrganizationRegistrationDeclined"/>.
    /// </summary>
    /// <param name="event">The event.</param>
    /// <param name="context">The event context.</param>
    /// <param name="delivery">The delivery being handled; a redelivery of it does not publish the fact again.</param>
    public Task On(OrganizationRegistrationDeclineRecorded @event, EventContext context, ReactorDelivery delivery) =>
        eventStore.PublishToOutbox(delivery, context, @event.ToContract(), notifiers, logger, operatorAudience: ante?.Value.OperatorAudience);
}
