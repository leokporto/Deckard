using System.Net;
using Deckard.Api.Contracts;
using Deckard.IntegrationTests.Infrastructure;
using Shouldly;

namespace Deckard.IntegrationTests.Preferences;

/// <summary>The user's own theme preference (feature 006, contracts/http-api.md) against the real schema.</summary>
public sealed class PreferenceEndpointsTests(SqlServerFixture database) : IntegrationTest(database)
{
    private const string Url = "/api/me/preferences";

    private sealed record PreferenceRow(Guid UserOid, string Theme, DateTime UpdatedAt, string UpdatedBy);

    private Task<IReadOnlyList<PreferenceRow>> RowsAsync() =>
        Data.QueryAsync<PreferenceRow>("SELECT user_oid, theme, updated_at, updated_by FROM user_preference ORDER BY updated_by");

    private static async Task<string?> ThemeOfAsync(HttpClient client)
    {
        var response = await client.Get(Url);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.ReadAsync<PreferenceResponse>())!.Theme;
    }

    [Fact]
    public async Task A_user_who_never_chose_has_no_theme()
    {
        (await ThemeOfAsync(ViewerClient)).ShouldBeNull();
    }

    [Fact]
    public async Task The_saved_theme_is_returned_and_read_back()
    {
        var response = await AdminClient.PutJsonAsync(Url, new { theme = "dark" });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.ReadAsync<PreferenceResponse>())!.Theme.ShouldBe("dark");
        (await ThemeOfAsync(AdminClient)).ShouldBe("dark");
    }

    [Fact]
    public async Task Saving_again_updates_the_same_row()
    {
        await AdminClient.PutJsonAsync(Url, new { theme = "dark" });
        var first = (await RowsAsync()).ShouldHaveSingleItem();
        Api.Time.UtcNow = Api.Time.UtcNow.AddMinutes(5);

        (await AdminClient.PutJsonAsync(Url, new { theme = "light" })).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await ThemeOfAsync(AdminClient)).ShouldBe("light");
        var row = (await RowsAsync()).ShouldHaveSingleItem();
        row.UserOid.ShouldBe(first.UserOid);
        row.Theme.ShouldBe("light");
        row.UpdatedAt.ShouldBe(Api.Time.UtcNow.UtcDateTime);
        row.UpdatedAt.ShouldBeGreaterThan(first.UpdatedAt);
        row.UpdatedBy.ShouldBe("admin@spin");
    }

    [Fact]
    public async Task Two_users_do_not_affect_each_other()
    {
        await AdminClient.PutJsonAsync(Url, new { theme = "dark" });
        await ViewerClient.PutJsonAsync(Url, new { theme = "light" });

        (await ThemeOfAsync(AdminClient)).ShouldBe("dark");
        (await ThemeOfAsync(ViewerClient)).ShouldBe("light");
        (await RowsAsync()).Count.ShouldBe(2);
    }

    [Fact]
    public async Task The_choice_follows_the_account_when_its_name_changes()
    {
        var oid = Guid.NewGuid();
        await Api.CreateClient("ana@spin", oid, "Viewer").PutJsonAsync(Url, new { theme = "dark" });

        (await ThemeOfAsync(Api.CreateClient("ana.silva@spin", oid, "Viewer"))).ShouldBe("dark");
        (await ThemeOfAsync(Api.CreateClient("ana@spin", Guid.NewGuid(), "Viewer"))).ShouldBeNull();
    }

    public static TheoryData<string> InvalidBodies => ["""{ "theme": "sepia" }""", "{ }", """{ "theme": null }"""];

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task An_invalid_theme_is_a_validation_problem(string body)
    {
        using var content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
        var response = await AdminClient.PutAsync(Url, content, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.ReadAsync<Microsoft.AspNetCore.Mvc.ValidationProblemDetails>();
        problem!.Errors.Keys.ShouldContain(key => key.Equals("theme", StringComparison.OrdinalIgnoreCase));
        problem.Errors.Values.SelectMany(m => m).ShouldContain("Tema inválido.");
        (await RowsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_user_without_a_role_cannot_read_or_save()
    {
        var noRole = Api.CreateClient("ninguem@spin");

        (await noRole.Get(Url)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await noRole.PutJsonAsync(Url, new { theme = "dark" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await RowsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task An_anonymous_caller_is_unauthorized()
    {
        (await Api.CreateClient(null).Get(Url)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_viewer_saves_their_own_preference()
    {
        (await ViewerClient.PutJsonAsync(Url, new { theme = "dark" })).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await RowsAsync()).ShouldHaveSingleItem().UpdatedBy.ShouldBe("leitor@spin");
    }
}
