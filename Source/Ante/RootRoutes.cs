// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Ante;

/// <summary>
/// Routes called directly by probes or by the fronting proxy, outside the lobby mount.
/// </summary>
internal static class RootRoutes
{
    public const string Health = "/healthz";
    public const string InvitationExchangePrefix = "/_invite";
    public const string InvitationMetadataPrefix = "/.well-known/ante";
    public const string InvitationStage = InvitationExchangePrefix + "/stage";
    public const string InvitationExchange = InvitationExchangePrefix + "/exchange";

    public static IReadOnlyList<string> ReservedPrefixes { get; } = [Health, InvitationExchangePrefix, InvitationMetadataPrefix];
}
