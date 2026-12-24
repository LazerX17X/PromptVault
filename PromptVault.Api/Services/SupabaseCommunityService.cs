using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
namespace PromptVault.Api.Services;
public sealed class SupabaseCommunityService(IHttpClientFactory factory, IConfiguration configuration)
{
    private readonly string _url = (configuration["Supabase:Url"] ?? "").TrimEnd('/');
    private readonly string _key = configuration["Supabase:PublishableKey"] ?? "";
    private HttpRequestMessage Request(HttpMethod method, string path, string authorization)
    {
        if (string.IsNullOrWhiteSpace(_url) || string.IsNullOrWhiteSpace(_key)) throw new InvalidOperationException("Supabase configuration is missing.");
        var request = new HttpRequestMessage(method, $"{_url}/rest/v1/{path}");
        request.Headers.TryAddWithoutValidation("apikey", _key);
        request.Headers.Authorization = string.IsNullOrWhiteSpace(authorization) ? new AuthenticationHeaderValue("Bearer", _key) : AuthenticationHeaderValue.Parse(authorization);
        request.Headers.TryAddWithoutValidation("Prefer", "return=representation");
        return request;
    }
    private async Task<(HttpStatusCode StatusCode, string Body)> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        using (request)
        using (var response = await factory.CreateClient("supabase").SendAsync(request, ct))
            return (response.StatusCode, await response.Content.ReadAsStringAsync(ct));
    }
    public async Task<string> ListAsync(string authorization, CancellationToken ct)
    {
        using var request = Request(HttpMethod.Get, "prompts?select=id,title,description,content,tags,published,created_at,updated_at&order=updated_at.desc", authorization);
        var (_, body) = await SendAsync(request, ct);
        return string.IsNullOrWhiteSpace(body) ? "[]" : body;
    }
    public Task<(HttpStatusCode StatusCode, string Body)> CreateAsync(string authorization, JsonElement payload, CancellationToken ct)
    {
        Validate(payload);
        var request = Request(HttpMethod.Post, "prompts", authorization);
        request.Content = new StringContent(payload.GetRawText(), Encoding.UTF8, "application/json");
        return SendAsync(request, ct);
    }
    public Task<(HttpStatusCode StatusCode, string Body)> CreateReportAsync(Guid promptId, string reason, CancellationToken ct)
    {
        if (promptId == Guid.Empty) throw new BadHttpRequestException("A valid prompt id is required.");
        reason = reason?.Trim() ?? "";
        if (reason.Length is < 1 or > 300) throw new BadHttpRequestException("Report reason must contain 1–300 characters.");
        var payload = JsonSerializer.Serialize(new { prompt_id = promptId, reason });
        var request = Request(HttpMethod.Post, "prompt_reports", "");
        request.Content = new StringContent(payload, Encoding.UTF8, "application/json");
        return SendAsync(request, ct);
    }
    public Task<(HttpStatusCode StatusCode, string Body)> UpdateAsync(Guid id, string authorization, JsonElement payload, CancellationToken ct)
    {
        Validate(payload);
        var request = Request(HttpMethod.Patch, $"prompts?id=eq.{id:D}", authorization);
        request.Content = new StringContent(payload.GetRawText(), Encoding.UTF8, "application/json");
        return SendAsync(request, ct);
    }
    public Task<(HttpStatusCode StatusCode, string Body)> DeleteAsync(Guid id, string authorization, CancellationToken ct)
        => SendAsync(Request(HttpMethod.Delete, $"prompts?id=eq.{id:D}", authorization), ct);
    private static void Validate(JsonElement p)
    {
        if (p.ValueKind != JsonValueKind.Object) throw new BadHttpRequestException("A JSON object is required.");
        var title = p.TryGetProperty("title", out var t) ? t.GetString() : null;
        var content = p.TryGetProperty("content", out var c) ? c.GetString() : null;
        var description = p.TryGetProperty("description", out var d) ? d.GetString() : "";
        var tags = p.TryGetProperty("tags", out var g) ? g.GetString() : "";
        if (string.IsNullOrWhiteSpace(title) || title.Length > 200) throw new BadHttpRequestException("Title must contain 1–200 characters.");
        if (string.IsNullOrWhiteSpace(content) || content.Length > 50000) throw new BadHttpRequestException("Prompt content must contain 1–50000 characters.");
        if ((description?.Length ?? 0) > 500 || (tags?.Length ?? 0) > 500) throw new BadHttpRequestException("Description or tags are too long.");
    }
}