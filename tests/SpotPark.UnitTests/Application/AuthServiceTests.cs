using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SpotPark.Application.Common;
using SpotPark.Application.DTOs.Auth;
using SpotPark.Application.Services;
using SpotPark.UnitTests.TestDoubles;

namespace SpotPark.UnitTests.Application;

public class AuthServiceTests
{
    private const string Password = "Haslo123";

    private readonly FakeIdentityService _identity = new();
    private readonly CapturingEmailSender _email = new();
    private readonly AuthOptions _options = new() { RequireConfirmedEmail = true, PublicApiUrl = "http://api" };

    private AuthService CreateService() =>
        new(_identity, new FakeTokenService(), _email, Options.Create(_options), NullLogger<AuthService>.Instance);

    private static RegisterRequest Request(string email = "anna@test.pl", string first = "Anna", string last = "Kowalska",
        string? accountType = null, string password = Password) =>
        new() { Email = email, FirstName = first, LastName = last, Password = password, AccountType = accountType };

    private (string UserId, string Token) ConfirmationFromEmail()
    {
        var match = Regex.Match(_email.Sent.Last().Body, "userId=([^&\"]+)&amp;token=([^\"]+)\"");
        Assert.True(match.Success, "confirmation link not found in e-mail body");
        return (Uri.UnescapeDataString(match.Groups[1].Value), Uri.UnescapeDataString(match.Groups[2].Value));
    }

    [Fact]
    public async Task Register_Driver_SendsConfirmationAndReturnsNoToken()
    {
        var response = await CreateService().RegisterAsync(Request());

        Assert.True(response.Success);
        Assert.True(response.RequiresEmailConfirmation);
        Assert.Null(response.Token);
        Assert.Equal([Roles.Driver], response.Roles);
        var mail = Assert.Single(_email.Sent);
        Assert.Equal("anna@test.pl", mail.To);
        Assert.Contains("http://api/api/auth/confirm-email?userId=", mail.Body);
    }

    [Theory]
    [InlineData("Owner")]
    [InlineData("owner")]
    public async Task Register_Owner_GetsDriverAndOwnerRoles(string accountType)
    {
        var response = await CreateService().RegisterAsync(Request(accountType: accountType));

        Assert.Equal([Roles.Driver, Roles.Owner], response.Roles);
    }

    [Fact]
    public async Task Register_TrimsInput()
    {
        await CreateService().RegisterAsync(Request(email: "  anna@test.pl ", first: " Anna ", last: " Nowak-Kowalska "));

        var user = await _identity.GetUserByEmailAsync("anna@test.pl");
        Assert.NotNull(user);
        Assert.Equal("Anna", user.FirstName);
        Assert.Equal("Nowak-Kowalska", user.LastName);
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("anna@localhost")]
    [InlineData("Anna <anna@test.pl>")]
    [InlineData("")]
    public async Task Register_InvalidEmail_IsValidationError(string email)
    {
        var response = await CreateService().RegisterAsync(Request(email: email));

        Assert.Equal(AuthFailure.Validation, response.Failure);
        Assert.Contains("Podaj poprawny adres e-mail.", response.Errors);
        Assert.Empty(_email.Sent);
    }

    [Theory]
    [InlineData("", "Imię jest wymagane.")]
    [InlineData("Jan2", "Imię może zawierać tylko litery, spacje, myślniki i apostrofy.")]
    public async Task Register_InvalidFirstName_IsValidationError(string firstName, string expectedError)
    {
        var response = await CreateService().RegisterAsync(Request(first: firstName));

        Assert.Contains(expectedError, response.Errors);
    }

    [Fact]
    public async Task Register_TooLongName_IsValidationError()
    {
        var response = await CreateService().RegisterAsync(Request(last: new string('a', AuthService.MaxNameLength + 1)));

        Assert.Equal(AuthFailure.Validation, response.Failure);
    }

    [Fact]
    public async Task Register_AcceptsPolishNamesWithApostropheAndHyphen()
    {
        var response = await CreateService().RegisterAsync(Request(first: "Małgorzata", last: "O'Brien-Żak"));

        Assert.True(response.Success);
    }

    [Fact]
    public async Task Register_UnknownAccountType_IsValidationError()
    {
        var response = await CreateService().RegisterAsync(Request(accountType: "Admin"));

        Assert.Equal(AuthFailure.Validation, response.Failure);
    }

    [Fact]
    public async Task Register_ReportsAllErrorsAtOnce()
    {
        var response = await CreateService().RegisterAsync(Request(email: "x", first: "", last: "", accountType: "Admin", password: ""));

        Assert.Equal(5, response.Errors.Count());
    }

    [Fact]
    public async Task Register_DuplicateEmail_IsDuplicateFailure()
    {
        var service = CreateService();
        await service.RegisterAsync(Request());

        var response = await service.RegisterAsync(Request(email: "ANNA@test.pl"));

        Assert.Equal(AuthFailure.DuplicateEmail, response.Failure);
    }

    [Fact]
    public async Task Register_PasswordRejectedByIdentity_IsValidationError()
    {
        _identity.CreateErrors = ["Hasło musi zawierać co najmniej jedną cyfrę."];

        var response = await CreateService().RegisterAsync(Request(password: "abcdefgh"));

        Assert.Equal(AuthFailure.Validation, response.Failure);
        Assert.Equal("Hasło musi zawierać co najmniej jedną cyfrę.", response.Message);
    }

    [Fact]
    public async Task Register_WhenEmailSendingFails_AccountIsStillCreated()
    {
        _email.Fail = true;

        var response = await CreateService().RegisterAsync(Request());

        Assert.True(response.Success);
        Assert.NotNull(await _identity.GetUserByEmailAsync("anna@test.pl"));
    }

    [Fact]
    public async Task Register_WithoutConfirmationRequired_ReturnsToken()
    {
        _options.RequireConfirmedEmail = false;

        var response = await CreateService().RegisterAsync(Request());

        Assert.NotNull(response.Token);
        Assert.Empty(_email.Sent);
    }

    [Fact]
    public async Task Login_BeforeConfirmation_IsRejected_AfterConfirmation_Succeeds()
    {
        var service = CreateService();
        await service.RegisterAsync(Request());

        var before = await service.LoginAsync(new LoginRequest { Email = "anna@test.pl", Password = Password });
        Assert.Equal(AuthFailure.EmailNotConfirmed, before.Failure);
        Assert.True(before.RequiresEmailConfirmation);

        var (userId, token) = ConfirmationFromEmail();
        Assert.True(await service.ConfirmEmailAsync(userId, token));

        var after = await service.LoginAsync(new LoginRequest { Email = "anna@test.pl", Password = Password });
        Assert.True(after.Success);
        Assert.Equal($"token-for:{userId}:{Roles.Driver}", after.Token);
    }

    [Fact]
    public async Task ConfirmEmail_WithWrongToken_Fails()
    {
        var service = CreateService();
        await service.RegisterAsync(Request());
        var (userId, _) = ConfirmationFromEmail();

        Assert.False(await service.ConfirmEmailAsync(userId, "wrong"));
        Assert.False(await service.ConfirmEmailAsync("", ""));
    }

    [Fact]
    public async Task Login_WrongPassword_IsInvalidCredentials()
    {
        _identity.Seed("jan@test.pl", Password, true, Roles.Driver);

        var response = await CreateService().LoginAsync(new LoginRequest { Email = "jan@test.pl", Password = "Zle-haslo1" });

        Assert.Equal(AuthFailure.InvalidCredentials, response.Failure);
        Assert.Equal("Nieprawidłowy e-mail lub hasło.", response.Message);
    }

    [Fact]
    public async Task Resend_ForUnconfirmedAccount_SendsNewLink_ForOthersSilentlySucceeds()
    {
        var service = CreateService();
        await service.RegisterAsync(Request());
        _identity.Seed("confirmed@test.pl", Password, true, Roles.Driver);

        var forUnconfirmed = await service.ResendConfirmationAsync("anna@test.pl");
        var forConfirmed = await service.ResendConfirmationAsync("confirmed@test.pl");
        var forUnknown = await service.ResendConfirmationAsync("nobody@test.pl");

        Assert.Equal(2, _email.Sent.Count); // registration + one resend
        Assert.Equal(forUnconfirmed.Message, forUnknown.Message);   // does not reveal which e-mails exist
        Assert.Equal(forConfirmed.Message, forUnknown.Message);
    }

    [Fact]
    public async Task BecomeOwner_AddsRoleAndReturnsNewToken()
    {
        var userId = _identity.Seed("jan@test.pl", Password, true, Roles.Driver);

        var response = await CreateService().BecomeOwnerAsync(userId);

        Assert.True(response.Success);
        Assert.Equal([Roles.Driver, Roles.Owner], response.Roles);
        Assert.Equal($"token-for:{userId}:{Roles.Driver},{Roles.Owner}", response.Token);
    }

    [Fact]
    public async Task BecomeOwner_UnknownUser_IsNotFound()
    {
        Assert.Equal(AuthFailure.NotFound, (await CreateService().BecomeOwnerAsync("missing")).Failure);
    }
}
