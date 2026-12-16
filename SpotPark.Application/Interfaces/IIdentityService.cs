namespace SpotPark.Application.Interfaces;

public record UserInfo(
    string Id,
    string Email,
    string FirstName,
    string LastName,
    string? ProfileImageUrl,
    DateTime CreatedAt,
    bool EmailConfirmed,
    IReadOnlyList<string> Roles);

public record CreateUserResult(bool Success, string UserId, bool DuplicateEmail, IReadOnlyList<string> Errors);

/// <summary>Wraps ASP.NET Core Identity so the application layer does not depend on it.</summary>
public interface IIdentityService
{
    /// <summary>Creates the account with the given roles. Error messages are user-facing (Polish).</summary>
    Task<CreateUserResult> CreateUserAsync(string email, string password, string firstName, string lastName,
        IEnumerable<string> roles);

    /// <summary>Returns the user when the e-mail and password match, otherwise null.</summary>
    Task<UserInfo?> ValidateUserAsync(string email, string password);

    Task<UserInfo?> GetUserByIdAsync(string userId);

    Task<UserInfo?> GetUserByEmailAsync(string email);

    Task<bool> UpdateUserAsync(string userId, string firstName, string lastName);

    Task<bool> AddToRoleAsync(string userId, string role);

    /// <summary>URL-safe token for the e-mail confirmation link, or null when the user does not exist.</summary>
    Task<string?> GenerateEmailConfirmationTokenAsync(string userId);

    Task<bool> ConfirmEmailAsync(string userId, string token);
}
