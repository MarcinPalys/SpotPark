using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SpotPark.Application.Common;
using SpotPark.Application.DTOs.ParkingSpots;
using SpotPark.Application.Interfaces;

namespace SpotPark.Controllers;

[ApiController]
[Route("api/parking-spots")]
public class ParkingSpotController : ControllerBase
{
    private readonly IParkingSpotService _service;

    public ParkingSpotController(IParkingSpotService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<ParkingSpotResponse>>> GetAll()
    {
        var spots = await _service.GetAllAsync();
        return Ok(spots);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ParkingSpotResponse>> GetById(int id)
    {
        var spot = await _service.GetByIdAsync(id);
        return spot == null ? NotFound() : Ok(spot);
    }

    [HttpGet("search")]
    public async Task<ActionResult<IEnumerable<ParkingSpotResponse>>> Search(
        [FromQuery] double lat,
        [FromQuery] double lng,
        [FromQuery] double radius = 5.0)
    {
        var spots = await _service.SearchByLocationAsync(lat, lng, radius);
        return Ok(spots);
    }

    /// <summary>Spots that can be booked for the whole period, optionally near a point.</summary>
    [HttpGet("available")]
    public async Task<ActionResult<IEnumerable<ParkingSpotResponse>>> GetAvailable(
        [FromQuery] DateTime start,
        [FromQuery] DateTime end,
        [FromQuery] double? lat,
        [FromQuery] double? lng,
        [FromQuery] double radius = 5.0)
    {
        var result = await _service.SearchAvailableAsync(start, end, lat, lng, radius);
        return result.Success ? Ok(result.Value) : BadRequest(new { error = result.Error });
    }

    [HttpGet("my")]
    [Authorize(Roles = Roles.Owner)]
    public async Task<ActionResult<IEnumerable<ParkingSpotResponse>>> GetMySpots()
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;
        var spots = await _service.GetByOwnerAsync(userId);
        return Ok(spots);
    }

    [HttpPost]
    [Authorize(Roles = Roles.Owner)]
    public async Task<ActionResult<ParkingSpotResponse>> Create([FromBody] CreateParkingSpotRequest request)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;
        var result = await _service.CreateAsync(userId, request);
        return result.Success
            ? CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value)
            : BadRequest(new { error = result.Error, errors = result.Errors });
    }

    /// <summary>400 with { error, errors[] } for invalid data, 404 when the spot is not yours.</summary>
    [HttpPut("{id}")]
    [Authorize(Roles = Roles.Owner)]
    public async Task<ActionResult<ParkingSpotResponse>> Update(int id, [FromBody] UpdateParkingSpotRequest request)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;
        var result = await _service.UpdateAsync(id, userId, request);
        if (result.Success) return Ok(result.Value);
        return result.ErrorType == ServiceErrorType.NotFound
            ? NotFound()
            : BadRequest(new { error = result.Error, errors = result.Errors });
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = Roles.Owner)]
    public async Task<IActionResult> Delete(int id)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;
        var deleted = await _service.DeleteAsync(id, userId);
        return deleted ? NoContent() : NotFound();
    }
}
