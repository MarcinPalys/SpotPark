namespace SpotPark.Application.DTOs.Auth;

public class RegisterRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;

    /// <summary>"Driver" (default, can book spots) or "Owner" (can also list own spots).</summary>
    public string? AccountType { get; set; }
}
