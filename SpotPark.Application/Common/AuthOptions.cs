namespace SpotPark.Application.Common;

/// <summary>Configuration section "Auth".</summary>
public class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>When true, a new account must confirm its e-mail address before it can log in.</summary>
    public bool RequireConfirmedEmail { get; set; } = true;

    /// <summary>Public address of this API; the confirmation link in the e-mail points here.</summary>
    public string PublicApiUrl { get; set; } = "http://localhost:5233";

    /// <summary>Frontend page the user lands on after clicking the link; "?emailConfirmed=true|false" is appended.</summary>
    public string ConfirmEmailRedirectUrl { get; set; } = "http://localhost:5173/login";
}
