using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Shipyard.Api.Infrastructure;

public static class OpenApiSetup
{
    /// <summary>
    /// Built-in OpenAPI document (Microsoft.AspNetCore.OpenApi) at /openapi/v1.json, browsable with Scalar at /scalar.
    /// The build also writes it to web/openapi/shipyard.json for the Angular client generator.
    /// </summary>
    public static OpenApiOptions AddShipyardOpenApi(this OpenApiOptions options)
    {
        // Slices nest their records (Register.Request, GetSession.Response), so prefix the outer class to keep
        // schema names unique: RegisterRequest, GetSessionResponse. Optional<T> is inlined as T (see below).
        options.CreateSchemaReferenceId = info =>
        {
            var type = info.Type;
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Optional<>))
            {
                return null;
            }

            var id = OpenApiOptions.CreateDefaultSchemaReferenceId(info);
            if (id is null || type.DeclaringType is not { } outer)
            {
                return id;
            }

            // "GetSessionResponse" would clash with the client generator's own operation type names.
            return outer.Name + (id == "Response" ? "Result" : id);
        };

        options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info = new OpenApiInfo
            {
                Title = "Shipyard API",
                Version = "v1",
                Description = "JSON API for the Shipyard Angular app. Session cookie + X-XSRF-TOKEN for the SPA; "
                              + "Bearer shp_ tokens for /api/me, /api/tasks and /api/tasks/{task}/completion.",
            };
            return Task.CompletedTask;
        });

        // Optional<T> (PATCH fields that may be absent) is documented as plain T.
        options.AddSchemaTransformer(async (schema, context, ct) =>
        {
            var type = context.JsonTypeInfo.Type;
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Optional<>))
            {
                var inner = await context.GetOrCreateSchemaAsync(type.GetGenericArguments()[0], null, ct);
                schema.Type = inner.Type;
                schema.Format = inner.Format;
                schema.Enum = inner.Enum;
                schema.Properties = inner.Properties;
                schema.Items = inner.Items;
                schema.Required = inner.Required;
            }
        });

        return options;
    }
}
