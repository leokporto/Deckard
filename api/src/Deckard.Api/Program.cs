using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Deckard.Api.Auth;
using Deckard.Api.Endpoints;
using Deckard.Api.Errors;
using Deckard.Core.Time;
using Deckard.Infrastructure;
using Deckard.Infrastructure.Data;
using Deckard.Infrastructure.Options;
using FluentValidation;
using Microsoft.Extensions.Options;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSerilog(logger => logger
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console(new RenderedCompactJsonFormatter()));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<BusinessCalendar>();
builder.Services.AddInfrastructure();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

ValidatorOptions.Global.LanguageManager.Culture = new CultureInfo("pt-BR");
builder.Services.AddValidatorsFromAssemblyContaining<Program>();

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower)));

builder.Services.AddDeckardAuth(builder.Configuration);
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler();
app.UseSerilogRequestLogging();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

// HTTPS ends at the Cloudflare Tunnel; no UseHttpsRedirection. Static files are served before
// authorization, so the SPA loads before login (constitution X).
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthEndpoints();
app.MapMeEndpoints();
app.MapPersonEndpoints();
app.MapAssetEndpoints();
app.MapLicenseEndpoints();
app.MapAccessEndpoints();
app.MapOffboardingEndpoints();
app.MapSyncEndpoints();
app.MapAlertEndpoints();
app.MapRoutineEndpoints();

app.MapFallbackToFile("index.html").AllowAnonymous();

var database = app.Services.GetRequiredService<IOptions<DatabaseOptions>>().Value;
await DatabaseStartup.WaitForDatabaseAsync(
    database.ConnectionString,
    message => app.Logger.LogWarning("{Message}", message),
    app.Lifetime.ApplicationStopping);

app.Run();

public partial class Program;
