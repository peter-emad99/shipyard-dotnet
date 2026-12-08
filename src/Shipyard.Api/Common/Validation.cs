using System.Text.Json;
using FluentValidation;
using FluentValidation.Resources;

namespace Shipyard.Api.Common;

/// <summary>
/// Runs the FluentValidation validator for <typeparamref name="TRequest"/> before the handler
/// (Laravel: a FormRequest's rules()). Failures throw, and the exception handler returns 422.
/// </summary>
public sealed class ValidationFilter<TRequest> : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var validator = context.HttpContext.RequestServices.GetService<IValidator<TRequest>>();
        var request = context.Arguments.OfType<TRequest>().FirstOrDefault();
        if (validator is not null && request is not null)
        {
            await validator.ValidateAndThrowAsync(request, context.HttpContext.RequestAborted);
        }

        return await next(context);
    }
}

public static class ValidationExtensions
{
    /// <summary>Attach request validation to an endpoint: <c>.Validate&lt;CreateProject.Request&gt;()</c>.</summary>
    public static RouteHandlerBuilder Validate<TRequest>(this RouteHandlerBuilder builder) =>
        builder.AddEndpointFilter<ValidationFilter<TRequest>>().ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

    /// <summary>
    /// Configures FluentValidation once: snake_case error keys ("assignee_id") and Laravel-style messages.
    /// </summary>
    public static void ConfigureFluentValidationDefaults()
    {
        ValidatorOptions.Global.PropertyNameResolver = (_, member, expression) =>
            member is null ? null : JsonNamingPolicy.SnakeCaseLower.ConvertName(member.Name);
        ValidatorOptions.Global.DisplayNameResolver = (_, member, _) =>
            member is null ? null : JsonNamingPolicy.SnakeCaseLower.ConvertName(member.Name).Replace('_', ' ');
        ValidatorOptions.Global.LanguageManager = new LaravelStyleMessages();
    }

    /// <summary>Messages shaped like Laravel's defaults ("The title field is required.").</summary>
    private sealed class LaravelStyleMessages : LanguageManager
    {
        public LaravelStyleMessages()
        {
            Culture = new System.Globalization.CultureInfo("en");
            AddTranslation("en", "NotEmptyValidator", "The {PropertyName} field is required.");
            AddTranslation("en", "NotNullValidator", "The {PropertyName} field is required.");
            AddTranslation("en", "MaximumLengthValidator", "The {PropertyName} field must not be greater than {MaxLength} characters.");
            AddTranslation("en", "MinimumLengthValidator", "The {PropertyName} field must be at least {MinLength} characters.");
            AddTranslation("en", "LengthValidator", "The {PropertyName} field must be between {MinLength} and {MaxLength} characters.");
            AddTranslation("en", "EmailValidator", "The {PropertyName} field must be a valid email address.");
            AddTranslation("en", "EqualValidator", "The {PropertyName} field confirmation does not match.");
        }
    }
}
