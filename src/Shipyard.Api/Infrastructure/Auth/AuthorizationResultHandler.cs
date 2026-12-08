using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Mvc;

namespace Shipyard.Api.Infrastructure.Auth;

/// <summary>
/// Shapes policy failures from route-level <c>RequireAuthorization</c>: 404 for things non-admins shouldn't know exist,
/// 403 with a <c>code</c> for unverified emails (so the SPA can send the user to /verify-email).
/// </summary>
public sealed class AuthorizationResultHandler(IProblemDetailsService problems) : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Forbidden && authorizeResult.AuthorizationFailure is { } failure)
        {
            if (failure.FailureReasons.Any(r => r is NotFoundReason))
            {
                await WriteAsync(context, StatusCodes.Status404NotFound, "Not Found", "Not found.", null);
                return;
            }

            if (failure.FailedRequirements.OfType<VerifiedEmailRequirement>().Any())
            {
                await WriteAsync(context, StatusCodes.Status403Forbidden, "Forbidden", "Your email address is not verified.", "email_unverified");
                return;
            }
        }

        await _default.HandleAsync(next, context, policy, authorizeResult);
    }

    private async Task WriteAsync(HttpContext context, int status, string title, string detail, string? code)
    {
        context.Response.StatusCode = status;
        var problem = new ProblemDetails { Status = status, Title = title, Detail = detail };
        if (code is not null)
        {
            problem.Extensions["code"] = code;
        }

        await problems.WriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = problem });
    }
}
