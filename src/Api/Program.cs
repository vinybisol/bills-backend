using System.Diagnostics;
using System.Text.Json.Serialization;
using Microsoft.IdentityModel.Tokens;
using Application.DependencyInjection;
using Data.DependencyInjection;
using Domain.Abstractions.Filters;
using Api.Filters;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Data.Contexts;
using Domain.Infrastructures;
using Api.Endpoints;
using Api.Identity;
using Api.Cors;
using Api.Versioning;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.HttpOverrides;


var builder = WebApplication.CreateBuilder(args);

// Serialize enums as snake_case strings (e.g. IncomeKindEnum.OneOff → "one_off") in all endpoints.
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(
        new JsonStringEnumConverter(System.Text.Json.JsonNamingPolicy.SnakeCaseLower)));

// --- Errors: every error response is RFC 9457 ProblemDetails (application/problem+json) ---
// Applies to Results.Problem/ValidationProblem, the exception handler and status code pages.
builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
{
    var request = ctx.HttpContext.Request;
    // RFC 9457: "instance" is a URI reference identifying this occurrence → the request path.
    ctx.ProblemDetails.Instance ??= $"{request.PathBase}{request.Path}";
    ctx.ProblemDetails.Extensions["traceId"] = Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier;
});

// --- Configuration: IOptions (strongly-typed, validated on startup) ---
builder.Services
    .AddOptions<FirebaseAuthOptions>()
    .Bind(builder.Configuration.GetSection(FirebaseAuthOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services
    .AddOptions<SharedPagesOptions>()
    .Bind(builder.Configuration.GetSection(SharedPagesOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services
    .AddOptions<ConnectionStringsOptions>()
    .Bind(builder.Configuration.GetSection(ConnectionStringsOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services
    .AddOptions<FrontendCorsOptions>()
    .Bind(builder.Configuration.GetSection(FrontendCorsOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

// --- Identity services ---
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ICurrentOwner, CurrentOwner>();

// --- Authentication: validate Firebase-issued JWTs ---
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

// Bind the JWT validation parameters to the configured Firebase project. Kept as a
// separate configuration step so tests can post-configure the handler with a local
// signing key without touching production wiring.
builder.Services
    .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<Microsoft.Extensions.Options.IOptions<FirebaseAuthOptions>>((jwt, firebase) =>
    {
        var firebaseOptions = firebase.Value;
        jwt.Authority = firebaseOptions.Issuer;
        jwt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = firebaseOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = firebaseOptions.ProjectId,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddOpenApi();
builder.Services.AddHealthRateLimiting();

RegisterApplications.Register(builder.Services);
RegisterData.Register(builder.Services);

// --- CORS: only the configured origins (Cors:AllowedOrigins), no wildcard in any environment.
// No AllowCredentials: the frontend authenticates with a bearer token, not cookies.
builder.Services.AddCors();
builder.Services
    .AddOptions<CorsOptions>()
    .Configure<Microsoft.Extensions.Options.IOptions<FrontendCorsOptions>>((cors, frontend) =>
        cors.AddPolicy(FrontendCorsOptions.PolicyName, policy => policy
            .WithOrigins(frontend.Value.AllowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()));

// --- HTTPS: Azure App Service terminates TLS at its front end and forwards plain HTTP with
// X-Forwarded-Proto. Only the scheme is trusted (not the client IP or host), so any proxy is
// accepted. No HTTPS redirection in the API: "HTTPS Only" on the App Service handles it.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// Short max-age while HSTS is validated in the deployed environments (#70); raise it afterwards.
builder.Services.AddHsts(options =>
{
    options.MaxAge = TimeSpan.FromMinutes(5);
    options.IncludeSubDomains = true;
    options.Preload = false;
});

var app = builder.Build();

app.Logger.LogInformation("Starting Bills API {Version}", AppVersion.Current);

app.UseForwardedHeaders();

// Unhandled exceptions → 500 ProblemDetails (no stack trace). In Development the default
// developer exception page stays in place to aid debugging.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
    // Sent only on HTTPS requests to non-loopback hosts.
    app.UseHsts();
}

// Empty-body 4xx/5xx (401 challenge, route 404, 405, 415, 400 from binding) → ProblemDetails.
// Must run before authentication so the JwtBearer challenge also gets a body.
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.Services.CreateScope()
        .ServiceProvider.GetRequiredService<IMigrationService>()
        .RunMigration();
}

// Before authentication: preflights must not be challenged, and 401/403/429 responses must
// carry the CORS headers so the browser exposes them to the frontend.
app.UseCors(FrontendCorsOptions.PolicyName);
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// All endpoints are versioned under /api/v1. See docs/decisoes.md for the versioning decision.
var v1 = app.MapGroup("/api/v1").RequireAuthorization();

v1.MapUserEndpoints()
    .MapCategoryEndpoints()
    .MapHealthEndpoints()
    .MapPersonEndpoints()
    .MapIncomeEndpoints()
    .MapBillEndpoints()
    .MapProjectionEndpoints()
    .MapEntryEndpoints()
    .MapDashboardEndpoints()
    .MapReceivablesEndpoints()
    .MapSharedBillsEndpoint()
    .MapAccessLinkEndpoints();

await app.RunAsync();

[ExcludeFromDescription]
public partial class Program;
