using System.Text.Json;

namespace Shop.Storefront;

// How the storefront talks to the other services.
interface IServices
{
    int Calls { get; }
    Task<(int? Status, JsonElement? Payload)> Stock(string path, object? body = null);
    Task<(int? Status, JsonElement? Payload)> Payments(string path, object? body = null);
}

sealed class Services(IHttpClientFactory clients) : IServices
{
    static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public int Calls { get; private set; }

    public Task<(int? Status, JsonElement? Payload)> Stock(string path, object? body = null) => Call("stock", path, body);

    public Task<(int? Status, JsonElement? Payload)> Payments(string path, object? body = null) => Call("payments", path, body);

    // Returns the status, or null when the other side could not be reached at all, which the caller
    // must treat as "I don't know what happened".
    async Task<(int? Status, JsonElement? Payload)> Call(string service, string path, object? body)
    {
        Calls++;
        try
        {
            var client = clients.CreateClient(service);
            using var response = body is null ? await client.GetAsync(path) : await client.PostAsJsonAsync(path, body, Json);
            var text = await response.Content.ReadAsStringAsync();
            return ((int)response.StatusCode, text.Length > 0 ? JsonDocument.Parse(text).RootElement : null);
        }
        catch (Exception unreachable) when (unreachable is HttpRequestException or TaskCanceledException)
        {
            return (null, null);
        }
    }
}
