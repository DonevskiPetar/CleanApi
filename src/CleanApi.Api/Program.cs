using CleanApi.Api;
using CleanApi.Application;
using CleanApi.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

// Each layer registers its own services (see DependencyInjection.cs in each project).
builder.Services
    .AddPresentation(builder.Configuration)
    .AddApplication()
    .AddInfrastructure(builder.Configuration);

var app = builder.Build();

// First, so everything after it (HTTPS redirection, rate limiting, logging) sees the real client IP and scheme.
// Does nothing unless ForwardedHeaders:Enabled is set.
app.UseForwardedHeaders();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();

// Per-environment switches live in appsettings.{Environment}.json.
if (app.Configuration.GetValue<bool>("OpenApi:Enabled"))
{
    app.MapOpenApi().AllowAnonymous(); // OpenAPI document at /openapi/v1.json
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "v1")); // UI at /swagger
}

if (app.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
{
    await app.Services.ApplyMigrationsAsync();
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.UseRequestTimeouts();

app.MapControllers();

// Liveness: the process is up (no dependencies checked, so a database outage doesn't get the instance restarted).
// Readiness: the database (and Redis, when configured) can be reached; send traffic only when this passes.
var liveness = new HealthCheckOptions { Predicate = _ => false };
var readiness = new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains(CleanApi.Infrastructure.DependencyInjection.ReadinessTag),
};

app.MapHealthChecks("/health/live", liveness).AllowAnonymous().DisableRateLimiting();
app.MapHealthChecks("/health/ready", readiness).AllowAnonymous().DisableRateLimiting();

await app.RunAsync();

// Exposed so integration tests can reference the Program class (test server factory).
public partial class Program;
