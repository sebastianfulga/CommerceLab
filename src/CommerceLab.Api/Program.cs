using System.Threading.RateLimiting;
using CommerceLab.Api;
using CommerceLab.Api.Authentication;
using CommerceLab.Api.Endpoints;
using CommerceLab.Infrastructure;
using CommerceLab.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Scalar.AspNetCore;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.AddCommerceLab();
builder.AddApiKeyAuthentication();

// Deny by default: an endpoint is public only when it says so.
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<MessagingExceptionHandler>();
builder.Services.AddValidation();
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<ApiKeySecurityTransformer>());
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 300, Window = TimeSpan.FromMinutes(1) }));
});

WebApplication app = builder.Build();

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    // A malformed request is the caller's mistake, not a server error.
    StatusCodeSelector = exception =>
        (exception as BadHttpRequestException)?.StatusCode ?? StatusCodes.Status500InternalServerError,
});
app.UseStatusCodePages();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.Use(async (context, next) =>
{
    context.Response.Headers.XContentTypeOptions = "nosniff";
    await next(context);
});
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference(options => options
        .WithTitle("CommerceLab API")
        .DisableAgent()
        .DisableMcp()
        .DisableTelemetry()
        .DisableDefaultFonts()
        .HideDeveloperTools()).AllowAnonymous();
    app.MapGet("/", () => Results.Redirect("/scalar")).AllowAnonymous().ExcludeFromDescription();
}

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();

RouteGroupBuilder api = app.MapGroup("/api");
api.MapCatalogEndpoints();
api.MapCartEndpoints();
api.MapPaymentEndpoints();
api.MapCustomerEndpoints();
api.MapQueueEndpoints();
api.MapFileEndpoints();
api.MapTelemetryEndpoints();
api.MapAdministrationEndpoints();

await app.InitializeDevelopmentDatabaseAsync();
await app.RunAsync();
