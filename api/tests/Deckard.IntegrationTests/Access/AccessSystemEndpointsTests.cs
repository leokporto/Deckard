using System.Net;
using System.Text.Json;
using Deckard.Api.Contracts;
using Deckard.Core.Access;
using Deckard.IntegrationTests.Infrastructure;
using Deckard.IntegrationTests.Licenses;
using Microsoft.AspNetCore.Mvc;
using Shouldly;
using static Deckard.IntegrationTests.Access.AccessRequests;

namespace Deckard.IntegrationTests.Access;

/// <summary>Contract "Sistemas de acesso" (US1, FR-001, FR-002, FR-008). "Today" is 2026-03-15.</summary>
public sealed class AccessSystemEndpointsTests(SqlServerFixture database) : IntegrationTest(database)
{
    [Fact]
    public async Task Create_registers_an_active_system()
    {
        var system = await AdminClient.CreateSystemAsync(NewSystem());

        system.IsActive.ShouldBeTrue();
        system.OpenGrantCount.ShouldBe(0);

        var list = await AdminClient.Get("/api/access-systems").ShouldBeAsync<AccessSystemListItem[]>(HttpStatusCode.OK);
        list.ShouldHaveSingleItem().Name.ShouldBe("ERP");
    }

    public static TheoryData<SystemRequest> InvalidRequests => new()
    {
        NewSystem(name: ""),
        NewSystem(name: "   "),
        NewSystem(name: new string('x', 201)),
        NewSystem(description: new string('x', 501)),
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public async Task Invalid_system_is_a_validation_problem(SystemRequest request) =>
        await AdminClient.PostJsonAsync("/api/access-systems", request).ShouldBeBadRequestAsync();

    [Fact]
    public async Task Name_is_unique_ignoring_case_and_spaces()
    {
        await AdminClient.CreateSystemAsync(NewSystem("ERP"));

        var detail = await AdminClient.PostJsonAsync("/api/access-systems", NewSystem(" erp ")).ShouldConflictAsync();

        detail.ShouldBe("Já existe um sistema com este nome.");
    }

    [Fact]
    public async Task Update_changes_the_fields()
    {
        var system = await AdminClient.CreateSystemAsync(NewSystem());

        var updated = await AdminClient.PutJsonAsync($"/api/access-systems/{system.Id}", new SystemRequest("ERP Protheus", "novo", "obs"))
            .ShouldBeAsync<AccessSystemDetail>(HttpStatusCode.OK);

        updated.Name.ShouldBe("ERP Protheus");
        updated.Notes.ShouldBe("obs");
        (await AdminClient.PutJsonAsync("/api/access-systems/999999", NewSystem())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await AdminClient.Get("/api/access-systems/999999")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Detail_lists_who_has_access()
    {
        var system = await AdminClient.CreateSystemAsync(NewSystem());
        var ana = await Data.ManualPersonAsync("Ana");
        await AdminClient.GrantAccessOkAsync(AccessTo(system.Id, ana, "ana.souza"));

        var detail = await AdminClient.SystemDetailAsync(system.Id);

        detail.OpenGrantCount.ShouldBe(1);
        var grant = detail.OpenGrants.ShouldHaveSingleItem();
        grant.Person.DisplayName.ShouldBe("Ana");
        grant.Account.ShouldBe("ana.souza");
    }

    [Fact]
    public async Task Deactivation_with_open_accesses_is_refused_with_the_list_and_changes_nothing()
    {
        var system = await AdminClient.CreateSystemAsync(NewSystem());
        var ana = await Data.ManualPersonAsync("Ana");
        var bruno = await Data.ManualPersonAsync("Bruno");
        await AdminClient.GrantAccessOkAsync(AccessTo(system.Id, ana, "ana"));
        await AdminClient.GrantAccessOkAsync(AccessTo(system.Id, bruno, "bruno"));

        var problem = await AdminClient.PostAsync($"/api/access-systems/{system.Id}/deactivate", null, TestContext.Current.CancellationToken)
            .ShouldBeAsync<ProblemDetails>(HttpStatusCode.Conflict);

        problem.Detail.ShouldBe(AccessRules.HasOpenGrants);
        var openGrants = ((JsonElement)problem.Extensions["openGrants"]!).Deserialize<AccessGrantResponse[]>(TestJson.Options)!;
        openGrants.Select(g => g.Account).ShouldBe(["ana", "bruno"], ignoreOrder: true);

        var detail = await AdminClient.SystemDetailAsync(system.Id);
        detail.IsActive.ShouldBeTrue();
        detail.OpenGrantCount.ShouldBe(2);
    }

    [Fact]
    public async Task Deactivation_is_refused_also_when_the_holder_is_being_offboarded()
    {
        var system = await AdminClient.CreateSystemAsync(NewSystem());
        var ana = await Data.ManualPersonAsync("Ana");
        await AdminClient.GrantAccessOkAsync(AccessTo(system.Id, ana, "ana"));
        await Data.ScalarAsync<int>(
            "INSERT INTO offboarding (person_id, status, opened_by, opened_at, checklist_generated_at) VALUES (@Id, 'open', N'admin@spin', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET()); SELECT 1",
            new { Id = ana });

        (await AdminClient.PostAsync($"/api/access-systems/{system.Id}/deactivate", null, TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await AdminClient.PersonAccessesAsync(ana)).ShouldHaveSingleItem().EndDate.ShouldBeNull();
    }

    [Fact]
    public async Task Without_open_accesses_the_system_is_deactivated_and_refuses_new_accesses()
    {
        var system = await AdminClient.CreateSystemAsync(NewSystem());
        var ana = await Data.ManualPersonAsync("Ana");
        var grant = await AdminClient.GrantAccessOkAsync(AccessTo(system.Id, ana));
        await AdminClient.PostJsonAsync($"/api/access-grants/{grant.Id}/revoke", new RevokeAccessRequest(null, null))
            .ShouldBeAsync<AccessGrantResponse>(HttpStatusCode.OK);

        var deactivated = await AdminClient.PostAsync($"/api/access-systems/{system.Id}/deactivate", null, TestContext.Current.CancellationToken)
            .ShouldBeAsync<AccessSystemDetail>(HttpStatusCode.OK);
        deactivated.IsActive.ShouldBeFalse();
        (await AdminClient.PostAsync($"/api/access-systems/{system.Id}/deactivate", null, TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        var refusal = await AdminClient.GrantAccessAsync(AccessTo(system.Id, ana)).ShouldConflictAsync();
        refusal.ShouldBe(AccessRules.InactiveSystem);

        var reactivated = await AdminClient.PostAsync($"/api/access-systems/{system.Id}/reactivate", null, TestContext.Current.CancellationToken)
            .ShouldBeAsync<AccessSystemDetail>(HttpStatusCode.OK);
        reactivated.IsActive.ShouldBeTrue();
        reactivated.OpenGrantCount.ShouldBe(0);
        (await AdminClient.PostAsync($"/api/access-systems/{system.Id}/reactivate", null, TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Viewer_reads_but_does_not_write()
    {
        var system = await AdminClient.CreateSystemAsync(NewSystem());

        (await ViewerClient.Get("/api/access-systems")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ViewerClient.Get($"/api/access-systems/{system.Id}")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ViewerClient.PostJsonAsync("/api/access-systems", NewSystem("VPN"))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ViewerClient.PutJsonAsync($"/api/access-systems/{system.Id}", NewSystem("X"))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ViewerClient.PostAsync($"/api/access-systems/{system.Id}/deactivate", null, TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var noRole = Api.CreateClient("ninguem@spin");
        (await noRole.Get("/api/access-systems")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
