using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Shipyard.Api.Domain;
using Shipyard.Api.Infrastructure;

namespace Shipyard.Api.Tests.Infrastructure;

/// <summary>
/// A browser-like client: keeps cookies, and sends the XSRF-TOKEN cookie back as the X-XSRF-TOKEN header on
/// unsafe requests, the way Angular's HttpClient does (Laravel: $this->actingAs($user)->post(...)).
/// </summary>
public sealed class ApiClient
{
    private static readonly Uri BaseAddress = new("http://localhost");
    private readonly CookieContainer _cookies = new();

    public ApiClient(ShipyardApp app)
    {
        Http = app.CreateDefaultClient(BaseAddress, new CookieXsrfHandler(_cookies));
    }

    public HttpClient Http { get; }

    public static JsonSerializerOptions Json => ServiceRegistration.JsonOptions;

    public Task<HttpResponseMessage> GetAsync(string url) => Http.GetAsync(url);

    public Task<HttpResponseMessage> PostAsync(string url, object? body = null) => Http.PostAsJsonAsync(url, body ?? new { }, Json);

    public Task<HttpResponseMessage> PutAsync(string url, object body) => Http.PutAsJsonAsync(url, body, Json);

    public Task<HttpResponseMessage> PatchAsync(string url, object body) => Http.PatchAsJsonAsync(url, body, Json);

    public Task<HttpResponseMessage> DeleteAsync(string url, object? body = null) =>
        Http.SendAsync(new HttpRequestMessage(HttpMethod.Delete, url)
        {
            Content = body is null ? null : JsonContent.Create(body, options: Json),
        });

    public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request) => Http.SendAsync(request);

    public async Task<JsonNode> GetJsonAsync(string url)
    {
        var response = await GetAsync(url);
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return await response.JsonAsync();
    }

    public ApiClient WithBearer(string token)
    {
        Http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return this;
    }

    /// <summary>Signs in through the real login endpoint (every test user's password is "password").</summary>
    public async Task<ApiClient> ActingAsAsync(User user)
    {
        var response = await PostAsync("/api/auth/login", new { email = user.Email, password = Factories.Password, remember = false });
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return this;
    }

    private sealed class CookieXsrfHandler(CookieContainer cookies) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri!.IsAbsoluteUri ? request.RequestUri : new Uri(BaseAddress, request.RequestUri);
            var unsafeMethod = request.Method != HttpMethod.Get && request.Method != HttpMethod.Head;

            if (unsafeMethod && request.Headers.Authorization is null && XsrfToken(uri) is null)
            {
                // Like the SPA: the first GET hands out the XSRF-TOKEN cookie.
                using var prime = new HttpRequestMessage(HttpMethod.Get, new Uri(BaseAddress, "/api/session"));
                await SendWithCookiesAsync(prime, uri, cancellationToken);
            }

            if (unsafeMethod && XsrfToken(uri) is { } token && !request.Headers.Contains("X-XSRF-TOKEN"))
            {
                request.Headers.Add("X-XSRF-TOKEN", token);
            }

            return await SendWithCookiesAsync(request, uri, cancellationToken);
        }

        private string? XsrfToken(Uri uri) => cookies.GetCookies(uri)["XSRF-TOKEN"]?.Value is { } v ? Uri.UnescapeDataString(v) : null;

        private async Task<HttpResponseMessage> SendWithCookiesAsync(HttpRequestMessage request, Uri uri, CancellationToken ct)
        {
            var header = cookies.GetCookieHeader(uri);
            if (!string.IsNullOrEmpty(header))
            {
                request.Headers.Remove("Cookie");
                request.Headers.Add("Cookie", header);
            }

            var response = await base.SendAsync(request, ct);
            if (response.Headers.TryGetValues("Set-Cookie", out var setCookies))
            {
                foreach (var setCookie in setCookies)
                {
                    cookies.SetCookies(uri, setCookie);
                }
            }

            return response;
        }
    }
}

public static class HttpResponseAssertions
{
    public static async Task AssertStatusAsync(this HttpResponseMessage response, HttpStatusCode expected)
    {
        if (response.StatusCode != expected)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new ShouldAssertException($"Expected {(int)expected} {expected} but got {(int)response.StatusCode} {response.StatusCode}: {body}");
        }
    }

    public static async Task AssertStatusAsync(this HttpResponseMessage response, int expected) =>
        await response.AssertStatusAsync((HttpStatusCode)expected);

    public static async Task<JsonNode> JsonAsync(this HttpResponseMessage response) =>
        JsonNode.Parse(await response.Content.ReadAsStringAsync()) ?? throw new ShouldAssertException("Empty JSON body");

    public static async Task<T> JsonAsync<T>(this HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<T>(ApiClient.Json) ?? throw new ShouldAssertException("Empty JSON body");

    /// <summary>422 with an error for each of the given fields (Laravel: assertInvalid / assertSessionHasErrors).</summary>
    public static async Task AssertInvalidAsync(this HttpResponseMessage response, params string[] fields)
    {
        await response.AssertStatusAsync(HttpStatusCode.UnprocessableEntity);
        var errors = (await response.JsonAsync())["errors"]!.AsObject();
        foreach (var field in fields)
        {
            errors.ContainsKey(field).ShouldBeTrue($"Expected a validation error for '{field}', got: {errors.ToJsonString()}");
        }
    }
}
