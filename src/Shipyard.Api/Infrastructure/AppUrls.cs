using Microsoft.Extensions.Options;

namespace Shipyard.Api.Infrastructure;

public sealed class AppOptions
{
    public const string Section = "App";

    public string Name { get; set; } = "Shipyard";

    /// <summary>Public URL of the Angular app, used to build links in emails (Laravel: APP_URL).</summary>
    public string Url { get; set; } = "http://localhost:4280";

    public string ApiUrl { get; set; } = "http://localhost:5280";
}

/// <summary>Absolute links for emails and notifications (Laravel: url() / route()).</summary>
public sealed class AppUrls(IOptions<AppOptions> options)
{
    public string To(string path) => options.Value.Url.TrimEnd('/') + "/" + path.TrimStart('/');

    public string Api(string path) => options.Value.ApiUrl.TrimEnd('/') + "/" + path.TrimStart('/');
}
