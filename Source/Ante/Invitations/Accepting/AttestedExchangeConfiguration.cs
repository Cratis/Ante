// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Ante.Invitations.Accepting;

/// <summary>
/// Selects one invitation-exchange protocol for the entire deployment.
/// </summary>
public enum InvitationExchangeMode
{
    /// <summary>
    /// Retains the released capability-bearer exchange without signed authentication evidence.
    /// </summary>
    Legacy,

    /// <summary>
    /// Requires AuthProxy's staged, signed exchange; it never falls back to Legacy.
    /// </summary>
    Attested,
}

/// <summary>
/// Configures the invitation exchange independently of the invitation capability signing keys.
/// </summary>
public class InvitationExchangeConfig
{
    /// <summary>
    /// Gets or sets the selected exchange protocol. The default preserves existing installations.
    /// </summary>
    public InvitationExchangeMode Mode { get; set; } = InvitationExchangeMode.Attested;

    /// <summary>
    /// Gets or sets the trusted AuthProxy assertion authority in attested mode.
    /// </summary>
    public InvitationAttestationTrustConfig Attestation { get; set; } = new();

    /// <summary>
    /// Gets or sets a value indicating whether a completion must carry the provider-verified email of the
    /// invited recipient. Defaults to <see langword="false"/>: the invitation capability is the recipient
    /// authority and the account that accepts it need not own the invited address. A completion that does carry a
    /// verified email must always carry the recipient's, whatever this setting.
    /// </summary>
    /// <remarks>
    /// Set it together with AuthProxy's <c language="text">Invite:RequireVerifiedEmail</c>, which is what makes AuthProxy collect
    /// and sign that evidence.
    /// </remarks>
    public bool RequireRecipientEmailEvidence { get; set; }
}

/// <summary>
/// Pins the AuthProxy attestation authority and the permitted canonical providers.
/// </summary>
public class InvitationAttestationTrustConfig
{
    /// <summary>
    /// Gets or sets the exact assertion issuer.
    /// </summary>
    public string Issuer { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the exact assertion audience.
    /// </summary>
    public string Audience { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the lobby authentication scope shared with AuthProxy's tenant resolver.
    /// </summary>
    public string LobbyScope { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the maximum signed assertion lifetime, in seconds.
    /// </summary>
    public int MaximumLifetimeSeconds { get; set; } = 60;

    /// <summary>
    /// Gets or sets the maximum permitted age of provider authentication, in seconds.
    /// </summary>
    public int MaximumAuthenticationAgeSeconds { get; set; } = 900;

    /// <summary>
    /// Gets or sets the pinned AuthProxy public keys selected by their JWT key identifiers.
    /// </summary>
    public IList<InvitationAttestationPublicKey> PublicKeys { get; set; } = [];

    /// <summary>
    /// Gets or sets the only provider keys, canonical authorities, and assurance values admissible for exchange.
    /// </summary>
    public IList<InvitationAttestationProvider> Providers { get; set; } = [];
}

/// <summary>
/// Pins one AuthProxy RSA attestation verification key.
/// </summary>
public class InvitationAttestationPublicKey
{
    /// <summary>
    /// Gets or sets the exact JWT header kid.
    /// </summary>
    public string KeyId { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the public RSA key in PEM format. Never configure AuthProxy's private key here.
    /// </summary>
    public string PublicKeyPem { get; set; } = string.Empty;
}

/// <summary>
/// Names one eligible canonical provider and its explicitly approved assurance values.
/// </summary>
public class InvitationAttestationProvider
{
    /// <summary>
    /// The placeholder an issuer may hold for the directory of a multi-tenant provider, as Microsoft Entra ID's
    /// <c language="text">common</c> metadata writes it.
    /// </summary>
    public const string TenantIdPlaceholder = "{tenantid}";

    /// <summary>
    /// Gets or sets AuthProxy's configured canonical provider registration key.
    /// </summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets AuthProxy's configured canonical provider authority.
    /// </summary>
    /// <remarks>
    /// A provider that signs people in from any directory, such as Microsoft Entra ID through the <c language="text">common</c>
    /// authority, issues under each person's own directory. Write the issuer with <see cref="TenantIdPlaceholder"/>
    /// in place of the directory, for example <c language="text">https://login.microsoftonline.com/{tenantid}/v2.0</c>, and it matches
    /// that issuer for any directory id (a GUID); every other character must match exactly.
    /// </remarks>
    public string Issuer { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the provider-derived assurance values accepted for invitations.
    /// </summary>
    public IList<string> AcceptableAssurances { get; set; } = [];

    /// <summary>
    /// Gets a value indicating whether the issuer holds exactly one <see cref="TenantIdPlaceholder"/>, or none.
    /// </summary>
    internal bool HasValidIssuerTemplate
    {
        get
        {
            var first = Issuer.IndexOf(TenantIdPlaceholder, StringComparison.Ordinal);
            return first < 0 || Issuer.IndexOf(TenantIdPlaceholder, first + 1, StringComparison.Ordinal) < 0;
        }
    }

    /// <summary>
    /// Determines whether an asserted provider issuer is this provider's issuer.
    /// </summary>
    /// <param name="issuer">The asserted issuer.</param>
    /// <returns>True when it is the issuer, or the issuer template filled with one directory id.</returns>
    internal bool IsIssuedBy(string? issuer)
    {
        if (issuer is null)
        {
            return false;
        }

        var placeholder = Issuer.IndexOf(TenantIdPlaceholder, StringComparison.Ordinal);
        if (placeholder < 0)
        {
            return string.Equals(issuer, Issuer, StringComparison.Ordinal);
        }

        var prefix = Issuer[..placeholder];
        var suffix = Issuer[(placeholder + TenantIdPlaceholder.Length)..];
        if (issuer.Length <= prefix.Length + suffix.Length ||
            !issuer.StartsWith(prefix, StringComparison.Ordinal) ||
            !issuer.EndsWith(suffix, StringComparison.Ordinal))
        {
            return false;
        }

        var tenant = issuer[prefix.Length..^suffix.Length];
        return Guid.TryParseExact(tenant, "D", out var parsed) && string.Equals(tenant, parsed.ToString("D"), StringComparison.Ordinal);
    }
}

/// <summary>
/// The exception thrown when an attested invitation exchange cannot establish its trust boundary.
/// </summary>
public class InvitationExchangeMisconfigured : Exception
{
    /// <summary>
    /// Creates an invitation exchange configuration failure.
    /// </summary>
    /// <param name="message">The nonsecret failure description.</param>
    public InvitationExchangeMisconfigured(string message) : base(message)
    {
    }

    /// <summary>
    /// Creates an invitation exchange configuration failure with a key-parsing cause.
    /// </summary>
    /// <param name="message">The nonsecret failure description.</param>
    /// <param name="inner">The key-parsing cause.</param>
    public InvitationExchangeMisconfigured(string message, Exception inner) : base(message, inner)
    {
    }
}
