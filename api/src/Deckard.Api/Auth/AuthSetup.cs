using Deckard.Infrastructure.Options;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Identity.Web;

namespace Deckard.Api.Auth;

public static class Policies
{
    public const string Admin = "Admin";
    public const string Reader = "Reader";
}

public static class AuthSetup
{
    /// <summary>
    /// Entra ID bearer tokens with app roles Admin and Viewer (research R8). Every API route requires an
    /// authenticated user unless it opts out (health check, SPA static files).
    /// </summary>
    public static IServiceCollection AddDeckardAuth(this IServiceCollection services, IConfiguration configuration)
    {
        // Read lazily: the options delegates run on first use, after all configuration sources are in place.
        EntraOptions Entra() => configuration.GetSection(EntraOptions.SectionName).Get<EntraOptions>() ?? new EntraOptions();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddMicrosoftIdentityWebApi(
                jwt =>
                {
                    var entra = Entra();
                    jwt.TokenValidationParameters.ValidAudiences = [entra.Audience, entra.ClientId];

                    // Keep the token's claim names (upn, oid, roles) instead of the long WS-* URIs, so
                    // CurrentUser and the role policies read the same names in v1 and v2 tokens.
                    jwt.MapInboundClaims = false;
                    jwt.TokenValidationParameters.NameClaimType = "name";
                    jwt.TokenValidationParameters.RoleClaimType = "roles";
                },
                identity =>
                {
                    var entra = Entra();
                    identity.Instance = "https://login.microsoftonline.com/";
                    identity.TenantId = entra.TenantId;
                    identity.ClientId = entra.ClientId;
                });

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(Policies.Admin, policy => policy.RequireRole("Admin"))
            .AddPolicy(Policies.Reader, policy => policy.RequireRole("Admin", "Viewer"));

        services.AddHttpContextAccessor();
        services.AddScoped<CurrentUser>();
        return services;
    }
}
