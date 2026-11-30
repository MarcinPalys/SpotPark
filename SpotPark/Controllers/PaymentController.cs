using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SpotPark.Application.Common;
using SpotPark.Application.DTOs.Payments;
using SpotPark.Application.Interfaces;
using SpotPark.Infrastructure.Payments;

namespace SpotPark.Controllers;

[ApiController]
[Route("api/payments")]
public class PaymentController : ControllerBase
{
    private readonly IPaymentService _service;
    private readonly IPaymentGateway _gateway;

    public PaymentController(IPaymentService service, IPaymentGateway gateway)
    {
        _service = service;
        _gateway = gateway;
    }

    /// <summary>Starts paying a pending reservation. Redirect the payer to the returned redirectUrl.</summary>
    [HttpPost]
    [Authorize]
    public async Task<ActionResult<PaymentResponse>> Start([FromBody] CreatePaymentRequest request)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;
        var result = await _service.StartAsync(request.ReservationId, userId);
        return result.Success
            ? CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value)
            : ToError(result);
    }

    [HttpGet("{id:int}")]
    [Authorize]
    public async Task<ActionResult<PaymentResponse>> GetById(int id)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;
        var result = await _service.GetAsync(id, userId);
        return result.Success ? Ok(result.Value) : ToError(result);
    }

    /// <summary>
    /// urlStatus for Przelewy24. Authenticity is checked with the "sign" checksum, so no login is needed.
    /// Responds 200 once the notification is handled; other codes make the gateway retry later.
    /// </summary>
    [HttpPost("webhook/przelewy24")]
    [AllowAnonymous]
    public async Task<IActionResult> Przelewy24Webhook()
    {
        using var reader = new StreamReader(Request.Body);
        var body = await reader.ReadToEndAsync();
        var result = await _service.HandleNotificationAsync(body);

        // A notification for a reservation that is no longer pending is handled (and deliberately not verified).
        if (result.Success || result.ErrorType == ServiceErrorType.Conflict) return Ok();
        return ToError(result);
    }

    /// <summary>
    /// Development only (Payments:Provider = Mock): stands in for the bank page.
    /// outcome=success simulates a paid transaction, anything else an abandoned one.
    /// </summary>
    [HttpGet("mock/checkout/{sessionId}")]
    [AllowAnonymous]
    public async Task<IActionResult> MockCheckout(string sessionId, [FromQuery] string outcome = "success")
    {
        if (_gateway is not MockPaymentGateway mock) return NotFound();

        var returnUrl = mock.GetReturnUrl(sessionId);
        if (returnUrl == null) return NotFound(new { error = "Unknown or already finished payment session" });

        if (outcome == "success" && mock.SimulatePayment(sessionId) is { } simulated)
            await _service.HandleNotificationAsync(simulated.NotificationBody);

        return Redirect(returnUrl);
    }

    private ObjectResult ToError<T>(ServiceResult<T> result)
    {
        var status = result.ErrorType switch
        {
            ServiceErrorType.NotFound => StatusCodes.Status404NotFound,
            ServiceErrorType.Conflict => StatusCodes.Status409Conflict,
            ServiceErrorType.Unavailable => StatusCodes.Status502BadGateway,
            _ => StatusCodes.Status400BadRequest
        };
        return StatusCode(status, new { error = result.Error });
    }
}
