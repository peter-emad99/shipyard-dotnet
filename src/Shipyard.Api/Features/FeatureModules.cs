using Shipyard.Api.Features.Identity;

namespace Shipyard.Api.Features;

/// <summary>
/// Every feature module registers its services/listeners and maps its endpoints here, explicitly
/// (Laravel: providers + route files, without auto-discovery magic).
/// </summary>
public static class FeatureModules
{
    public static void AddFeatureServices(IServiceCollection services)
    {
    }

    public static void MapFeatureEndpoints(IEndpointRouteBuilder app)
    {
        app.MapIdentityEndpoints();
    }
}
