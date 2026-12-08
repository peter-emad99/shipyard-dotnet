using Shipyard.Api.Cli;
using Shipyard.Api.Infrastructure;

// One entry point, two modes (Laravel: `php artisan serve` vs `php artisan users:promote`).
// `dotnet run --project src/Shipyard.Api -- users:promote ada@example.com` runs a console command with the same DI container.
if (ConsoleApp.IsCommand(args))
{
    return await ConsoleApp.RunAsync(args);
}

var builder = WebApplication.CreateBuilder(args);
builder.AddShipyardApi();

var app = builder.Build();
await app.UseShipyardApiAsync();
await app.RunAsync();
return 0;

/// <summary>Exposed for WebApplicationFactory in the tests.</summary>
public partial class Program;
