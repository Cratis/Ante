// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ante.Invitations.Accepting;
using Ante.Legal;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.FileProviders;

namespace Ante.Integration.given;

/// <summary>
/// Ante's real <c>Program</c>, hosted in-process against the shared Chronicle kernel and MongoDB, configured only
/// through its public configuration keys - the same ones a deployment sets.
/// </summary>
/// <param name="infrastructure">The shared Chronicle kernel.</param>
/// <param name="eventStore">Ante's event store name (<c>Ante:EventStore</c>).</param>
/// <param name="hostStores">The trusted host stores (<c>Ante:HostStores</c>).</param>
/// <param name="legalDocuments">Optional legal document source, standing in for a host-provided one.</param>
/// <param name="attestedExchange">Whether to configure the real host in attested exchange mode.</param>
/// <param name="legalDocumentSetId">When set, selects the first host's inbox legal stream.</param>
/// <param name="legalDocumentFactory">Optional scoped test source wrapping the inbox implementation.</param>
/// <param name="acceptanceFenceFactory">Optional scoped test fence for a deterministic revocation race.</param>
/// <param name="chronicleConnectionString">Optional endpoint override to exercise an unavailable Chronicle.</param>
/// <param name="signingKeyPem">Optional signing key, so a restarted instance keeps its predecessor's key.</param>
/// <param name="exchangeIndexes">Optional test readiness state for the exchange write boundary.</param>
/// <param name="signingKeyConfigured">Whether to configure the invitation token keys; false runs Ante as a deployment without a signing key.</param>
/// <param name="registrationContextKeys">Optional <c>Ante:Registration:ContextKeys</c> allowlist for signup context.</param>
/// <param name="configureServices">Optional test service overrides applied after Ante's own registrations.</param>
/// <param name="environmentName">The hosting environment; <c>Integration</c> (neither Development nor Production) by default.</param>
/// <param name="webRootPath">Optional directory served as the web root, standing in for the published frontend the image ships in <c>wwwroot</c>.</param>
/// <param name="settings">Optional extra configuration keys, set the way a deployment sets them (for example <c>ForwardedHeaders_Enabled</c>).</param>
/// <param name="remoteIpAddress">Optional address the transport reports as the connection's remote address, as a proxy's connection would.</param>
/// <param name="validateScopes">Optional override of the default service provider's scope validation, which the Development environment turns on.</param>
public sealed class AnteApplication(
    ChronicleInfrastructure infrastructure,
    string eventStore,
    IReadOnlyList<string> hostStores,
    ILegalDocumentSource? legalDocuments = default,
    bool attestedExchange = false,
    string? legalDocumentSetId = default,
    Func<IServiceProvider, ILegalDocumentSource>? legalDocumentFactory = default,
    Func<IServiceProvider, IInvitationAcceptanceFence>? acceptanceFenceFactory = default,
    string? chronicleConnectionString = default,
    string? signingKeyPem = default,
    IExchangeIndexReadiness? exchangeIndexes = default,
    bool signingKeyConfigured = true,
    IReadOnlyList<string>? registrationContextKeys = default,
    Action<IServiceCollection>? configureServices = default,
    string environmentName = "Integration",
    string? webRootPath = default,
    IReadOnlyDictionary<string, string?>? settings = default,
    IPAddress? remoteIpAddress = default,
    bool? validateScopes = default) : WebApplicationFactory<Program>
{
    public const string IdentityProvider = "integration-idp";
    public const string DefaultEnvironment = "Integration";

    static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);
    public string EventStore { get; } = eventStore;

    /// <summary>The private test key corresponding to the attestation verifier's pinned public key.</summary>
    public string AttestationPrivateKeyPem { get; } = signingKeyPem ?? CreateSigningKey();

    /// <summary>Gets a value indicating whether the invitation token keys are configured.</summary>
    public bool SigningKeyConfigured { get; } = signingKeyConfigured;

    static string CreateSigningKey()
    {
        using var key = RSA.Create(2048);
        return key.ExportPkcs8PrivateKeyPem();
    }

    /// <summary>
    /// Posts a command the way the wizard does, behind the authentication proxy's forwarded identity. Pass the
    /// generated proxy's wire shape (concepts as primitives), not the C# command record.
    /// </summary>
    public async Task<JsonDocument> Execute(string route, object command, string? subject = default, string? email = default, Guid? correlationId = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, route) { Content = JsonContent.Create(command, options: _json) };
        if (correlationId is not null)
        {
            request.Headers.Add("X-Correlation-ID", correlationId.Value.ToString());
        }

        if (subject is not null)
        {
            AddForwardedIdentity(request, subject, email ?? subject, attestedExchange);
        }

        using var response = await CreateClient().SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        return JsonDocument.Parse(body.Length == 0 ? "{}" : body);
    }

    /// <summary>Reads registration status through the same owner-checked API used by the browser.</summary>
    public Task<JsonDocument> RegistrationStatus(Guid registrationId, string subject) =>
        Get($"/api/invitations/organization-setup/status-for-registration?registrationId={registrationId:D}", subject);

    /// <summary>Reads the owner-checked join-invitation status through Arc's snapshot query.</summary>
    public Task<JsonDocument> InvitationStatus(Guid invitationId, string subject) =>
        Get($"/api/invitations/user-setup/status-for-invitation?invitationId={invitationId:D}", subject);

    /// <summary>Reads the owner-checked invited-organization status through Arc's snapshot query.</summary>
    public Task<JsonDocument> OrganizationInvitationStatus(Guid invitationId, string subject) =>
        Get($"/api/invitations/organization-setup/status-for-invitation?invitationId={invitationId:D}", subject);

    /// <summary>Opens the actual Arc per-query SSE transport with the invitee's forwarded identity.</summary>
    public async Task<StatusStream> WatchInvitationStatus(Guid invitationId, string subject)
    {
        var client = CreateClient();
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/invitations/user-setup/status-for-invitation?invitationId={invitationId:D}");
            request.Headers.Accept.ParseAdd("text/event-stream");
            AddForwardedIdentity(request, subject, subject, attestedExchange);
            var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();
            return new StatusStream(client, response);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    async Task<JsonDocument> Get(string route, string subject)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, route);
        AddForwardedIdentity(request, subject, subject, attestedExchange);
        using var response = await CreateClient().SendAsync(request);
        response.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    /// <summary>
    /// What the authentication proxy does after the invitee's OIDC login: exchange the invitation token for a session.
    /// </summary>
    public async Task<HttpResponseMessage> ExchangeInvitation(string token, string subject)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/_invite/exchange")
        {
            Content = JsonContent.Create(new { subject, identityProvider = IdentityProvider }, options: _json),
        };
        request.Headers.Authorization = new("Bearer", token);
        return await CreateClient().SendAsync(request);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Integration runs the real Program with isolated host stores, kernel and MongoDB.
        // The fixture owns the transport and supplies the trusted proxy's identity headers.
        using var signingKey = RSA.Create();
        signingKey.ImportFromPem(AttestationPrivateKeyPem);
        ApplyCoreSettings(builder, signingKey);
        ApplyTrustedProxyDefault(builder);
        if (attestedExchange)
        {
            ApplyAttestedExchange(builder, signingKey);
        }
        else
        {
            // Attested is the default exchange mode; a scenario that does not exercise attestation opts back into Legacy.
            builder.UseSetting("Ante:Invitations:Exchange:Mode", "Legacy");
        }

        ApplyLegalSource(builder);
        ApplyIndexedSettings(builder);
        ApplyDebugLogging(builder);

        // The Debug build of Ante carries Cratis.Chronicle.Testing, whose in-process kernel commands are authorized with
        // the Chronicle administrator policy that Arc's startup validation looks for. Chronicle's own host registers it
        // with AddChronicleAdministratorAuthorization; Ante's test host registers the same policy rather than turning the
        // validation off. Ante does not host the kernel and Release carries neither, so production authorization is unchanged.
        builder.ConfigureTestServices(ChronicleAdministratorAuthorization.Register);

        ApplyWebRoot(builder);
        if (validateScopes is not null)
        {
            builder.UseDefaultServiceProvider(options => options.ValidateScopes = validateScopes.Value);
        }

        ApplySpecificationSettings(builder);
        ApplyServiceOverrides(builder);
    }

    void ApplyCoreSettings(IWebHostBuilder builder, RSA signingKey)
    {
        builder
            .UseEnvironment(environmentName)
            .UseSetting("Ante:Invitations:Token:PrivateKeyPem", SigningKeyConfigured ? AttestationPrivateKeyPem : string.Empty)
            .UseSetting("Ante:Invitations:Token:PublicKeyPem", SigningKeyConfigured ? signingKey.ExportSubjectPublicKeyInfoPem() : string.Empty)
            .UseSetting("Cratis:Chronicle:ConnectionString", chronicleConnectionString ?? infrastructure.ChronicleConnectionString)
            .UseSetting("Cratis:MongoDB:Server", infrastructure.MongoDBServer)
            .UseSetting("Cratis:MongoDB:Database", EventStore)
            .UseSetting("Ante:EventStore", EventStore)
            .UseSetting("Ante:Audience", HostStore.LobbyAudience)
            .UseSetting("Ante:OperatorAudience", HostStore.HostAudience)
            .UseSetting("IdentityProviders:Providers:0:Name", IdentityProvider);
    }

    void ApplyTrustedProxyDefault(IWebHostBuilder builder)
    {
        // The fixture supplies the trusted proxy's identity headers unless a specification sets (or deliberately omits) the key.
        if (settings?.ContainsKey("Cratis:Arc:TrustForwardedIdentityHeaders") != true)
        {
            builder.UseSetting("Cratis:Arc:TrustForwardedIdentityHeaders", "true");
        }
    }

    static void ApplyAttestedExchange(IWebHostBuilder builder, RSA signingKey) =>
        builder
            .UseSetting("Ante:Invitations:Token:Issuer", "integration-ante")
            .UseSetting("Ante:Invitations:Token:Audience", "integration-lobby")
            .UseSetting("Ante:Invitations:Exchange:Mode", "Attested")
            .UseSetting("Ante:Invitations:Exchange:Attestation:Issuer", "integration-proxy")
            .UseSetting("Ante:Invitations:Exchange:Attestation:Audience", "integration-lobby")
            .UseSetting("Ante:Invitations:Exchange:Attestation:LobbyScope", "integration-lobby")
            .UseSetting("Ante:Invitations:Exchange:Attestation:PublicKeys:0:KeyId", "integration-key")
            .UseSetting("Ante:Invitations:Exchange:Attestation:PublicKeys:0:PublicKeyPem", signingKey.ExportSubjectPublicKeyInfoPem())
            .UseSetting("Ante:Invitations:Exchange:Attestation:Providers:0:Key", "integration-provider")
            .UseSetting("Ante:Invitations:Exchange:Attestation:Providers:0:Issuer", "https://integration.example")
            .UseSetting("Ante:Invitations:Exchange:Attestation:Providers:0:AcceptableAssurances:0", "oidc");

    void ApplyLegalSource(IWebHostBuilder builder)
    {
        if (legalDocumentSetId is null)
        {
            return;
        }

        builder.UseSetting("Ante:Legal:Source", "Inbox")
            .UseSetting("Ante:Legal:PublisherStore", hostStores[0])
            .UseSetting("Ante:Legal:DocumentSetId", legalDocumentSetId);
    }

    void ApplyIndexedSettings(IWebHostBuilder builder)
    {
        for (var index = 0; index < hostStores.Count; index++)
        {
            builder.UseSetting($"Ante:HostStores:{index}", hostStores[index]);
        }

        for (var index = 0; index < (registrationContextKeys?.Count ?? 0); index++)
        {
            builder.UseSetting($"Ante:Registration:ContextKeys:{index}", registrationContextKeys![index]);
        }
    }

    static void ApplyDebugLogging(IWebHostBuilder builder)
    {
        // ANTE_INTEGRATION_DEBUG_LOG=Cratis (any logging category) turns on debug logging for that category.
        if (Environment.GetEnvironmentVariable("ANTE_INTEGRATION_DEBUG_LOG") is { Length: > 0 } diagnosticCategory)
        {
            builder.UseSetting($"Logging:LogLevel:{diagnosticCategory}", "Debug");
        }
    }

    void ApplyWebRoot(IWebHostBuilder builder)
    {
        if (webRootPath is not null)
        {
            builder.UseWebRoot(webRootPath);

            // Development's static-web-assets manifest can overlay a frontend built in Source/Ante/wwwroot
            // onto this root. An explicit test root must serve only its own files, whether or not the
            // frontend was built before the specifications ran.
            builder.ConfigureServices((context, _) => context.HostingEnvironment.WebRootFileProvider = new PhysicalFileProvider(webRootPath));
        }
    }

    void ApplySpecificationSettings(IWebHostBuilder builder)
    {
        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
        {
            // A null value leaves the key unset, as opposed to an empty string, which configuration binding rejects.
            if (value is not null)
            {
                builder.UseSetting(key, value);
            }
        }
    }

    void ApplyServiceOverrides(IWebHostBuilder builder)
    {
        if (remoteIpAddress is not null)
        {
            // First in line, so the address is there for any middleware ahead of Ante's own - the forwarded-headers
            // middleware a deployment enables decides on it whether the connection is a trusted proxy.
            builder.ConfigureTestServices(services => services.Insert(0, ServiceDescriptor.Singleton<IStartupFilter>(new RemoteAddressStartupFilter(remoteIpAddress))));
        }

        if (legalDocuments is not null)
        {
            builder.ConfigureTestServices(services => services.Replace(ServiceDescriptor.Singleton(legalDocuments)));
        }
        if (legalDocumentFactory is not null)
        {
            builder.ConfigureTestServices(services => services.Replace(ServiceDescriptor.Scoped(legalDocumentFactory)));
        }
        if (acceptanceFenceFactory is not null)
        {
            builder.ConfigureTestServices(services => services.Replace(ServiceDescriptor.Scoped(acceptanceFenceFactory)));
        }
        if (exchangeIndexes is not null)
        {
            builder.ConfigureTestServices(services => services.Replace(ServiceDescriptor.Singleton(exchangeIndexes)));
        }
        if (configureServices is not null)
        {
            builder.ConfigureTestServices(configureServices);
        }
    }

    // The Microsoft identity platform header contract the authentication proxy forwards.
    static void AddForwardedIdentity(HttpRequestMessage request, string subject, string name, bool attested = false)
    {
        var principal = new
        {
            identityProvider = attested ? "integration-provider" : IdentityProvider,
            userId = subject,
            userDetails = name,
            userRoles = new[] { "authenticated" },
            claims = attested ? new[]
            {
                new { typ = "urn:cratis:identity:subject", val = subject },
                new { typ = "urn:cratis:identity:provider-key", val = "integration-provider" },
                new { typ = "urn:cratis:identity:issuer", val = "https://integration.example" },
            } : [],
        };
        request.Headers.Add("x-ms-client-principal-id", subject);
        request.Headers.Add("x-ms-client-principal-name", name);
        request.Headers.Add("x-ms-client-principal", Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(principal, _json))));
    }
}

/// <summary>
/// Gives every request the connection remote address a real transport would report; the in-process test server
/// reports none, which is not what a deployment's proxy connection looks like.
/// </summary>
/// <param name="address">The address to report.</param>
sealed class RemoteAddressStartupFilter(IPAddress address) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, nextMiddleware) =>
        {
            context.Connection.RemoteIpAddress = address;
            return nextMiddleware(context);
        });
        next(app);
    };
}

/// <summary>
/// Registers Chronicle's administrator authorization the way its own host does. The extension lives in
/// <c>Cratis.Chronicle.Core</c>, which Cratis.Chronicle.Testing ships for the runtime but not as a compile reference, so it is
/// called through reflection.
/// </summary>
static class ChronicleAdministratorAuthorization
{
    const string Extensions = "Cratis.Chronicle.Security.AdministratorAuthorizationServiceCollectionExtensions, Cratis.Chronicle.Core";

    public static void Register(IServiceCollection services)
    {
        var extensions = Type.GetType(Extensions, throwOnError: true)!;
        var register = extensions.GetMethod("AddChronicleAdministratorAuthorization", [typeof(IServiceCollection)])
            ?? throw new InvalidOperationException("Chronicle no longer exposes AddChronicleAdministratorAuthorization(IServiceCollection).");
        register.Invoke(null, [services]);
    }
}
