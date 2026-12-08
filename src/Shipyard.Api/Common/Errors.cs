using System.Diagnostics;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Shipyard.Api.Common;

/// <summary>Exceptions that map to an HTTP status (Laravel: abort(404) / HttpException / AuthorizationException).</summary>
public abstract class AppException(int statusCode, string title, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;

    public string Title { get; } = title;

    public string? Code { get; init; }
}

public sealed class NotFoundException(string message = "Not found.") : AppException(StatusCodes.Status404NotFound, "Not Found", message);

public sealed class ForbiddenException(string message = "This action is unauthorized.") : AppException(StatusCodes.Status403Forbidden, "Forbidden", message);

/// <summary>Mutating an archived project returns 423 Locked, like the reference's ProjectArchivedError.</summary>
public sealed class ProjectArchivedException(string message = "This project is archived and cannot be modified.")
    : AppException(StatusCodes.Status423Locked, "Project archived", message)
{
    public static ProjectArchivedException Because(string message) => new(message) { Code = "project_archived" };
}

public sealed class ConflictException(string message) : AppException(StatusCodes.Status409Conflict, "Conflict", message);

/// <summary>Builds a single-field validation failure (Laravel: ValidationException::withMessages).</summary>
public static class Invalid
{
    public static ValidationException Field(string field, string message) =>
        new([new FluentValidation.Results.ValidationFailure(field, message)]);
}

/// <summary>
/// Turns exceptions into RFC 7807 ProblemDetails (Laravel: the exception handler's render callbacks).
/// Validation errors become a 422 ValidationProblem whose <c>errors</c> keys match the JSON field names,
/// so the Angular forms can show each message next to its field.
/// </summary>
public sealed class ProblemDetailsExceptionHandler(IProblemDetailsService problemDetails, ILogger<ProblemDetailsExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ProblemDetails problem;
        switch (exception)
        {
            case ValidationException validation:
                problem = new HttpValidationProblemDetails(
                    validation.Errors
                        .GroupBy(e => e.PropertyName)
                        .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray()))
                {
                    Status = StatusCodes.Status422UnprocessableEntity,
                    Title = "The given data was invalid.",
                };
                break;
            case AppException app:
                problem = new ProblemDetails { Status = app.StatusCode, Title = app.Title, Detail = app.Message };
                if (app.Code is not null)
                {
                    problem.Extensions["code"] = app.Code;
                }

                break;
            case BadHttpRequestException bad:
                problem = new ProblemDetails { Status = bad.StatusCode, Title = "Bad Request", Detail = bad.Message };
                break;
            default:
                logger.LogError(exception, "Unhandled exception");
                problem = new ProblemDetails
                {
                    Status = StatusCodes.Status500InternalServerError,
                    Title = "Server Error",
                    Detail = "Something went wrong on our side.",
                };
                break;
        }

        httpContext.Response.StatusCode = problem.Status ?? 500;

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }
}
