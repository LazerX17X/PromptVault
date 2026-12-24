using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using PromptVault.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// Render injects PORT (default 10000). Bind explicitly to all interfaces.
var port = Environment.GetEnvironmentVariable("PORT") ?? "10000";
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

builder.Services.AddProblemDetails();
builder.Services.AddHttpClient("supabase", client =>
{
    client.Timeout = TimeSpan.FromSeconds(20);
});
builder.Services.AddScoped<SupabaseCommunityService>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Partition by client IP so one visitor cannot consume the whole site's quota.
    options.AddPolicy("api", httpContext =>
    {
        var key = httpContext.Connection.RemoteIpAddress?.MapToIPv4().ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 30,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRateLimiter();

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    service = "PromptVault.Api",
    timeUtc = DateTimeOffset.UtcNow
})).AllowAnonymous();

var community = app.MapGroup("/api/community-prompts")
    .RequireRateLimiting("api")
    .AddEndpointFilter(async (context, next) =>
    {
        var authorization = context.HttpContext.Request.Headers.Authorization.ToString();
        if (!authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return Results.Unauthorized();
        return await next(context);
    });

community.MapGet("/", async (
    HttpContext context,
    SupabaseCommunityService service,
    CancellationToken ct) =>
{
    var result = await service.ListAsync(
        context.Request.Headers.Authorization.ToString(), ct);
    return Results.Content(result, "application/json");
});

community.MapPost("/", async (
    HttpContext context,
    SupabaseCommunityService service,
    CancellationToken ct) =>
{
    var body = await JsonSerializer.DeserializeAsync<JsonElement>(
        context.Request.Body, cancellationToken: ct);
    var result = await service.CreateAsync(
        context.Request.Headers.Authorization.ToString(), body, ct);
    return Results.Content(result.Body, "application/json",
        statusCode: (int)result.StatusCode);
});

community.MapPut("/{id:guid}", async (
    Guid id,
    HttpContext context,
    SupabaseCommunityService service,
    CancellationToken ct) =>
{
    var body = await JsonSerializer.DeserializeAsync<JsonElement>(
        context.Request.Body, cancellationToken: ct);
    var result = await service.UpdateAsync(
        id, context.Request.Headers.Authorization.ToString(), body, ct);
    return Results.Content(result.Body, "application/json",
        statusCode: (int)result.StatusCode);
});

community.MapDelete("/{id:guid}", async (
    Guid id,
    HttpContext context,
    SupabaseCommunityService service,
    CancellationToken ct) =>
{
    var result = await service.DeleteAsync(
        id, context.Request.Headers.Authorization.ToString(), ct);
    return Results.Content(result.Body, "application/json",
        statusCode: (int)result.StatusCode);
});

app.MapFallbackToFile("index.html");
app.Run();
