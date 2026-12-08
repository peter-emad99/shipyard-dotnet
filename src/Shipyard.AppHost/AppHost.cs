// The Aspire AppHost: one `aspire run` starts every piece of Shipyard (Laravel: Sail / docker-compose + `composer dev`).
// Resources get wired together by name: WithReference(db) becomes ConnectionStrings__shipyard in the API's environment.
var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres")
    .WithDataVolume("shipyard-postgres-data")
    .WithPgAdmin(pg => pg.WithHostPort(5281));
var db = postgres.AddDatabase("shipyard");

var redis = builder.AddRedis("redis");

// Mailpit catches every outgoing email; open its UI from the dashboard to read them (Laravel: Mailpit in Sail).
var mailpit = builder.AddMailPit("mailpit");

// Files use the API's local disk by default. To use MinIO (an S3-compatible store), set the AppHost parameter
// "Storage:MinioImage" to an image you trust (MinIO no longer publishes free images on Docker Hub or Quay).
var minioImage = builder.Configuration["Storage:MinioImage"];
var minio = string.IsNullOrWhiteSpace(minioImage)
    ? null
    : builder.AddContainer("minio", minioImage)
        .WithArgs("server", "/data", "--console-address", ":9001")
        .WithEnvironment("MINIO_ROOT_USER", "minioadmin")
        .WithEnvironment("MINIO_ROOT_PASSWORD", "minioadmin")
        .WithHttpEndpoint(targetPort: 9000, name: "api")
        .WithHttpEndpoint(targetPort: 9001, name: "console")
        .WithVolume("shipyard-minio-data", "/data");

var api = builder.AddDotnetProject("api", "../Shipyard.Api/Shipyard.Api.csproj")
    .WithReference(db)
    .WithReference(redis)
    .WithReference(mailpit)
    .WithEnvironment("App__Url", "http://localhost:4280")
    .WithEnvironment("App__ApiUrl", "http://localhost:5280")
    .WaitFor(db)
    .WaitFor(redis)
    .WaitFor(mailpit)
    .WithHttpHealthCheck("/up");

if (minio is not null)
{
    api.WithEnvironment("Storage__Driver", "s3")
        .WithEnvironment("Storage__ServiceUrl", minio.GetEndpoint("api"))
        .WaitFor(minio);
}

// The Angular dev server proxies /api, /hubs, /hangfire, /storage and /scalar to the API, so the SPA and the API
// share one origin and the session cookie just works (no CORS).
builder.AddJavaScriptApp("web", "../../web", "start")
    .WithReference(api)
    .WithHttpEndpoint(port: 4280, env: "PORT", isProxied: false)
    .WithExternalHttpEndpoints()
    .WaitFor(api);

builder.Build().Run();
