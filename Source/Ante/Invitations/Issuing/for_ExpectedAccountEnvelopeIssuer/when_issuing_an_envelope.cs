// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Ante.Invitations.Issuing.for_ExpectedAccountEnvelopeIssuer;

public class when_issuing_an_envelope : Specification
{
    const string Issuer = "urn:cratis:ante:StudioLobby:Default";
    const string Audience = "urn:cratis:ante:StudioLobby:Default:lobby";
    static readonly RSA _key = RSA.Create(2048);
    TokenValidationResult _validation = null!;
    JsonWebToken _token = null!;
    string? _disabled;

    async Task Because()
    {
        var tokens = Options.Create(new InvitationTokenConfig { PrivateKeyPem = _key.ExportPkcs8PrivateKeyPem(), Issuer = Issuer, Audience = Audience });
        var envelope = new ExpectedAccountEnvelopeIssuer(Options.Create(new AnteOptions { ExpectedAccountHandOff = true }), tokens)
            .Issue("google-key", "subject-1", "person.one@example.com")!;
        _disabled = new ExpectedAccountEnvelopeIssuer(Options.Create(new AnteOptions()), tokens).Issue("google-key", "subject-1", null);

        var handler = new JsonWebTokenHandler();
        _token = handler.ReadJsonWebToken(envelope);
        _validation = await handler.ValidateTokenAsync(envelope, new TokenValidationParameters
        {
            ValidIssuer = Issuer,
            ValidAudience = Audience,
            IssuerSigningKey = new RsaSecurityKey(_key.ExportParameters(false)),
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
        });
    }

    [Fact] void should_verify_with_the_invitation_key_issuer_and_audience() => Assert.True(_validation.IsValid);
    [Fact] void should_carry_the_key_id() => Assert.Equal(InvitationTokenKeys.KeyIdFor(_key), _token.Kid);
    [Fact] void should_state_its_purpose() => Assert.Equal(ExpectedAccountEnvelopeIssuer.Purpose, _token.GetClaim("purpose").Value);
    [Fact] void should_name_the_provider() => Assert.Equal("google-key", _token.GetClaim("provider").Value);
    [Fact] void should_name_the_subject() => Assert.Equal("subject-1", _token.Subject);
    [Fact] void should_carry_the_hint() => Assert.Equal("person.one@example.com", _token.GetClaim("login_hint").Value);
    [Fact] void should_be_short_lived() => Assert.True(_token.ValidTo - _token.IssuedAt <= ExpectedAccountEnvelopeIssuer.Lifetime);
    [Fact] void should_issue_nothing_when_the_hand_off_check_is_not_enabled() => Assert.Null(_disabled);
}
#endif
