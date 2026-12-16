using System.Net;
using System.Net.Http.Json;
using SpotPark.IntegrationTests.Infrastructure;

namespace SpotPark.IntegrationTests;

public class AuthApiTests(SpotParkApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Register_InvalidData_Returns400WithPolishMessages()
    {
        var response = await Anonymous().PostAsJsonAsync("/api/auth/register",
            new { email = "zly-adres", password = "abc", firstName = "", lastName = "X1", accountType = "Admin" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await Json(response)).GetProperty("errors").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Contains("Podaj poprawny adres e-mail.", errors);
        Assert.Contains("Imię jest wymagane.", errors);
    }

    [Fact]
    public async Task Register_WeakPassword_Returns400FromIdentityPolicy()
    {
        var response = await Register(UniqueEmail("weak"), password: "abcdefgh");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await Json(response)).GetProperty("errors").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Contains("Hasło musi zawierać co najmniej jedną cyfrę.", errors);
        Assert.Contains("Hasło musi zawierać co najmniej jedną wielką literę.", errors);
    }

    [Fact]
    public async Task Register_DuplicateEmail_Returns409_CaseInsensitive()
    {
        var email = UniqueEmail("dup");
        (await Register(email)).EnsureSuccessStatusCode();

        var response = await Register(email.ToUpperInvariant());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Konto z tym adresem e-mail już istnieje.", (await Json(response)).GetProperty("message").GetString());
    }

    [Fact]
    public async Task FullFlow_Register_Login403_ConfirmLink_LoginWithRoles()
    {
        var email = UniqueEmail("flow");

        var register = await Register(email, "Owner");
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        var registered = await Json(register);
        Assert.True(registered.GetProperty("requiresEmailConfirmation").GetBoolean());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, registered.GetProperty("token").ValueKind);

        var beforeConfirm = await Login(email);
        Assert.Equal(HttpStatusCode.Forbidden, beforeConfirm.StatusCode);
        Assert.True((await Json(beforeConfirm)).GetProperty("requiresEmailConfirmation").GetBoolean());

        Assert.Equal("http://localhost:5173/login?emailConfirmed=true", await ClickConfirmationLink(email));

        var login = await Login(email);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var roles = (await Json(login)).GetProperty("roles").EnumerateArray().Select(r => r.GetString());
        Assert.Equal(["Driver", "Owner"], roles);
    }

    [Fact]
    public async Task ConfirmEmail_WithTamperedToken_RedirectsWithFalse()
    {
        var response = await Anonymous().GetAsync("/api/auth/confirm-email?userId=nobody&token=abc");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.EndsWith("emailConfirmed=false", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Login_WrongPassword_Returns401()
    {
        var email = UniqueEmail("wrong");
        await CreateUser(email: email);

        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(email, "Zle-haslo1")).StatusCode);
    }

    [Fact]
    public async Task ResendConfirmation_AlwaysReturns200WithSameMessage()
    {
        var email = UniqueEmail("resend");
        await Register(email);

        var known = await Anonymous().PostAsJsonAsync("/api/auth/resend-confirmation", new { email });
        var unknown = await Anonymous().PostAsJsonAsync("/api/auth/resend-confirmation", new { email = "nobody@spotpark.test" });

        Assert.Equal(HttpStatusCode.OK, known.StatusCode);
        Assert.Equal(HttpStatusCode.OK, unknown.StatusCode);
        Assert.Equal((await Json(known)).GetProperty("message").GetString(), (await Json(unknown)).GetProperty("message").GetString());
    }

    [Fact]
    public async Task Profile_ShowsRolesAndConfirmation()
    {
        var token = await CreateUser("Driver");

        var profile = await Json(await Authenticated(token).GetAsync("/api/users/profile"));

        Assert.True(profile.GetProperty("emailConfirmed").GetBoolean());
        Assert.Equal(["Driver"], profile.GetProperty("roles").EnumerateArray().Select(r => r.GetString()));
    }
}
