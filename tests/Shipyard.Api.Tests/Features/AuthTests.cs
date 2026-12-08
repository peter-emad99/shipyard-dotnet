using System.Net;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Shipyard.Api.Domain;
using Shipyard.Api.Infrastructure.Mail;
using Shipyard.Api.Tests.Infrastructure;

namespace Shipyard.Api.Tests.Features;

public sealed class AuthTests(ShipyardApp app) : ApiTest(app)
{
    [Fact]
    public async Task Users_can_register_verify_and_login()
    {
        var register = await Client.PostAsync("/api/auth/register", new
        {
            name = "Ada Lovelace",
            email = "ada@example.com",
            password = "secret123",
            password_confirmation = "secret123",
            terms = true,
        });
        await register.AssertStatusAsync(HttpStatusCode.Created);

        (await DbHasAsync<User>(u => u.Email == "ada@example.com" && u.Name == "Ada Lovelace")).ShouldBeTrue();
        var verification = App.Mail.AssertQueued<VerifyEmailMail>(m => m.To.Email == "ada@example.com");

        // Registration signs the user in.
        var session = await Client.GetJsonAsync("/api/session");
        session["auth"]!["user"]!["email"]!.GetValue<string>().ShouldBe("ada@example.com");
        session["auth"]!["verified"]!.GetValue<bool>().ShouldBeFalse();

        // The emailed link carries /verify-email/{id}/{token}.
        var parts = new Uri(verification.VerifyUrl).AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var confirm = await Client.PostAsync($"/api/auth/verify-email/{parts[1]}", new { token = parts[2] });
        await confirm.AssertStatusAsync(HttpStatusCode.OK);
        (await DbHasAsync<User>(u => u.Email == "ada@example.com" && u.EmailVerifiedAt != null)).ShouldBeTrue();

        await (await Client.PostAsync("/api/auth/logout")).AssertStatusAsync(HttpStatusCode.NoContent);
        await (await Client.GetAsync("/api/profile")).AssertStatusAsync(HttpStatusCode.Unauthorized);

        var wrong = await Client.PostAsync("/api/auth/login", new { email = "ada@example.com", password = "wrong-pass" });
        await wrong.AssertInvalidAsync("email");

        var login = await Client.PostAsync("/api/auth/login", new { email = "ada@example.com", password = "secret123" });
        await login.AssertStatusAsync(HttpStatusCode.OK);
        await (await Client.GetAsync("/api/profile")).AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Registration_validates_input()
    {
        await Make.UserAsync(u => u.Email = "taken@example.com");

        var response = await Client.PostAsync("/api/auth/register", new
        {
            name = "",
            email = "taken@example.com",
            password = "short",
            password_confirmation = "different",
            terms = false,
        });

        await response.AssertInvalidAsync("name", "email", "password", "terms");
        var body = (await response.JsonAsync()).AsObject();
        body.ContainsKey("trace_id").ShouldBeTrue();
        body.ContainsKey("traceId").ShouldBeFalse();
    }

    [Fact]
    public async Task Unsafe_requests_without_the_xsrf_token_are_rejected()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = new StringContent("""{"email":"a@b.c","password":"x"}""", Encoding.UTF8, "application/json"),
        };
        using var raw = App.CreateClient();

        var response = await raw.SendAsync(request);

        await response.AssertStatusAsync(419);
    }

    [Fact]
    public async Task Login_is_throttled_after_five_failed_attempts()
    {
        var user = await Make.UserAsync();
        for (var i = 0; i < 5; i++)
        {
            await (await Client.PostAsync("/api/auth/login", new { email = user.Email, password = "nope" })).AssertInvalidAsync("email");
        }

        var locked = await Client.PostAsync("/api/auth/login", new { email = user.Email, password = Factories.Password });

        await locked.AssertInvalidAsync("email");
        (await locked.JsonAsync())["errors"]!["email"]![0]!.GetValue<string>().ShouldContain("Too many login attempts");
    }

    [Fact]
    public async Task Users_can_reset_a_forgotten_password()
    {
        var user = await Make.UserAsync();

        await (await Client.PostAsync("/api/auth/forgot-password", new { email = user.Email })).AssertStatusAsync(HttpStatusCode.OK);
        var mail = App.Mail.AssertQueued<ResetPasswordMail>(m => m.To.Email == user.Email);
        var uri = new Uri(mail.ResetUrl);
        var token = uri.AbsolutePath.Split('/').Last();
        var email = QueryHelpers.ParseQuery(uri.Query)["email"].ToString();

        var check = await Client.GetJsonAsync($"/api/auth/reset-password/{token}?email={Uri.EscapeDataString(email)}");
        check["valid"]!.GetValue<bool>().ShouldBeTrue();

        var reset = await Client.PostAsync("/api/auth/reset-password", new
        {
            token,
            email,
            password = "new-secret1",
            password_confirmation = "new-secret1",
        });
        await reset.AssertStatusAsync(HttpStatusCode.OK);

        var login = await App.CreateApiClient().PostAsync("/api/auth/login", new { email = user.Email, password = "new-secret1" });
        await login.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Users_can_manage_preferences_and_api_token()
    {
        var user = await Make.UserAsync();
        var client = await ActingAsAsync(user);

        var prefs = await client.PatchAsync("/api/preferences", new { theme = "dark", learning_mode = false });
        await prefs.AssertStatusAsync(HttpStatusCode.OK);

        var updated = await DbAsync(db => db.Users.SingleAsync(u => u.Id == user.Id));
        updated.Preferences.Theme.ShouldBe("dark");
        updated.Preferences.LearningMode.ShouldBeFalse();
        updated.Preferences.Digest.ShouldBeTrue("fields left out of a PATCH stay as they were");

        await (await client.PatchAsync("/api/preferences", new { theme = "neon" })).AssertInvalidAsync("theme");

        var issued = await client.PostAsync("/api/api-token");
        await issued.AssertStatusAsync(HttpStatusCode.OK);
        var token = (await issued.JsonAsync())["token"]!.GetValue<string>();
        token.ShouldStartWith("shp_");
        (await DbAsync(db => db.Users.SingleAsync(u => u.Id == user.Id))).ApiTokenHash.ShouldNotBeNullOrEmpty();

        await (await client.DeleteAsync("/api/api-token")).AssertStatusAsync(HttpStatusCode.OK);
        (await DbAsync(db => db.Users.SingleAsync(u => u.Id == user.Id))).ApiTokenHash.ShouldBeNull();
    }

    [Fact]
    public async Task Users_can_change_their_password()
    {
        var user = await Make.UserAsync();
        var client = await ActingAsAsync(user);

        await (await client.PutAsync("/api/password", new { current_password = "wrong", password = "brand-new1", password_confirmation = "brand-new1" }))
            .AssertInvalidAsync("current_password");

        await (await client.PutAsync("/api/password", new { current_password = Factories.Password, password = "brand-new1", password_confirmation = "brand-new1" }))
            .AssertStatusAsync(HttpStatusCode.OK);

        var login = await App.CreateApiClient().PostAsync("/api/auth/login", new { email = user.Email, password = "brand-new1" });
        await login.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Logging_out_other_sessions_signs_out_every_other_browser()
    {
        var user = await Make.UserAsync();
        var laptop = await ActingAsAsync(user);
        var phone = await ActingAsAsync(user);

        await (await laptop.DeleteAsync("/api/other-sessions", new { password = Factories.Password })).AssertStatusAsync(HttpStatusCode.OK);
        App.Clock.Advance(TimeSpan.FromSeconds(1)); // cookies re-check the security stamp once the interval has passed

        await (await laptop.GetAsync("/api/profile")).AssertStatusAsync(HttpStatusCode.OK);
        await (await phone.GetAsync("/api/profile")).AssertStatusAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Users_can_delete_their_account()
    {
        var user = await Make.UserAsync();
        var client = await ActingAsAsync(user);

        await (await client.DeleteAsync("/api/profile", new { current_password = "nope" })).AssertInvalidAsync("current_password");
        await (await client.DeleteAsync("/api/profile", new { current_password = Factories.Password })).AssertStatusAsync(HttpStatusCode.NoContent);

        (await DbHasAsync<User>(u => u.Id == user.Id)).ShouldBeFalse();
    }

    [Fact]
    public async Task Guests_get_an_anonymous_session()
    {
        var session = await Client.GetJsonAsync("/api/session");

        session["auth"]!["user"].ShouldBeNull();
        session["features"]!["kanban_board"]!.GetValue<bool>().ShouldBeFalse();
        session["project_colors"]!.AsArray().Count.ShouldBe(ProjectColors.All.Count);
    }
}
