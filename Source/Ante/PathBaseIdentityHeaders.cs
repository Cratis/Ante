// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Ante;

/// <summary>
/// Removes forwarded identity from requests that did not reach Ante under <see cref="AnteOptions.PathBase"/>.
/// </summary>
/// <remarks>
/// Under a path base the lobby's pages and API are reached only through the authenticating proxy, which strips
/// whatever identity a caller sent and forwards the signed-in one. The invitation endpoints a proxy calls directly
/// (<c language="text">/_invite</c>, <c language="text">/.well-known/ante</c>) are routed to Ante past the proxy, so on them
/// an identity header can only be one a caller made up. Removing it there is what lets the deployment trust forwarded
/// identity (<c language="text">Cratis:Arc:TrustForwardedIdentityHeaders</c>) for the lobby at all.
/// </remarks>
public static class PathBaseIdentityHeaders
{
    const string ForwardedIdentityPrefix = "x-ms-client-principal";

    /// <summary>
    /// Adds the middleware that removes forwarded identity outside the path base. Call it after
    /// <see cref="UsePathBaseExtensions.UsePathBase(IApplicationBuilder, PathString)"/>.
    /// </summary>
    /// <param name="app">The application.</param>
    public static void Use(IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            RemoveOutsidePathBase(context.Request);
            await next(context);
        });

    /// <summary>
    /// Removes every forwarded identity header from a request that did not come under the path base.
    /// </summary>
    /// <param name="request">The request.</param>
    public static void RemoveOutsidePathBase(HttpRequest request)
    {
        if (request.PathBase.HasValue)
        {
            return;
        }

        foreach (var name in request.Headers.Keys.Where(name => name.StartsWith(ForwardedIdentityPrefix, StringComparison.OrdinalIgnoreCase)).ToArray())
        {
            request.Headers.Remove(name);
        }
    }
}
