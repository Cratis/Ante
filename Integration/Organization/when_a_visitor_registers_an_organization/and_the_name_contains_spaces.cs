// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Ante.Contracts.Organization;
using Ante.Integration.given;

namespace Ante.Integration.Organization.when_a_visitor_registers_an_organization;

/// <summary>
/// The organization name is free text, and this is the only place a published payload can be asserted: the
/// host receives the derived tenant name - the identifier it provisions a namespace from - alongside the
/// name the person actually typed. A second visitor typing a differently-punctuated spelling of the same
/// name derives the same tenant and is refused, which is the consequence of keeping identity on the
/// derived value.
/// </summary>
[Collection(ChronicleCollection.Name)]
public class and_the_name_contains_spaces : a_running_ante
{
    readonly Guid _registrationId = Guid.NewGuid();
    readonly Guid _secondRegistrationId = Guid.NewGuid();
    readonly string _subject = $"visitor-{Guid.NewGuid():N}";
    readonly string _secondSubject = $"visitor-{Guid.NewGuid():N}";
    readonly string _email = $"{Guid.NewGuid():N}@example.com";
    readonly string _suffix = Guid.NewGuid().ToString("N")[..8];
    JsonDocument _result;
    JsonDocument _duplicate;
    JsonDocument _status;
    OrganizationRegistrationCompleted _completed;

    string Typed => $"Spaced {_suffix} Corp";
    string Derived => $"Spaced-{_suffix}-Corp";
    string DerivationEquivalent => $"Spaced/{_suffix}.Corp";

    async Task Because()
    {
        await Start(_registrationId, _subject);
        _result = await ExecuteOnceProjected(
            "/api/organization/registration",
            new { registrationId = _registrationId, organizationName = Typed, firstName = "Grace", lastName = "Hopper", acceptedLegalTerms = false, acceptedLegalVersion = string.Empty },
            _subject,
            _email);
        _completed = await Host.WaitForFromAnte<OrganizationRegistrationCompleted>(_registrationId.ToString());

        // The host receives the publication off the outbox, which does not wait for the status projection, so
        // the first status answer can still be the pending one with no name on it. Waiting for a name - not for
        // the right name - leaves the assertion below free to fail on the typed one.
        _status = await Eventually.Get(
            async () =>
            {
                var status = await Ante.RegistrationStatus(_registrationId, _subject);
                return status.RootElement.GetProperty("data").GetProperty("organizationName").GetString()?.Length > 0 ? status : null;
            },
            what: "the projected registration status to report an organization name");

        await Start(_secondRegistrationId, _secondSubject);
        _duplicate = await Ante.Execute(
            "/api/organization/registration",
            new { registrationId = _secondRegistrationId, organizationName = DerivationEquivalent, firstName = "Ada", lastName = "Lovelace", acceptedLegalTerms = false, acceptedLegalVersion = string.Empty },
            _secondSubject,
            $"{Guid.NewGuid():N}@example.com");
    }

    async Task Start(Guid registrationId, string subject)
    {
        var started = await Ante.Execute(
            "/api/organization/registration/start", new { registrationId }, subject, $"{Guid.NewGuid():N}@example.com");
        if (!IsSuccess(started))
        {
            throw new InvalidOperationException($"Registration start did not succeed: {started.RootElement}");
        }
    }

    [Fact] void should_accept_a_name_with_spaces() => IsSuccess(_result).ShouldBeTrue();
    [Fact] void should_publish_the_derived_tenant_name() => _completed.TenantName.Value.ShouldEqual(Derived);
    [Fact] void should_publish_the_name_the_person_typed() => _completed.DisplayName.Value.ShouldEqual(Typed);

    // The status query is what the wizard resolves the host destination from, so it has to answer with the
    // derived name - a hostname cannot hold a space.
    [Fact]
    void should_report_the_derived_name_as_the_status_organization_name() =>
        _status.RootElement.GetProperty("data").GetProperty("organizationName").GetString().ShouldEqual(Derived);

    [Fact] void should_refuse_a_name_that_derives_the_same_tenant() => IsSuccess(_duplicate).ShouldBeFalse();
}
