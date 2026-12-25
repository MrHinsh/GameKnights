using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace GameKnights.Tests.Api;

/// <summary>
/// Names the endpoint (method and route pattern, exactly as mapped) a test exercises over HTTP. The coverage ratchet
/// (EndpointCoverageTests) reads these to list the mapped endpoints no test covers yet.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class CoversAttribute(string method, string route) : Attribute
{
    public string Method { get; } = method;
    public string Route { get; } = route;
    public string Key => $"{Method} {Route}";
}

/// <summary>Calls the API as the browser screens and MCP do (JSON, web defaults) and reads the answer.</summary>
public static class Api
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static Task<HttpResponseMessage> Get(this HttpClient c, string path) => c.GetAsync(new Uri(path, UriKind.Relative), Ct);

    public static Task<HttpResponseMessage> Post(this HttpClient c, string path, object? body = null) =>
        c.PostAsync(new Uri(path, UriKind.Relative), body is null ? null : JsonContent.Create(body, body.GetType(), options: Json), Ct);

    public static Task<HttpResponseMessage> Put(this HttpClient c, string path, object? body = null) =>
        c.PutAsync(new Uri(path, UriKind.Relative), JsonContent.Create(body ?? new { }, body?.GetType() ?? typeof(object), options: Json), Ct);

    public static Task<HttpResponseMessage> Delete(this HttpClient c, string path) => c.DeleteAsync(new Uri(path, UriKind.Relative), Ct);

    /// <summary>200 and the body as <typeparamref name="T"/> (the contract's shape).</summary>
    public static async Task<T> Ok<T>(this Task<HttpResponseMessage> call)
    {
        using var response = await call;
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected 200, got {(int)response.StatusCode}: {text}");
        return JsonSerializer.Deserialize<T>(text, Json)!;
    }

    /// <summary>204 with no body (the contract's write-only operations).</summary>
    public static async Task NoContent(this Task<HttpResponseMessage> call)
    {
        using var response = await call;
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == HttpStatusCode.NoContent, $"Expected 204, got {(int)response.StatusCode}: {text}");
        Assert.Equal("", text);
    }

    /// <summary>200 and the body as JSON.</summary>
    public static Task<JsonElement> Ok(this Task<HttpResponseMessage> call) => call.Ok<JsonElement>();

    /// <summary>A refusal: the status and the problem's refusal code (RFC 9457 extension "code").</summary>
    public static async Task Refused(this Task<HttpResponseMessage> call, HttpStatusCode status, string? code = null)
    {
        using var response = await call;
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == status, $"Expected {(int)status} {code}, got {(int)response.StatusCode}: {text}");
        if (code is not null)
        {
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            using var doc = JsonDocument.Parse(text);
            Assert.True(doc.RootElement.TryGetProperty("code", out var c), $"No refusal code in {text}");
            Assert.Equal(code, c.GetString());
        }
    }

    /// <summary>
    /// Not allowed: 403 with the refusal code when there is one; with nobody signed in, 401 or the contract's
    /// 400 <c>sign-in-required</c> (contracts/http-api.md, Night control and Settings).
    /// </summary>
    public static async Task Forbidden(this Task<HttpResponseMessage> call, string? code = null)
    {
        using var response = await call;
        var text = await response.Content.ReadAsStringAsync(Ct);
        if (response.StatusCode == HttpStatusCode.BadRequest && text.Contains("\"sign-in-required\"", StringComparison.Ordinal))
        {
            return;
        }

        Assert.True(response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized,
            $"Expected 401/403, got {(int)response.StatusCode}: {text}");
        if (code is not null && text.Length > 0)
        {
            using var doc = JsonDocument.Parse(text);
            Assert.Equal(code, doc.RootElement.GetProperty("code").GetString());
        }
    }

    public static async Task<HttpStatusCode> Status(this Task<HttpResponseMessage> call)
    {
        using var response = await call;
        return response.StatusCode;
    }
}
