using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using PromptVault.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// Render injects PORT (default 10000). Bind explicitly to all interfaces.
var port = Environment.GetEnvironmentVariable("PORT") ?? "10000";
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

builder.Services.AddProblemDetails();
builder.Services.AddCors(options => options.AddPolicy("frontend", policy => policy
    .WithOrigins("https://lazerx17x.github.io", "https://promptvault-p2vv.onrender.com")
    .AllowAnyHeader()
    .AllowAnyMethod()));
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
app.UseCors("frontend");
app.UseRateLimiter();

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    service = "PromptVault.Api",
    timeUtc = DateTimeOffset.UtcNow
})).AllowAnonymous();

// Public writes go through a per-client rate-limited API. New submissions are always drafts.
app.MapPost("/api/community-submissions", async (
    HttpContext context,
    SupabaseCommunityService service,
    CancellationToken ct) =>
{
    if (context.Request.ContentLength is > 60000) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
    var body = await JsonSerializer.DeserializeAsync<JsonElement>(context.Request.Body, cancellationToken: ct);
    if (body.ValueKind != JsonValueKind.Object) return Results.BadRequest(new { error = "A JSON object is required." });
    var title = body.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString()?.Trim() : null;
    var content = body.TryGetProperty("content", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString()?.Trim() : null;
    var description = body.TryGetProperty("description", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString()?.Trim() ?? "" : "";
    var tags = body.TryGetProperty("tags", out var g) && g.ValueKind == JsonValueKind.String ? g.GetString()?.Trim() ?? "" : "";
    var payload = JsonSerializer.SerializeToElement(new { title, description, content, tags, published = false });
    var result = await service.CreateAsync("", payload, ct);
    return Results.Content(result.Body, "application/json", statusCode: (int)result.StatusCode);
}).AllowAnonymous().RequireRateLimiting("api");

app.MapPost("/api/community-reports", async (
    HttpContext context,
    SupabaseCommunityService service,
    CancellationToken ct) =>
{
    if (context.Request.ContentLength is > 2000) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
    var body = await JsonSerializer.DeserializeAsync<JsonElement>(context.Request.Body, cancellationToken: ct);
    if (body.ValueKind != JsonValueKind.Object ||
        !body.TryGetProperty("prompt_id", out var idValue) ||
        !Guid.TryParse(idValue.GetString(), out var promptId) ||
        !body.TryGetProperty("reason", out var reasonValue) ||
        reasonValue.ValueKind != JsonValueKind.String)
        return Results.BadRequest(new { error = "A valid prompt_id and reason are required." });
    var result = await service.CreateReportAsync(promptId, reasonValue.GetString() ?? "", ct);
    return Results.Content(result.Body, "application/json", statusCode: (int)result.StatusCode);
}).AllowAnonymous().RequireRateLimiting("api");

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
