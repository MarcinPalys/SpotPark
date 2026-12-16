using System.Text.Json.Serialization;

namespace SpotPark.Application.DTOs.Auth;

public enum AuthFailure
{
    Validation,
    DuplicateEmail,
    InvalidCredentials,
    EmailNotConfirmed,
    NotFound
}

public class AuthResponse
{
    public bool Success { get; set; }
    public string? Token { get; set; }
    public string? Message { get; set; }
    public IEnumerable<string> Errors { get; set; } = [];

    /// <summary>True when the account exists but the e-mail address still has to be confirmed.</summary>
    public bool RequiresEmailConfirmation { get; set; }

    public IEnumerable<string> Roles { get; set; } = [];

    /// <summary>Why the operation failed; used by the controller to pick the HTTP status code.</summary>
    [JsonIgnore]
    public AuthFailure? Failure { get; set; }
}
