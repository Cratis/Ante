// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Ante.Invitations.Issuing;

/// <summary>
/// Mints the envelope that names, to the host's AuthProxy, the account a hand-off expects.
/// </summary>
public interface IExpectedAccountEnvelopeIssuer
{
    /// <summary>
    /// Issues an envelope naming the account, or nothing when the hand-off check is not enabled.
    /// </summary>
    /// <param name="providerKey">The canonical provider key of the account.</param>
    /// <param name="subject">The canonical subject of the account.</param>
    /// <param name="loginHint">The address to steer the provider to, when known.</param>
    /// <returns>A compact JWS, or null when no envelope is issued.</returns>
    string? Issue(string providerKey, string subject, string? loginHint);
}

/// <summary>
/// Signs the expected-account envelope with the invitation signing key, issuer and audience, which the host's AuthProxy
/// already trusts for invitations. The <c language="text">purpose</c> claim keeps the two kinds of token apart.
/// </summary>
/// <param name="options">The Ante options.</param>
/// <param name="tokens">The invitation signing configuration.</param>
public class ExpectedAccountEnvelopeIssuer(IOptions<AnteOptions> options, IOptions<InvitationTokenConfig> tokens) : IExpectedAccountEnvelopeIssuer
{
    /// <summary>
    /// The purpose AuthProxy requires of an expected-account envelope.
    /// </summary>
    public const string Purpose = "account-hand-off";

    /// <summary>
    /// How long an envelope stays usable. Well inside AuthProxy's default five-minute maximum; the lobby asks for a fresh
    /// one right before it navigates.
    /// </summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(2);

    /// <inheritdoc/>
    public string? Issue(string providerKey, string subject, string? loginHint)
    {
        var config = tokens.Value;
        if (!options.Value.ExpectedAccountHandOff
            || string.IsNullOrWhiteSpace(providerKey)
            || string.IsNullOrWhiteSpace(subject)
            || string.IsNullOrWhiteSpace(config.PrivateKeyPem))
        {
            return null;
        }

        var claims = new List<Claim>
        {
            new("purpose", Purpose),
            new("provider", providerKey),
            new(JwtRegisteredClaimNames.Sub, subject),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };
        if (!string.IsNullOrEmpty(loginHint))
        {
            claims.Add(new("login_hint", loginHint));
        }

        using var rsa = RSA.Create();
        rsa.ImportFromPem(config.PrivateKeyPem);
        var securityKey = new RsaSecurityKey(rsa) { KeyId = InvitationTokenKeys.KeyIdFor(rsa) };
        var signingCredentials = new SigningCredentials(securityKey, SecurityAlgorithms.RsaSha256)
        {
            // The RSA is disposed when this method returns; a cached signature provider would keep using it.
            CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false },
        };

        var now = DateTimeOffset.UtcNow;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = config.Issuer,
            Audience = config.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = (now + Lifetime).UtcDateTime,
            SigningCredentials = signingCredentials,
        });
    }
}
