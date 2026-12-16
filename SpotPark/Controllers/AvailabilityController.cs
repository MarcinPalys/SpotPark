using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SpotPark.Application.Common;
using SpotPark.Application.DTOs.Availability;
using SpotPark.Application.Interfaces;

namespace SpotPark.Controllers;

/// <summary>Availability windows in which an owner offers a parking spot for rent.</summary>
[ApiController]
[Route("api/parking-spots/{parkingSpotId:int}/availability")]
public class AvailabilityController : ControllerBase
{
    private readonly IAvailabilityService _service;

    public AvailabilityController(IAvailabilityService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<AvailabilityResponse>>> GetWindows(
        int parkingSpotId, [FromQuery] DateTime? from, [FromQuery] DateTime? to)
    {
        var result = await _service.GetWindowsAsync(parkingSpotId, from, to);
        return result.Success ? Ok(result.Value) : ToError(result);
    }

    /// <summary>Periods still free to book (availability minus reservations). Defaults to the next 30 days.</summary>
    [HttpGet("free-slots")]
    public async Task<ActionResult<IEnumerable<TimeSlotResponse>>> GetFreeSlots(
        int parkingSpotId, [FromQuery] DateTime? from, [FromQuery] DateTime? to)
    {
        var result = await _service.GetFreeSlotsAsync(parkingSpotId, from, to);
        return result.Success ? Ok(result.Value) : ToError(result);
    }

    [HttpPost]
    [Authorize(Roles = Roles.Owner)]
    public async Task<ActionResult<AvailabilityResponse>> Add(int parkingSpotId, [FromBody] CreateAvailabilityRequest request)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;
        var result = await _service.AddAsync(parkingSpotId, userId, request);
        return result.Success
            ? CreatedAtAction(nameof(GetWindows), new { parkingSpotId }, result.Value)
            : ToError(result);
    }

    [HttpDelete("{availabilityId:int}")]
    [Authorize(Roles = Roles.Owner)]
    public async Task<IActionResult> Delete(int parkingSpotId, int availabilityId)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;
        var result = await _service.DeleteAsync(parkingSpotId, availabilityId, userId);
        return result.Success ? NoContent() : ToError(result);
    }

    private ObjectResult ToError<T>(ServiceResult<T> result)
    {
        var status = result.ErrorType switch
        {
            ServiceErrorType.NotFound => StatusCodes.Status404NotFound,
            ServiceErrorType.Conflict => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest
        };
        return StatusCode(status, new { error = result.Error });
    }
}
