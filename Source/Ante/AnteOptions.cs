// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Ante.Legal;
using Ante.Organization;
using Ante.Organization.Registration;

namespace Ante;

/// <summary>
/// Represents the runtime configuration options for the Ante service, bound from the <c language="csharp">Ante</c>
/// configuration section.
/// </summary>
public class AnteOptions
{
    /// <summary>
    /// Gets or sets the name of the Chronicle event store Ante runs against. A host embedding more than
    /// one Ante instance (for example one lobby per product) gives each its own store name here -
    /// there is no literal event store name anywhere in code.
    /// </summary>
    public string EventStore { get; set; } = "Ante";

    /// <summary>
    /// Gets or sets the fixed Chronicle namespace Ante runs against within <see cref="EventStore"/>.
    /// Ante is single-tenant per deployment, not request-selected multi-tenant - this value applies to
    /// every request this instance serves. Defaults to Chronicle's own default namespace, which is what
    /// an unconfigured instance already ran in before this setting existed.
    /// </summary>
    public string Namespace { get; set; } = EventStoreNamespaceName.Default.Value;

    /// <summary>
    /// Gets or sets the trusted host stores whose outbox invitations Ante receives. Defaults to Direct
    /// when absent. Routing changes take effect on restart.
    /// </summary>
    public IList<string>? HostStores { get; set; }

    /// <summary>
    /// Gets or sets the deprecated single-store alias for <see cref="HostStores"/>. Its absence must not
    /// be mistaken for an explicit Direct setting when the new list is configured.
    /// </summary>
    public string? InboxSourceStore { get; set; }

    /// <summary>
    /// Gets or sets this lobby's audience identity. Required: every host-store inbox subscription is filtered to events
    /// the host addressed to this audience (<c language="csharp">audience=&lt;value&gt;</c>), so one host can run several lobbies against
    /// the same store without each receiving the others' invitations.
    /// </summary>
    public string? Audience { get; set; }

    /// <summary>
    /// Gets or sets the audience Ante addresses its replies to when the request that caused them carried no
    /// <c language="csharp">from</c> tag. Required: the lobby's contract events require an audience, so a reply is never unaddressed.
    /// </summary>
    public string? OperatorAudience { get; set; }

    /// <summary>
    /// Gets the legal document source and the host publication route. InProcess preserves the
    /// existing ILegalDocumentSource integration; Inbox requires both publisher and set id.
    /// </summary>
    public LegalOptions Legal { get; set; } = new();

    /// <summary>
    /// Gets or sets the onboarding contract of a Screenplay application. Inert unless
    /// <c language="csharp">Ante:Onboarding:Enabled</c> is true; see <see cref="Onboarding.OnboardingConfiguration"/>.
    /// </summary>
    public Onboarding.OnboardingOptions Onboarding { get; set; } = new();

    /// <summary>
    /// Gets or sets how self-service registration behaves for this deployment.
    /// </summary>
    public RegistrationOptions Registration { get; set; } = new();

    /// <summary>
    /// Gets or sets presentation-only copy for user and organization invitation setup.
    /// </summary>
    public Invitations.InvitationOptions Invitations { get; set; } = new();

    /// <summary>
    /// Gets or sets the organization-name rules for this deployment.
    /// </summary>
    public OrganizationOptions Organization { get; set; } = new();

    /// <summary>
    /// Gets or sets the base URL of the host application. Once an invitation is accepted or a
    /// self-service registration completes, the wizard redirects here.
    /// For localhost development use the pattern <c language="csharp">http://{tenant}.localhost:8090/</c> where the
    /// placeholder <c language="csharp">{tenant}</c> is replaced by the subdomain at runtime.
    /// </summary>
    public string HostAppUrl { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether the hand-off to the host names the account that signed in here, in a
    /// short-lived envelope signed with the invitation signing key, so the host's AuthProxy refuses a sign-in that comes
    /// back as a different account at the same provider. Enable it only together with the host AuthProxy's
    /// expected-account check (<c language="text">Cratis:AuthProxy:SignIn:ExpectedAccount</c>): a host without the
    /// check refuses the envelope.
    /// </summary>
    public bool ExpectedAccountHandOff { get; set; }

    /// <summary>
    /// Gets or sets the URL of the logo to display in the lobby.
    /// When empty, a generic Ante wordmark is used.
    /// This value can be overridden by mounting a file into the container.
    /// </summary>
    public string LogoUrl { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the path the lobby is served under on its public host, such as <c language="text">/lobby</c>, or empty
    /// for the root of the host.
    /// </summary>
    /// <remarks>
    /// A proxy that puts the lobby under a path forwards the path as it is; Ante removes it before routing and the pages ask
    /// for their scripts, styles and API under it. A request without the path is still answered, so the invitation
    /// endpoints a proxy calls directly (<c language="text">/_invite</c>, <c language="text">/.well-known/ante</c>) keep working.
    /// <see cref="LogoUrl"/> and <see cref="CustomCssUrl"/> are addresses the browser loads: include the path in them.
    /// </remarks>
    public string PathBase { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the URL of a custom CSS file to inject into the lobby.
    /// When empty, the default lobby styles are used.
    /// This value can be overridden by mounting a file into the container.
    /// </summary>
    public string CustomCssUrl { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the title of the browser tab. It is written into the page before any script runs, so it is
    /// right from the first paint rather than after the application has loaded.
    /// </summary>
    public string PageTitle { get; set; } = "Ante";

    /// <summary>
    /// Gets or sets the accessible name announced for the screen shown while the application loads
    /// (for example <c language="csharp">Loading Studio</c>).
    /// </summary>
    public string SplashMessage { get; set; } = "Loading";

    /// <summary>
    /// Gets or sets the markup of the screen shown from the first byte until the application has loaded,
    /// replacing the default one - the logo above a spinner. It is trusted markup from deployment
    /// configuration and is written into the page as it is; style it with <see cref="CustomCssUrl"/>.
    /// When empty, the default screen is used, which already follows <see cref="LogoUrl"/>,
    /// <see cref="CustomCssUrl"/> and the <c language="csharp">--ante-splash-*</c> custom properties.
    /// </summary>
    public string SplashHtml { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the base URL of the identity backchannel Ante calls to check whether the identity a
    /// user signed in with is already associated with a user in the organization they are joining
    /// (for example <c language="csharp">https://host.example.com/api/internal/identity-providers</c>).
    /// When empty, the check is skipped and onboarding relies solely on the host's own uniqueness
    /// constraint.
    /// </summary>
    public string IdentityBackchannelUrl { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the base URL of an optional host endpoint Ante calls to look up what happened to a
    /// specific onboarding attempt after Ante's own publication - for example, whether downstream
    /// provisioning in the host succeeded or failed. Purely informational: it is never required, never
    /// implies host membership or provisioning is Ante's responsibility, and never changes whether Ante's
    /// own onboarding published successfully. When empty, no host outcome is looked up or displayed and
    /// every wizard behaves exactly as it does without this setting - see
    /// <see href="https://github.com/Cratis/Ante/issues/22">Cratis/Ante#22</see>.
    /// </summary>
    public string HostOutcomeUrl { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the per-host bearer secret Ante sends as <c language="csharp">Authorization: Bearer</c>
    /// on its calls to <see cref="IdentityBackchannelUrl"/>. At least 32 characters, and the URL must be https
    /// outside Development. When empty, no credential is sent. Keep it in a secret store, never in a URL.
    /// </summary>
    public string IdentityBackchannelCredential { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the per-host bearer secret Ante sends as <c language="csharp">Authorization: Bearer</c>
    /// on its calls to <see cref="HostOutcomeUrl"/>. At least 32 characters, and the URL must be https
    /// outside Development. When empty, no credential is sent. Keep it in a secret store, never in a URL.
    /// </summary>
    public string HostOutcomeCredential { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the default language for visitors without a recognized preference.
    /// </summary>
    public string DefaultLocale { get; set; } = "en";

    /// <summary>
    /// Gets or sets the deployment's allowlist of shipped locales. Unknown locales fail startup.
    /// </summary>
    public string[]? SupportedLocales { get; set; }
}
