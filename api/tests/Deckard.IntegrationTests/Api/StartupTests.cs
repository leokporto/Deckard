using Deckard.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Deckard.IntegrationTests.Api;

public sealed class StartupTests(SqlServerFixture database) : IntegrationTest(database)
{
    [Fact]
    public void Missing_required_secret_prevents_startup()
    {
        using var factory = Api.WithWebHostBuilder(builder => builder.UseSetting("Deckard:Entra:ClientSecret", ""));

        var error = Should.Throw<OptionsValidationException>(() => factory.CreateClient());
        error.Message.ShouldContain("ClientSecret");
    }
}
