// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using Cratis.Arc;
using Cratis.Arc.Tenancy;

namespace Ante.for_AnteTenancy.when_applying;

/// <summary>
/// The invitation exchange and the identity lookup that follows it must find the same attested session. They only do when
/// the tenant that selects the database is the deployment's namespace for both, whatever a request says.
/// </summary>
public class and_a_namespace_is_configured : Specification
{
    ArcOptions _options = null!;

    void Establish() => _options = new();

    void Because() => AnteTenancy.Apply(_options, new AnteOptions { Namespace = "hive-consulting" });

    [Fact] void should_resolve_every_tenant_to_the_fixed_resolver() => Assert.Equal(TenantResolverType.Fixed, _options.Tenancy.ResolverType);
    [Fact] void should_resolve_to_the_configured_namespace() => Assert.Equal("hive-consulting", _options.Tenancy.FixedTenantId);
}
#endif
