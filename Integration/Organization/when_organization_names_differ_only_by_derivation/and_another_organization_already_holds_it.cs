// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Ante.Integration.given;
using Ante.Invitations.OrganizationSetup;
using Ante.Organization;
using Ante.Organization.Names;
using Microsoft.Extensions.DependencyInjection;

namespace Ante.Integration.Organization.when_organization_names_differ_only_by_derivation;

/// <summary>
/// Identity stays on the derived tenant name, so two organization names typed differently - one with a space,
/// one with a character a namespace cannot hold - derive one identifier and cannot both exist. The command
/// handlers refuse the second against the claimed-name read model; this proves the kernel refuses it too, at
/// append time, which is the only thing that holds when two registrations race past that read model.
/// </summary>
[Collection(ChronicleCollection.Name)]
public class and_another_organization_already_holds_it : a_running_ante
{
    readonly string _suffix = Guid.NewGuid().ToString("N")[..8];
    IAppendResult _first;
    IAppendResult _derivationEquivalent;
    IAppendResult _unrelated;

    string TypedWithSpace => $"Derived {_suffix} Corp";
    string TypedWithSlash => $"Derived/{_suffix}.Corp";
    string TypedUnrelated => $"Unrelated {_suffix} Corp";

    async Task Because()
    {
        await using var scope = Ante.Services.CreateAsyncScope();
        var eventLog = scope.ServiceProvider.GetRequiredService<IEventStore>().EventLog;

        _first = await eventLog.Append(Guid.NewGuid().ToString("D"), Completed(TypedWithSpace, "Grace", "Hopper"));
        _derivationEquivalent = await eventLog.Append(Guid.NewGuid().ToString("D"), Completed(TypedWithSlash, "Ada", "Lovelace"));
        _unrelated = await eventLog.Append(Guid.NewGuid().ToString("D"), Completed(TypedUnrelated, "Alan", "Turing"));
    }

    // Composed the way the command handler composes it: the derived name is the identifier, the typed name
    // travels beside it.
    static OrganizationSetupCompleted Completed(string typed, string firstName, string lastName) =>
        new(
            TenantNameDerivation.From(typed),
            "github",
            $"subject-{Guid.NewGuid():N}",
            firstName,
            MiddleName.NotSet,
            lastName,
            $"{Guid.NewGuid():N}@example.com",
            ["Owner"])
        {
            DisplayName = typed
        };

    [Fact]
    void should_derive_one_tenant_name_from_both_spellings() =>
        TenantNameDerivation.From(TypedWithSlash).ShouldEqual(TenantNameDerivation.From(TypedWithSpace));

    [Fact] void should_let_the_first_organization_claim_the_derived_name() => _first.IsSuccess.ShouldBeTrue();
    [Fact] void should_refuse_a_spelling_that_derives_the_same_tenant_name() => _derivationEquivalent.IsSuccess.ShouldBeFalse();

    [Fact]
    void should_violate_the_unique_organization_name_constraint() =>
        _derivationEquivalent.ConstraintViolations.Select(_ => _.ConstraintName.Value).ShouldContainOnly(OrganizationSetupConstraintNames.UniqueOrganizationName);

    [Fact] void should_still_accept_a_name_that_derives_a_different_tenant_name() => _unrelated.IsSuccess.ShouldBeTrue();
}
