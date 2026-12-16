using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SpotPark.Application.Common;
using SpotPark.Application.DTOs.Auth;
using SpotPark.Application.Interfaces;

namespace SpotPark.Application.Services;

public class AuthService : IAuthService
{
    public const int MaxNameLength = 50;
    public const int MaxEmailLength = 256;

    private readonly IIdentityService _identityService;
    private readonly ITokenService _tokenService;
    private readonly IEmailSender _emailSender;
    private readonly AuthOptions _options;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IIdentityService identityService,
        ITokenService tokenService,
        IEmailSender emailSender,
        IOptions<AuthOptions> options,
        ILogger<AuthService> logger)
    {
        _identityService = identityService;
        _tokenService = tokenService;
        _emailSender = emailSender;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        var email = request.Email?.Trim() ?? string.Empty;
        var firstName = request.FirstName?.Trim() ?? string.Empty;
        var lastName = request.LastName?.Trim() ?? string.Empty;

        var errors = new List<string>();
        if (!IsValidEmail(email)) errors.Add("Podaj poprawny adres e-mail.");
        ValidateName(firstName, "Imię", errors);
        ValidateName(lastName, "Nazwisko", errors);
        if (string.IsNullOrEmpty(request.Password)) errors.Add("Podaj hasło.");
        if (!TryParseAccountType(request.AccountType, out var accountType))
            errors.Add("Typ konta musi mieć wartość \"Driver\" (kierowca) lub \"Owner\" (właściciel).");
        if (errors.Count > 0)
            return Fail(AuthFailure.Validation, errors);

        var roles = accountType == AccountType.Owner ? new[] { Roles.Driver, Roles.Owner } : new[] { Roles.Driver };
        var result = await _identityService.CreateUserAsync(email, request.Password, firstName, lastName, roles);
        if (!result.Success)
            return Fail(result.DuplicateEmail ? AuthFailure.DuplicateEmail : AuthFailure.Validation, result.Errors);

        if (!_options.RequireConfirmedEmail)
        {
            var user = await _identityService.GetUserByIdAsync(result.UserId);
            return SignedIn(user!, "Konto zostało utworzone.");
        }

        await TrySendConfirmationAsync(result.UserId, email, firstName);
        return new AuthResponse
        {
            Success = true,
            RequiresEmailConfirmation = true,
            Roles = roles,
            Message = "Konto zostało utworzone. Sprawdź skrzynkę e-mail i kliknij link, aby je aktywować."
        };
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        var user = await _identityService.ValidateUserAsync(request.Email?.Trim() ?? string.Empty, request.Password ?? string.Empty);
        if (user == null)
            return Fail(AuthFailure.InvalidCredentials, [], "Nieprawidłowy e-mail lub hasło.");

        if (_options.RequireConfirmedEmail && !user.EmailConfirmed)
        {
            var response = Fail(AuthFailure.EmailNotConfirmed, [],
                "Adres e-mail nie został jeszcze potwierdzony. Kliknij link z wiadomości albo wyślij go ponownie.");
            response.RequiresEmailConfirmation = true;
            return response;
        }

        return SignedIn(user, null);
    }

    public Task<bool> ConfirmEmailAsync(string userId, string token)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(token))
            return Task.FromResult(false);
        return _identityService.ConfirmEmailAsync(userId, token);
    }

    public async Task<AuthResponse> ResendConfirmationAsync(string email)
    {
        var user = await _identityService.GetUserByEmailAsync(email?.Trim() ?? string.Empty);
        if (user is { EmailConfirmed: false })
            await TrySendConfirmationAsync(user.Id, user.Email, user.FirstName);

        return new AuthResponse
        {
            Success = true,
            Message = "Jeśli konto z tym adresem istnieje i nie jest jeszcze aktywne, wysłaliśmy nowy link aktywacyjny."
        };
    }

    public async Task<AuthResponse> BecomeOwnerAsync(string userId)
    {
        var user = await _identityService.GetUserByIdAsync(userId);
        if (user == null)
            return Fail(AuthFailure.NotFound, [], "Nie znaleziono konta.");

        if (!user.Roles.Contains(Roles.Owner))
        {
            await _identityService.AddToRoleAsync(userId, Roles.Owner);
            user = await _identityService.GetUserByIdAsync(userId);
        }

        return SignedIn(user!, "Konto ma teraz uprawnienia właściciela.");
    }

    private async Task TrySendConfirmationAsync(string userId, string email, string firstName)
    {
        try
        {
            var token = await _identityService.GenerateEmailConfirmationTokenAsync(userId);
            if (token == null) return;

            var link = $"{_options.PublicApiUrl.TrimEnd('/')}/api/auth/confirm-email" +
                       $"?userId={Uri.EscapeDataString(userId)}&token={Uri.EscapeDataString(token)}";
            var body =
                $"<p>Cześć {WebUtility.HtmlEncode(firstName)},</p>" +
                "<p>dziękujemy za założenie konta w SpotPark. Aby je aktywować, kliknij poniższy link:</p>" +
                $"<p><a href=\"{WebUtility.HtmlEncode(link)}\">Potwierdzam adres e-mail</a></p>" +
                "<p>Jeśli to nie Ty zakładałeś konto, zignoruj tę wiadomość.</p>";

            await _emailSender.SendAsync(email, "SpotPark – potwierdź adres e-mail", body);
        }
        catch (Exception ex)
        {
            // The account exists anyway; the user can request the link again.
            _logger.LogError(ex, "Sending the confirmation e-mail failed for user {UserId}", userId);
        }
    }

    private AuthResponse SignedIn(UserInfo user, string? message) => new()
    {
        Success = true,
        Token = _tokenService.GenerateToken(user),
        Roles = user.Roles,
        Message = message
    };

    private static AuthResponse Fail(AuthFailure failure, IEnumerable<string> errors, string? message = null)
    {
        var list = errors.ToList();
        return new AuthResponse
        {
            Success = false,
            Failure = failure,
            Errors = list,
            Message = message ?? (list.Count == 1 ? list[0] : "Popraw zaznaczone dane.")
        };
    }

    private static bool IsValidEmail(string email)
    {
        if (email.Length == 0 || email.Length > MaxEmailLength) return false;
        if (!MailAddress.TryCreate(email, out var address) || address.Address != email) return false;
        var domain = address.Host;
        return domain.Contains('.') && !domain.StartsWith('.') && !domain.EndsWith('.');
    }

    private static void ValidateName(string value, string label, List<string> errors)
    {
        if (value.Length == 0)
            errors.Add($"{label} jest wymagane.");
        else if (value.Length > MaxNameLength)
            errors.Add($"{label} może mieć najwyżej {MaxNameLength} znaków.");
        else if (!value.All(c => char.IsLetter(c) || c is ' ' or '-' or '\''))
            errors.Add($"{label} może zawierać tylko litery, spacje, myślniki i apostrofy.");
    }

    private static bool TryParseAccountType(string? value, out AccountType type)
    {
        type = AccountType.Driver;
        if (string.IsNullOrWhiteSpace(value)) return true;
        return Enum.TryParse(value.Trim(), ignoreCase: true, out type) && Enum.IsDefined(type);
    }
}
