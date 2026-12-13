// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Ante.Onboarding.AccessControl;

/// <summary>
/// The access-control part of the onboarding contract, bound from <c language="csharp">Ante:Onboarding:AccessControl</c>.
/// </summary>
public class AccessControlOnboardingOptions
{
    /// <summary>
    /// Gets or sets the Chronicle stores whose outbox publishes the application's Cratis Identity access-control declaration
    /// (<c language="csharp">AccessControlDeclared</c>). Each declared role that is not operator only becomes grantable by an
    /// invitation, beside <see cref="OnboardingOptions.Personas"/>. Unset or empty leaves invitations restricted by
    /// <see cref="OnboardingOptions.Personas"/> alone, as before.
    /// </summary>
    public string[]? DeclarationStores { get; set; }

    /// <summary>
    /// Gets the configured declaration stores, or none when the onboarding contract is not enabled.
    /// </summary>
    /// <param name="onboarding">The onboarding contract.</param>
    /// <returns>The declaration stores.</returns>
    public static IReadOnlyList<string> StoresOf(OnboardingOptions onboarding) =>
        onboarding is { Enabled: true, AccessControl.DeclarationStores: { Length: > 0 } stores } ? stores : [];
}
