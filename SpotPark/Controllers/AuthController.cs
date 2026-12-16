using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SpotPark.Application.Common;
using SpotPark.Application.DTOs.Auth;
using SpotPark.Application.Interfaces;

namespace SpotPark.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly AuthOptions _options;

    public AuthController(IAuthService authService, IOptions<AuthOptions> options)
    {
        _authService = authService;
        _options = options.Value;
    }

    /// <summary>
    /// Creates an account (accountType: "Driver" or "Owner"). When e-mail confirmation is on, no token is returned —
    /// the user gets a link by e-mail first. 400 = invalid data, 409 = e-mail already registered.
    /// </summary>
    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register([FromBody] RegisterRequest request)
        => ToResult(await _authService.RegisterAsync(request));

    /// <summary>401 = wrong e-mail or password, 403 = e-mail not confirmed yet.</summary>
    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request)
        => ToResult(await _authService.LoginAsync(request));

    /// <summary>Target of the link in the confirmation e-mail; redirects to the frontend login page.</summary>
    [HttpGet("confirm-email")]
    public async Task<IActionResult> ConfirmEmail([FromQuery] string userId, [FromQuery] string token)
    {
        var confirmed = await _authService.ConfirmEmailAsync(userId, token);
        var separator = _options.ConfirmEmailRedirectUrl.Contains('?') ? '&' : '?';
        return Redirect($"{_options.ConfirmEmailRedirectUrl}{separator}emailConfirmed={(confirmed ? "true" : "false")}");
    }

    /// <summary>Sends the confirmation link again. Always 200, so it does not reveal which e-mails have accounts.</summary>
    [HttpPost("resend-confirmation")]
    public async Task<ActionResult<AuthResponse>> ResendConfirmation([FromBody] ResendConfirmationRequest request)
        => Ok(await _authService.ResendConfirmationAsync(request.Email));

    /// <summary>Upgrades the logged-in account to Owner and returns a new token that contains the role.</summary>
    [HttpPost("become-owner")]
    [Authorize]
    public async Task<ActionResult<AuthResponse>> BecomeOwner()
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;
        return ToResult(await _authService.BecomeOwnerAsync(userId));
    }

    private ActionResult<AuthResponse> ToResult(AuthResponse response) => response.Failure switch
    {
        null => Ok(response),
        AuthFailure.DuplicateEmail => Conflict(response),
        AuthFailure.InvalidCredentials => Unauthorized(response),
        AuthFailure.EmailNotConfirmed => StatusCode(StatusCodes.Status403Forbidden, response),
        AuthFailure.NotFound => NotFound(response),
        _ => BadRequest(response)
    };
}
