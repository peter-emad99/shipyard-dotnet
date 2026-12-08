using Shipyard.Api.Infrastructure.Auth;

namespace Shipyard.Api.Features.Identity;

/// <summary>Routes for sign-up, sign-in and the account (Laravel: the auth.php routes from Breeze).</summary>
public static class IdentityModule
{
    public static IEndpointRouteBuilder MapIdentityEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Identity");

        GetSession.Map(api);

        var auth = api.MapGroup("/auth");
        Register.Map(auth);
        Login.Map(auth);
        Logout.Map(auth);
        ForgotPassword.Map(auth);
        ResetPassword.Map(auth);
        EmailVerification.Map(auth);

        var account = api.MapGroup("").RequireAuthorization(Policies.Session);
        Profile.Map(account);
        ChangePassword.Map(account);
        LogoutOtherSessions.Map(account);
        UpdatePreferences.Map(account);
        ApiTokenEndpoints.Map(account);

        return app;
    }
}
