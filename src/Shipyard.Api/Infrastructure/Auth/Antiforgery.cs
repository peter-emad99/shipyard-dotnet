using Microsoft.AspNetCore.Antiforgery;

namespace Shipyard.Api.Infrastructure.Auth;

/// <summary>
/// CSRF protection for the cookie-authenticated SPA (Laravel: VerifyCsrfToken + the XSRF-TOKEN cookie).
/// Every response carries a readable XSRF-TOKEN cookie; Angular's HttpClient echoes it in X-XSRF-TOKEN on
/// unsafe requests, and this middleware validates it. Bearer-token requests skip the check (no ambient cookie).
/// </summary>
public sealed class AntiforgeryMiddleware(RequestDelegate next, IAntiforgery antiforgery)
{
    public const string CookieName = "XSRF-TOKEN";
    public const string HeaderName = "X-XSRF-TOKEN";

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path;
        var isApi = path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase);
        var unsafeMethod = !HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method) && !HttpMethods.IsOptions(context.Request.Method);
        var usesBearer = context.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase);
        var isExternalCallback = path.StartsWithSegments("/api/webhooks", StringComparison.OrdinalIgnoreCase);

        if (isApi && unsafeMethod && !usesBearer && !isExternalCallback && !await antiforgery.IsRequestValidAsync(context))
        {
            // 419 like Laravel's "page expired"; the SPA refreshes its token and retries once.
            context.Response.StatusCode = 419;
            await context.Response.WriteAsJsonAsync(new { title = "CSRF token mismatch.", status = 419 });
            return;
        }

        if (isApi && !usesBearer)
        {
            // Issue when the response starts, so a request that signs in or out gets a token for its new identity
            // (the login handler swaps HttpContext.User after SignInAsync).
            context.Response.OnStarting(() =>
            {
                IssueToken(context);
                return Task.CompletedTask;
            });
        }

        await next(context);
    }

    /// <summary>Writes a fresh token cookie for the current user (call again after sign-in/out).</summary>
    public void IssueToken(HttpContext context)
    {
        var tokens = antiforgery.GetAndStoreTokens(context);
        context.Response.Cookies.Append(CookieName, tokens.RequestToken!, new CookieOptions
        {
            HttpOnly = false,
            SameSite = SameSiteMode.Lax,
            Secure = context.Request.IsHttps,
            Path = "/",
        });
    }
}
