using System.Net;
using Deckard.Api.Contracts;
using Deckard.Core.Access;
using Deckard.IntegrationTests.Infrastructure;
using Deckard.IntegrationTests.Licenses;
using Shouldly;
using static Deckard.IntegrationTests.Access.AccessRequests;

namespace Deckard.IntegrationTests.Access;

/// <summary>Contract "Acessos" (US1 scenarios 2–4, FR-003 to FR-008). "Today" is 2026-03-15.</summary>
public sealed class AccessGrantTests(SqlServerFixture database) : IntegrationTest(database)
{
    private static readonly DateOnly Today = new(2026, 3, 15);

    private async Task<(long SystemId, long PersonId)> SeedAsync()
    {
        var system = await AdminClient.CreateSystemAsync(NewSystem());
        return (system.Id, await Data.ManualPersonAsync("João"));
    }

    [Fact]
    public async Task Grant_shows_on_the_person_with_account_and_start()
    {
        var (systemId, personId) = await SeedAsync();

        var grant = await AdminClient.GrantAccessOkAsync(AccessTo(systemId, personId, "joao.silva", new DateOnly(2026, 2, 1)));

        grant.CreatedBy.ShouldBe("admin@spin");
        var access = (await AdminClient.PersonAccessesAsync(personId)).ShouldHaveSingleItem();
        access.System.Name.ShouldBe("ERP");
        access.Account.ShouldBe("joao.silva");
        access.StartDate.ShouldBe(new DateOnly(2026, 2, 1));
        access.EndDate.ShouldBeNull();
    }

    [Fact]
    public async Task Start_defaults_to_today() =>
        (await AdminClient.GrantAccessOkAsync(AccessTo((await SeedAsync()).SystemId, (await Data.ManualPersonAsync("Ana")))))
            .StartDate.ShouldBe(Today);

    [Fact]
    public async Task Second_open_access_to_the_same_system_is_refused()
    {
        var (systemId, personId) = await SeedAsync();
        await AdminClient.GrantAccessOkAsync(AccessTo(systemId, personId));

        var detail = await AdminClient.GrantAccessAsync(AccessTo(systemId, personId, "outra")).ShouldConflictAsync();

        detail.ShouldBe("Esta pessoa já tem acesso aberto a este sistema.");
    }

    [Fact]
    public async Task Revoked_access_stays_in_history_and_allows_a_new_one()
    {
        var (systemId, personId) = await SeedAsync();
        var grant = await AdminClient.GrantAccessOkAsync(AccessTo(systemId, personId, start: new DateOnly(2026, 1, 1)));

        var revoked = await AdminClient.PostJsonAsync($"/api/access-grants/{grant.Id}/revoke", new RevokeAccessRequest(new DateOnly(2026, 2, 1), "saiu do projeto"))
            .ShouldBeAsync<AccessGrantResponse>(HttpStatusCode.OK);
        revoked.EndReason.ShouldBe(AccessEndReason.Revocation);
        revoked.EndDate.ShouldBe(new DateOnly(2026, 2, 1));
        revoked.ClosedBy.ShouldBe("admin@spin");
        revoked.Note.ShouldBe("saiu do projeto");

        await AdminClient.GrantAccessAsync(AccessTo(systemId, personId, start: new DateOnly(2026, 1, 20))).ShouldConflictAsync();
        await AdminClient.GrantAccessOkAsync(AccessTo(systemId, personId, start: new DateOnly(2026, 2, 1)));
        (await AdminClient.PersonAccessesAsync(personId)).Length.ShouldBe(2);
    }

    public static TheoryData<string, string?> InvalidGrants => new()
    {
        { "", null },
        { new string('x', 201), null },
        { "ok", "2026-03-16" },
    };

    [Theory]
    [MemberData(nameof(InvalidGrants))]
    public async Task Invalid_grant_is_a_validation_problem(string account, string? start)
    {
        var (systemId, personId) = await SeedAsync();

        await AdminClient.GrantAccessAsync(AccessTo(systemId, personId, account, start is null ? null : DateOnly.Parse(start)))
            .ShouldBeBadRequestAsync();
    }

    [Fact]
    public async Task Revocation_rules()
    {
        var (systemId, personId) = await SeedAsync();
        var grant = await AdminClient.GrantAccessOkAsync(AccessTo(systemId, personId, start: new DateOnly(2026, 2, 1)));

        await AdminClient.PostJsonAsync($"/api/access-grants/{grant.Id}/revoke", new RevokeAccessRequest(Today.AddDays(1), null)).ShouldBeBadRequestAsync();
        await AdminClient.PostJsonAsync($"/api/access-grants/{grant.Id}/revoke", new RevokeAccessRequest(new DateOnly(2026, 1, 1), null)).ShouldConflictAsync();

        await AdminClient.PostJsonAsync($"/api/access-grants/{grant.Id}/revoke", new RevokeAccessRequest(null, null))
            .ShouldBeAsync<AccessGrantResponse>(HttpStatusCode.OK);
        await AdminClient.PostJsonAsync($"/api/access-grants/{grant.Id}/revoke", new RevokeAccessRequest(null, null)).ShouldConflictAsync();
        (await AdminClient.PostJsonAsync("/api/access-grants/999999/revoke", new RevokeAccessRequest(null, null))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Correction_needs_a_note_and_leaves_an_empty_period()
    {
        var (systemId, personId) = await SeedAsync();
        var grant = await AdminClient.GrantAccessOkAsync(AccessTo(systemId, personId, start: new DateOnly(2026, 2, 1)));

        await AdminClient.PostJsonAsync($"/api/access-grants/{grant.Id}/correction", new AccessCorrectionRequest("  ")).ShouldBeBadRequestAsync();

        var corrected = await AdminClient.PostJsonAsync($"/api/access-grants/{grant.Id}/correction", new AccessCorrectionRequest("pessoa errada"))
            .ShouldBeAsync<AccessGrantResponse>(HttpStatusCode.OK);
        corrected.EndReason.ShouldBe(AccessEndReason.Correction);
        corrected.EndDate.ShouldBe(corrected.StartDate);
        corrected.Note.ShouldBe("pessoa errada");
    }

    [Fact]
    public async Task Refused_targets()
    {
        var (systemId, _) = await SeedAsync();
        var inactive = await AdminClient.CreateSystemAsync(NewSystem("Legado"));
        await AdminClient.PostAsync($"/api/access-systems/{inactive.Id}/deactivate", null, TestContext.Current.CancellationToken);
        var ana = await Data.ManualPersonAsync("Ana");
        var deactivated = await Data.ManualPersonAsync("Bruno", isActive: false);
        var offboarded = await Data.ManualPersonAsync("Carla");
        await Data.OffboardedPersonAsync(offboarded, new DateOnly(2026, 3, 1));

        (await AdminClient.GrantAccessAsync(AccessTo(inactive.Id, ana)).ShouldConflictAsync()).ShouldBe(AccessRules.InactiveSystem);
        (await AdminClient.GrantAccessAsync(AccessTo(systemId, deactivated)).ShouldConflictAsync()).ShouldBe(AccessRules.InactivePerson);
        (await AdminClient.GrantAccessAsync(AccessTo(systemId, offboarded)).ShouldConflictAsync()).ShouldBe(AccessRules.OffboardedPerson);
    }

    [Fact]
    public async Task Entra_person_disabled_in_the_tenant_receives_access()
    {
        var (systemId, _) = await SeedAsync();
        var disabled = await Data.EntraPersonAsync("Diego", accountEnabled: false);

        await AdminClient.GrantAccessOkAsync(AccessTo(systemId, disabled));
    }

    [Fact]
    public async Task Missing_system_or_person_is_not_found()
    {
        var (systemId, personId) = await SeedAsync();

        (await AdminClient.GrantAccessAsync(AccessTo(999_999, personId))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await AdminClient.GrantAccessAsync(AccessTo(systemId, 999_999))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await AdminClient.Get("/api/persons/999999/accesses")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Viewer_reads_but_does_not_write()
    {
        var (systemId, personId) = await SeedAsync();
        var grant = await AdminClient.GrantAccessOkAsync(AccessTo(systemId, personId));

        (await ViewerClient.Get($"/api/persons/{personId}/accesses")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ViewerClient.GrantAccessAsync(AccessTo(systemId, personId))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ViewerClient.PostJsonAsync($"/api/access-grants/{grant.Id}/revoke", new RevokeAccessRequest(null, null))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ViewerClient.PostJsonAsync($"/api/access-grants/{grant.Id}/correction", new AccessCorrectionRequest("x"))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
