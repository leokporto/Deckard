using Deckard.Core.Sync;
using Deckard.Infrastructure.Graph;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Deckard.IntegrationTests.Infrastructure;

public sealed class DeckardApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    // 2026-03-15 12:00 UTC = 09:00 in São Paulo.
    public FixedTimeProvider Time { get; } = new(new DateTimeOffset(2026, 3, 15, 12, 0, 0, TimeSpan.Zero));

    /// <summary>Configure per test, e.g. <c>Api.Directory.ListMemberUsersAsync(token).ReturnsForAnyArgs(users)</c>.</summary>
    public IEntraDirectoryReader Directory { get; } = CreateDirectory();

    // No Microsoft 365 plans unless a test configures them (feature 003).
    private static IEntraDirectoryReader CreateDirectory()
    {
        var directory = Substitute.For<IEntraDirectoryReader>();
        directory.ListSubscribedSkusAsync(CancellationToken.None).ReturnsForAnyArgs(Array.Empty<EntraSku>());
        return directory;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Deckard:Database:ConnectionString", connectionString);
        builder.UseSetting("Deckard:Entra:TenantId", "00000000-0000-0000-0000-000000000001");
        builder.UseSetting("Deckard:Entra:ClientId", "00000000-0000-0000-0000-000000000002");
        builder.UseSetting("Deckard:Entra:ClientSecret", "test-secret");
        builder.UseSetting("Deckard:Entra:Audience", "api://deckard-test");
        builder.UseSetting("Deckard:Routine:SchedulerEnabled", "false");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);

            services.RemoveAll<IEntraDirectoryReader>();
            services.AddSingleton(Directory);

            services.AddAuthentication(TestAuthHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
            services.PostConfigure<AuthenticationOptions>(options =>
            {
                options.DefaultScheme = TestAuthHandler.SchemeName;
                options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
                options.DefaultForbidScheme = TestAuthHandler.SchemeName;
            });
        });
    }

    public HttpClient CreateClient(string? user, params string[] roles)
    {
        var client = CreateClient();
        if (user is not null)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, user);
            client.DefaultRequestHeaders.Add(TestAuthHandler.RolesHeader, string.Join(',', roles));
        }

        return client;
    }

    /// <summary>A user with an explicit Entra object id, e.g. the same account under a new name.</summary>
    public HttpClient CreateClient(string user, Guid oid, params string[] roles)
    {
        var client = CreateClient(user, roles);
        client.DefaultRequestHeaders.Add(TestAuthHandler.OidHeader, oid.ToString());
        return client;
    }
}
