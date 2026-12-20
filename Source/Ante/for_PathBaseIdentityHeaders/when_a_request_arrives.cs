// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Microsoft.AspNetCore.Http;

namespace Ante.for_PathBaseIdentityHeaders;

public class when_a_request_arrives : Specification
{
    DefaultHttpContext _underThePath = null!;
    DefaultHttpContext _pastTheProxy = null!;

    static DefaultHttpContext RequestWithIdentity(string pathBase)
    {
        var context = new DefaultHttpContext();
        context.Request.PathBase = pathBase;
        context.Request.Headers["x-ms-client-principal"] = "principal";
        context.Request.Headers["X-MS-CLIENT-PRINCIPAL-ID"] = "id";
        context.Request.Headers["Accept-Language"] = "nb";
        return context;
    }

    void Because()
    {
        _underThePath = RequestWithIdentity("/lobby");
        _pastTheProxy = RequestWithIdentity(string.Empty);
        PathBaseIdentityHeaders.RemoveOutsidePathBase(_underThePath.Request);
        PathBaseIdentityHeaders.RemoveOutsidePathBase(_pastTheProxy.Request);
    }

    [Fact] void should_keep_the_identity_the_proxy_forwarded_under_the_path() => _underThePath.Request.Headers.ContainsKey("x-ms-client-principal").ShouldBeTrue();
    [Fact] void should_remove_an_identity_sent_past_the_proxy() => _pastTheProxy.Request.Headers.ContainsKey("x-ms-client-principal").ShouldBeFalse();
    [Fact] void should_remove_it_whatever_its_casing() => _pastTheProxy.Request.Headers.ContainsKey("x-ms-client-principal-id").ShouldBeFalse();
    [Fact] void should_keep_other_headers() => _pastTheProxy.Request.Headers.ContainsKey("Accept-Language").ShouldBeTrue();
}
#endif
