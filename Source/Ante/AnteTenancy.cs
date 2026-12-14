// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc;
using Cratis.Arc.Tenancy;

namespace Ante;

/// <summary>
/// Pins Arc's tenant to <see cref="AnteOptions.Namespace"/>, the same value Chronicle is already pinned to by
/// <see cref="FixedNamespaceResolver"/>.
/// </summary>
/// <remarks>
/// Ante is single-tenant per deployment, so one value has to decide where everything lives. Arc's tenant decides the
/// MongoDB database (a tenant other than the default one adds a suffix to the database name), and by default it is read
/// from the request. Left alone, the lobby's own writes and the lookups that depend on them disagree about where they are:
/// the invitation exchange runs before Arc's tenancy middleware and stores the attested session in the database of the
/// default tenant, while a request that carries a tenant header (every request AuthProxy forwards does) looks for it in the
/// database of that tenant. The session is never found, the identity carries no invitation and the person is told the
/// invitation is no longer pending. Namespace <c language="text">Default</c> hides this, because the two databases are the same.
/// </remarks>
public static class AnteTenancy
{
    /// <summary>
    /// Makes every request, and every piece of work without one, resolve to the deployment's namespace.
    /// </summary>
    /// <param name="options">The <see cref="ArcOptions"/> to configure.</param>
    /// <param name="ante">The Ante options naming the namespace.</param>
    public static void Apply(ArcOptions options, AnteOptions ante) => options.UseFixedTenancy(ante.Namespace);
}
