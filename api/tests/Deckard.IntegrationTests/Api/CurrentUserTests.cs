using System.Security.Claims;
using Deckard.Api.Auth;
using Microsoft.AspNetCore.Http;
using Shouldly;

namespace Deckard.IntegrationTests.Api;

/// <summary>
/// Claim names as they arrive from Entra ID with inbound claim mapping off (AuthSetup).
/// </summary>
public class CurrentUserTests
{
    private static CurrentUser For(params Claim[] claims)
    {
        var identity = new ClaimsIdentity(claims, "Bearer", "name", "roles");
        var context = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
        return new CurrentUser(new HttpContextAccessor { HttpContext = context });
    }

    [Fact]
    public void V2_token_uses_preferred_username() =>
        For(new Claim("preferred_username", "ana@spin.com"), new Claim("upn", "outro@spin.com")).Username.ShouldBe("ana@spin.com");

    [Fact]
    public void V1_token_uses_upn()
    {
        var user = For(new Claim("upn", "ana@spin.com"), new Claim("name", "Ana Silva"), new Claim("roles", "Admin"));

        user.Username.ShouldBe("ana@spin.com");
        user.Name.ShouldBe("Ana Silva");
        user.Roles.ShouldBe(["Admin"]);
    }

    [Fact]
    public void Falls_back_to_unique_name_then_oid()
    {
        For(new Claim("unique_name", "ana@spin.com")).Username.ShouldBe("ana@spin.com");
        For(new Claim("oid", "6f1c0a2e-0000-0000-0000-000000000000")).Username.ShouldBe("6f1c0a2e-0000-0000-0000-000000000000");
    }
}
