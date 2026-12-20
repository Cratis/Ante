// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Ante;
using Ante.IdentityProviders;
using Ante.Invitations;
using Ante.Invitations.Accepting;
using Ante.Invitations.HostOutcome;
using Ante.Invitations.Issuing;
using Ante.Invitations.OrganizationSetup;
using Ante.Invitations.Receiving;
using Ante.Invitations.UserSetup;
using Ante.Legal;
using Ante.Legal.Receiving;
using Ante.Locale;
using Ante.Onboarding;
using Ante.Onboarding.AccessControl;
using Ante.Onboarding.Provisioning;
using Ante.Organization.Registration;
using Cratis.Arc;
using Cratis.Arc.MongoDB;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

#if DEBUG
if (args.Length > 0 && args[0] == "--specifications")
{
    Environment.ExitCode = await Xunit.Runner.InProc.SystemConsole.ConsoleRunner.Run(args[1..]);
    return;
}
#endif

InvitationMongoSerialization.EnsureConfigured();

var builder = WebApplication.CreateBuilder(args);

// Non-negotiable: routing comes from configuration, never a literal in this file. A second Ante instance
// in the same cluster (e.g. the "DirectLobby" reference instance for the Direct host) runs against its own
// store and/or namespace purely by setting Ante:EventStore / Ante:Namespace (Ante__EventStore /
// Ante__Namespace as environment variables) differently - no code change, no rebuild.
// Validate and freeze the trusted host sources at startup; no routing hot reload.
// A Screenplay application's onboarding contract (Ante:Onboarding) is mapped onto the Ante:* keys before they are
// read, so nothing below knows whether it was written by hand or produced by cratis run or Stage Manager.
OnboardingConfiguration.Apply(builder.Configuration, builder.Environment);
var anteConfiguration = builder.Configuration.GetSection("Ante");
var anteOptions = anteConfiguration.Get<AnteOptions>() ?? new AnteOptions();
AnteRoutingValidator.Validate(anteOptions, anteConfiguration);
PathBaseValidator.Validate(anteOptions);
LegalOptions.Validate(anteOptions);
RegistrationOptionsValidator.Validate(anteOptions);
BackchannelCredentials.Validate(anteOptions, builder.Environment.IsDevelopment());
InvitationContentOptionsValidator.Validate(anteOptions, anteConfiguration);
var localizationOptions = LocaleNegotiation.CreateOptions(anteOptions);
var invitationTokenOptions = builder.Configuration.GetSection("Ante:Invitations:Token").Get<InvitationTokenConfig>() ?? new InvitationTokenConfig();
InvitationTokenConfigurationValidator.Validate(invitationTokenOptions);
InvitationTokenIsolation.ApplyDefaults(invitationTokenOptions, anteOptions);
var invitationExchangeOptions = builder.Configuration.GetSection("Ante:Invitations:Exchange").Get<InvitationExchangeConfig>() ?? new InvitationExchangeConfig();
InvitationExchangeConfigurationValidator.Validate(invitationExchangeOptions, invitationTokenOptions);
var hostOutcomesOptions = builder.Configuration.GetSection(HostOutcomesConfig.Section).Get<HostOutcomesConfig>() ?? new HostOutcomesConfig();
HostOutcomesConfigurationValidator.Validate(hostOutcomesOptions, anteOptions.HostStores!);

builder.AddCratis(
    options =>
    {
        options.GeneratedApis.RoutePrefix = "api";
        options.GeneratedApis.IncludeCommandNameInRoute = false;
        options.GeneratedApis.SegmentsToSkipForRoute = 1;
        AnteTenancy.Apply(options, anteOptions);
    },
    configureArcBuilder: arcBuilder =>
        arcBuilder.WithMongoDB(configureMongoDB: mongoDBBuilder => mongoDBBuilder.WithCamelCaseNamingPolicy(pluralizeReadModels: true)),
    configureChronicleOptions: options =>
    {
        options.EventStore = anteOptions.EventStore;
        options.ProgramIdentifier = "Cratis Ante";
    },
    configureChronicleBuilder: chronicleBuilder => chronicleBuilder
        .WithCamelCaseNamingPolicy()
        .WithNamespaceResolver(new FixedNamespaceResolver(anteOptions.Namespace)));

// Arc's convention binding registers Chronicle's [Singleton]-marked serializer before Chronicle can register it
// scoped; see EventSerializerRegistration.
builder.Services.AddScopedEventSerializer();

builder.Services.AddControllers();
builder.Services.AddMvc();
builder.Services.AddOpenApi();
builder.Services.Configure<ApiBehaviorOptions>(o => o.SuppressModelStateInvalidFilter = true);

builder.Services.AddSingleton(Options.Create(anteOptions));
builder.Services.AddSingleton(Options.Create(hostOutcomesOptions));
builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IncomingInvitationSubscriptions>();
builder.Services.AddHostedService<IncomingInvitationRegistration>();
builder.Services.AddSingleton<AcceptedInvitationIndexRegistration>();
builder.Services.AddSingleton<IExchangeIndexReadiness>(provider => provider.GetRequiredService<AcceptedInvitationIndexRegistration>());
builder.Services.AddHostedService(provider => provider.GetRequiredService<AcceptedInvitationIndexRegistration>());
builder.Services.Configure<InvitationTokenConfig>(builder.Configuration.GetSection("Ante:Invitations:Token"));
builder.Services.PostConfigure<InvitationTokenConfig>(config => InvitationTokenIsolation.ApplyDefaults(config, anteOptions));
builder.Services.Configure<InvitationExchangeConfig>(builder.Configuration.GetSection("Ante:Invitations:Exchange"));
builder.Services.Configure<IdentityProviderOptions>(builder.Configuration.GetSection(IdentityProviderOptions.ConfigurationSection));

builder.Services.AddSingleton<IIdentityProviderResolver, IdentityProviderResolver>();
builder.Services.AddSingleton<IInvitationTokenIssuer, InvitationTokenIssuer>();
builder.Services.AddSingleton<IExpectedAccountEnvelopeIssuer, ExpectedAccountEnvelopeIssuer>();
builder.Services.AddSingleton<IInvitationTokenValidator, InvitationTokenValidator>();
builder.Services.AddScoped<InvitationTokenIssuanceResumer>();
builder.Services.AddHostedService<InvitationTokenIssuanceResumption>();
builder.Services.AddInvitationTokenUpgradeWindow(invitationTokenOptions.Expiry);
builder.Services.AddSingleton<InvitationAttestationVerifier>();
builder.Services.AddScoped<AttestedInvitationStaging>();
builder.Services.AddScoped<AttestedInvitationCompletion>();
builder.Services.AddScoped<IAttestedInvitationSessions, AttestedInvitationSessions>();
builder.Services.AddScoped<IInvitationAcceptanceFence, InvitationAcceptanceFence>();
builder.Services.AddScoped<ISignedInIdentity, SignedInIdentity>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient<IIdentityBackchannel, IdentityBackchannel>().WithoutRedirects();
builder.Services.AddHttpClient<IHostOutcomeBackchannel, HostOutcomeBackchannel>().WithoutRedirects();
builder.Services.AddIdentityProvider<InvitationIdentityProvider>();
builder.Services.AddSingleton<UserSetupStatusSubscriptions>();
builder.Services.AddSingleton<OrganizationSetupStatusSubscriptions>();
builder.Services.AddScoped<IJoinTenantPublicationFacts, JoinTenantPublicationFacts>();
builder.Services.AddScoped<IOrganizationSetupPublicationFacts, OrganizationSetupPublicationFacts>();

// A host that wants Ante's wizards to collect terms-and-conditions acceptance registers its own
// ILegalDocumentSource - before or after this call, either order works because the last registration
// wins when Arc resolves the single implementation. Without one, this default reports nothing to
// present and every wizard skips the legal step entirely.
if (anteOptions.Legal.Source == "Inbox")
{
    builder.Services.AddScoped<ILegalDocumentSource, InboxLegalDocumentSource>();
}
else if (anteOptions.Legal.Source == "Files")
{
    builder.Services.AddSingleton<ILegalDocumentSource, FileLegalDocumentSource>();
}
else
{
    builder.Services.TryAddSingleton<ILegalDocumentSource, NoLegalDocumentSource>();
}

builder.Services.AddAuthorization();
builder.Services.AddRegistrationRateLimiting(anteOptions);

// Bounded dependency readiness and grace-period host-inbox liveness - see AnteHealthChecks
// and Documentation/deployment.md.
var healthChecks = builder.Services.AddAnteHealthChecks()
    .AddCheck<IncomingRoutingHealthCheck>("host-routing", tags: [AnteHealthChecks.ReadyTag], timeout: AnteHealthChecks.HostRoutingTimeout)
    .AddCheck<ExchangeIndexesHealthCheck>("exchange-indexes", tags: [AnteHealthChecks.ReadyTag]);

// The application's access-control declaration, from Ante:Onboarding:AccessControl:DeclarationStores; idle when none is configured.
AccessControlDeclarationRegistration.AddTo(builder, healthChecks);

var app = builder.Build();
InvitationTokenConfigurationValidator.Report(
    invitationTokenOptions,
    app.Services.GetRequiredService<ILogger<InvitationTokenConfigurationValidator>>());

BackchannelCredentials.Report(
    anteOptions,
    app.Environment.IsDevelopment(),
    app.Services.GetRequiredService<ILogger<AnteOptions>>());

IdentityProviderConfigurationWarnings.WarnForUnattributableSignIns(
    app.Services.GetRequiredService<IOptions<IdentityProviderOptions>>().Value,
    app.Services.GetRequiredService<ILogger<IdentityProviderOptions>>());

// Exchange indexes and the token upgrade window are prepared by the hosted registration, off the startup
// path, so an unavailable MongoDB neither blocks nor crashes startup. Exchange writes are refused with 503
// and /healthz/ready stays unhealthy until it has finished.
// Under a path base the proxy forwards the path as it is. Removing it first lets every endpoint below route as at the
// root, and leaves a request without it (the invitation endpoints a proxy calls directly) as it was.
if (anteOptions.PathBase.Length > 0)
{
    app.UsePathBase(anteOptions.PathBase);
    PathBaseIdentityHeaders.Use(app);
}

app.UseWebSockets();
app.UseRequestLocalization(localizationOptions);

// UI messages follow the request; parsing and numeric/identity semantics do not.
app.Use(async (context, next) =>
{
    CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    await next(context);
});
app.UseRouting();
app.UseRegistrationRateLimiting(anteOptions);
app.Use(LocalizedConstraintResponses.Invoke);
app.UseAuthentication();
app.UseAuthorization();

SpaFallback.UseShell(app);
app.UseStaticFiles();

// Branch before the legacy exchange middleware so the attested handlers (which depend on Chronicle)
// are resolved only for attested stage and completion POSTs, never for health or ordinary routes.
if (invitationExchangeOptions.Mode == InvitationExchangeMode.Attested)
{
    app.MapWhen(
        context => HttpMethods.IsPost(context.Request.Method) &&
            (context.Request.Path.Equals(RootRoutes.InvitationStage, StringComparison.OrdinalIgnoreCase) ||
             context.Request.Path.Equals(RootRoutes.InvitationExchange, StringComparison.OrdinalIgnoreCase)),
        branch => branch.UseMiddleware<AttestedInviteExchangeMiddleware>());
}

app.UseMiddleware<InviteExchangeBypassMiddleware>();
app.MapControllers();
app.MapOpenApiInDevelopment();
app.UseCratisArc();
app.UseCratisChronicle();

// The hosted registration retries off the startup path; waiting here would block readiness and startup.
app.MapIdentityProvider();

app.MapAnteHealthChecks();
app.MapGet("/api/locale-config", () => Results.Json(LocaleNegotiation.PublicOptions(anteOptions)))
    .AllowAnonymous();

app.MapInvitationTokenMetadata(invitationTokenOptions);

// Reserved, API-shaped prefixes get a genuine 404 for anything not already matched by a real endpoint
// above, instead of falling through to the SPA shell below - see ApiRouteGuard.
ApiRouteGuard.MapReservedPrefixGuards(app);

SpaFallback.Map(app);

await app.RunAsync();
