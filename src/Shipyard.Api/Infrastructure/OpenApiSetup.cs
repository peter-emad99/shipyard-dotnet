using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Shipyard.Api.Infrastructure;

public static class OpenApiSetup
{
    /// <summary>
    /// Built-in OpenAPI document (Microsoft.AspNetCore.OpenApi) at /openapi/shipyard.json, browsable with Scalar at /scalar.
    /// The build also writes it to web/openapi/shipyard.json for the Angular client generator.
    /// </summary>
    public static OpenApiOptions AddShipyardOpenApi(this OpenApiOptions options)
    {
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
