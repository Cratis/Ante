// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using System.Security.Claims;
using Ante.Invitations.Accepting;
using Ante.Invitations.Issuing;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Ante.Configuration.for_HostAppUrlConfiguration.when_getting_host_url;

public class and_the_signed_in_account_is_known : Specification
{
    const string Email = "person.one@example.com";
    IExpectedAccountEnvelopeIssuer _envelopes = null!;
    HostAppUrlConfiguration _result = null!;
    HostAppUrlConfiguration _unacceptableHint = null!;

    void Establish()
    {
        _envelopes = Substitute.For<IExpectedAccountEnvelopeIssuer>();
        _envelopes.Issue("google-key", "subject-1", Email).Returns("header.payload.signature");
        _envelopes.Issue("google-key", "subject-1", null).Returns((string?)null);
    }

    void Because()
    {
        _result = Resolve(Email);
        _unacceptableHint = Resolve("Person One <person.one@example.com>");
    }

    [Fact] void should_steer_the_host_sign_in_to_the_same_account() =>
        Assert.Contains("&login_hint=person.one%40example.com", _result.SignInPath);

    [Fact] void should_name_the_account_in_the_signed_envelope() =>
        Assert.EndsWith("&expected_account=header.payload.signature", _result.SignInPath);

    [Fact] void should_leave_out_a_hint_the_host_would_refuse() =>
        Assert.Equal("/.cratis/login/google?returnUrl=%2F", _unacceptableHint.SignInPath);

    HostAppUrlConfiguration Resolve(string email)
    {
        var signedInIdentity = Substitute.For<ISignedInIdentity>();
        signedInIdentity.ResolveProvider().Returns((IdentityProviderName)"Google");
        var user = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("email", email),
            new Claim("urn:cratis:identity:provider-key", "google-key"),
            new Claim("urn:cratis:identity:subject", "subject-1"),
        ], "AuthProxy"));
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user } };
        return HostAppUrlConfiguration.HostUrl(Options.Create(new AnteOptions()), signedInIdentity, accessor, _envelopes);
    }
}
#endif
