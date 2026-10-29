using System.Net;
using Deckard.Api.Contracts;
using Deckard.Core.People;
using Deckard.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Shouldly;

namespace Deckard.IntegrationTests.People;

public sealed class PersonEndpointsTests(SqlServerFixture database) : IntegrationTest(database)
{
    private static CreatePersonRequest NewContractor(string name = "João Terceiro", string? email = "joao@fornecedor.com") =>
        new(name, email, "Técnico", "Campo", "1199999", null);

    [Fact]
    public async Task List_includes_open_asset_count()
    {
        var maria = await Data.EntraPersonAsync("Maria");
        var asset = await Data.AssetAsync("NB-001", status: "in_use");
        await Data.OpenAssignmentAsync(asset, maria, new DateOnly(2026, 1, 10));
        await Data.ManualPersonAsync("João");

        var people = await (await ViewerClient.Get("/api/persons")).ReadAsync<PersonListItem[]>();

        people!.Length.ShouldBe(2);
        people.Single(p => p.DisplayName == "Maria").OpenAssetCount.ShouldBe(1);
        people.Single(p => p.DisplayName == "João").OpenAssetCount.ShouldBe(0);
    }

    [Fact]
    public async Task Detail_of_unknown_person_is_404()
    {
        var response = await ViewerClient.Get("/api/persons/999999");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Admin_creates_active_manual_person()
    {
        var response = await AdminClient.PostJsonAsync("/api/persons", NewContractor());

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var person = await response.ReadAsync<PersonDetail>();
        person!.Source.ShouldBe(PersonSource.Manual);
        person.IsActive.ShouldBeTrue();
        person.AccountEnabled.ShouldBeNull();
    }

    [Fact]
    public async Task Duplicate_email_ignoring_case_and_spaces_is_a_conflict()
    {
        await Data.EntraPersonAsync("Maria", "maria@spin.com");

        var response = await AdminClient.PostJsonAsync("/api/persons", NewContractor(email: " MARIA@spin.com "));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.ReadAsync<ProblemDetails>())!.Detail.ShouldBe("Já existe uma pessoa com este e-mail.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Empty_name_is_a_validation_problem(string name)
    {
        var response = await AdminClient.PostJsonAsync("/api/persons", NewContractor(name));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadAsync<HttpValidationProblemDetails>())!.Errors.ShouldContainKey("DisplayName");
    }

    [Fact]
    public async Task Name_longer_than_200_is_a_validation_problem()
    {
        var response = await AdminClient.PostJsonAsync("/api/persons", NewContractor(new string('a', 201)));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Entra_person_refuses_mirrored_change_and_accepts_notes()
    {
        var id = await Data.EntraPersonAsync("Maria", "maria@spin.com");

        var rename = await AdminClient.PutJsonAsync($"/api/persons/{id}",
            new UpdatePersonRequest("Maria Renomeada", "maria@spin.com", "Analista", "TI", null, null));
        rename.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await rename.ReadAsync<ProblemDetails>())!.Detail.ShouldBe(PersonEditRules.EntraFieldsReadOnly);

        var notes = await AdminClient.PutJsonAsync($"/api/persons/{id}",
            new UpdatePersonRequest("Maria", "maria@spin.com", "Analista", "TI", null, "Trabalha remoto"));
        notes.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await notes.ReadAsync<PersonDetail>())!.Notes.ShouldBe("Trabalha remoto");
    }

    [Fact]
    public async Task Manual_person_can_be_deactivated_and_reactivated()
    {
        var id = await Data.ManualPersonAsync("João");

        var deactivate = await AdminClient.PostJsonAsync($"/api/persons/{id}/deactivate", new { });
        deactivate.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await deactivate.ReadAsync<PersonDetail>())!.IsActive.ShouldBeFalse();

        var reactivate = await AdminClient.PostJsonAsync($"/api/persons/{id}/reactivate", new { });
        reactivate.StatusCode.ShouldBe(HttpStatusCode.OK, await reactivate.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        (await reactivate.ReadAsync<PersonDetail>())!.IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task Entra_person_cannot_be_deactivated()
    {
        var id = await Data.EntraPersonAsync("Maria");

        var response = await AdminClient.PostJsonAsync($"/api/persons/{id}/deactivate", new { });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Viewer_cannot_create()
    {
        var response = await ViewerClient.PostJsonAsync("/api/persons", NewContractor());

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Account_without_role_cannot_list()
    {
        var response = await Api.CreateClient("semacesso@spin").Get("/api/persons");

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
