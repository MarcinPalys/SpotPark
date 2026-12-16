using SpotPark.Application.DTOs.Auth;

namespace SpotPark.Application.Interfaces;

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request);
    Task<AuthResponse> LoginAsync(LoginRequest request);

    /// <summary>Confirms the e-mail address from the link sent after registration.</summary>
    Task<bool> ConfirmEmailAsync(string userId, string token);

    /// <summary>Sends the confirmation link again. Always succeeds, so it does not reveal which e-mails have accounts.</summary>
    Task<AuthResponse> ResendConfirmationAsync(string email);

    /// <summary>Adds the Owner role to an existing account and returns a fresh token that contains it.</summary>
    Task<AuthResponse> BecomeOwnerAsync(string userId);
}
