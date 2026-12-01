// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Ante.Organization;

/// <summary>
/// Decides whether an organization name is one of the deployment's reserved names.
/// </summary>
public static class ReservedOrganizationNames
{
    /// <summary>
    /// Determines whether the given name is reserved by configuration.
    /// </summary>
    /// <remarks>
    /// Both sides are compared in their derived form, because the derived name is the identity: a
    /// deployment that reserved <c language="csharp">Acme Corp</c> has reserved the tenant
    /// <c language="csharp">Acme-Corp</c>, so a registration typed as <c language="csharp">Acme/Corp</c> must be refused too.
    /// Without that, relaxing the typed field would be a way to reach a reserved namespace by a
    /// differently-punctuated spelling.
    /// </remarks>
    /// <param name="options">The deployment's options.</param>
    /// <param name="organizationName">The proposed organization name, as typed.</param>
    /// <returns>True when the name derives the same tenant name as a reserved name, ignoring case.</returns>
    public static bool IsReserved(AnteOptions options, string? organizationName)
    {
        if (string.IsNullOrWhiteSpace(organizationName))
        {
            return false;
        }

        var derived = TenantNameDerivation.From(organizationName);
        return options.Organization.ReservedNames.Any(reserved =>
            !string.IsNullOrWhiteSpace(reserved) &&
            string.Equals(TenantNameDerivation.From(reserved), derived, StringComparison.OrdinalIgnoreCase));
    }
}
