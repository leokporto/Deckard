using System.Net;
using System.Net.Http.Json;
using Deckard.Api.Contracts;
using Deckard.IntegrationTests.Infrastructure;
using Shouldly;

namespace Deckard.IntegrationTests.Api;

public sealed class SystemEndpointsTests(SqlServerFixture database) : IntegrationTest(database)
{
    [Fact]
    public async Task Health_is_anonymous()
    {
        var response = await Api.CreateClient(user: null).GetAsync("/api/health", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<HealthResponse>(TestContext.Current.CancellationToken))!.Status.ShouldBe("ok");
    }

    [Fact]
    public async Task Me_requires_authentication()
    {
        var response = await Api.CreateClient(user: null).GetAsync("/api/me", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Me_without_role_returns_empty_roles()
    {
        var me = await Api.CreateClient("semacesso@spin").GetFromJsonAsync<MeResponse>("/api/me", TestContext.Current.CancellationToken);

        me!.Username.ShouldBe("semacesso@spin");
        me.Roles.ShouldBeEmpty();
    }

    [Fact]
    public async Task Me_returns_viewer_role()
    {
        var me = await Api.CreateClient("leitor@spin", "Viewer").GetFromJsonAsync<MeResponse>("/api/me", TestContext.Current.CancellationToken);

        me!.Roles.ShouldBe(["Viewer"]);
    }
}
