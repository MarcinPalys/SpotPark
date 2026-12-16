using SpotPark.Application.Common;
using SpotPark.Application.DTOs.ParkingSpots;
using SpotPark.Application.Interfaces;
using SpotPark.Application.Validation;
using SpotPark.Domain.Entities;
using SpotPark.Domain.Interfaces.Repositories;
using SpotPark.Domain.Services;

namespace SpotPark.Application.Services;

public class ParkingSpotService : IParkingSpotService
{
    private readonly IParkingSpotRepository _repository;

    public ParkingSpotService(IParkingSpotRepository repository)
    {
        _repository = repository;
    }

    public async Task<IEnumerable<ParkingSpotResponse>> GetAllAsync()
    {
        var spots = await _repository.GetAllWithDetailsAsync();
        return spots.Select(MapToResponse);
    }

    public async Task<ParkingSpotResponse?> GetByIdAsync(int id)
    {
        var spot = await _repository.GetByIdWithDetailsAsync(id);
        return spot == null ? null : MapToResponse(spot);
    }

    public async Task<ServiceResult<ParkingSpotResponse>> CreateAsync(string ownerId, CreateParkingSpotRequest request)
    {
        var errors = ParkingSpotValidator.Validate(request.Title, request.Description, request.Address,
            request.PricePerHour, request.Latitude, request.Longitude);
        if (errors.Count > 0)
            return ServiceResult<ParkingSpotResponse>.Invalid(errors);

        var spot = new ParkingSpot
        {
            Title = request.Title.Trim(),
            Description = request.Description?.Trim() ?? string.Empty,
            Address = request.Address.Trim(),
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            PricePerHour = request.PricePerHour,
            OwnerId = ownerId
        };

        await _repository.AddAsync(spot);
        await _repository.SaveChangesAsync();

        return ServiceResult<ParkingSpotResponse>.Ok(MapToResponse(spot));
    }

    public async Task<ServiceResult<ParkingSpotResponse>> UpdateAsync(int id, string ownerId, UpdateParkingSpotRequest request)
    {
        var spot = await _repository.GetByIdAsync(id);
        if (spot == null || spot.OwnerId != ownerId)
            return ServiceResult<ParkingSpotResponse>.NotFound("Parking spot not found");

        var errors = ParkingSpotValidator.Validate(request.Title, request.Description, request.Address, request.PricePerHour);
        if (errors.Count > 0)
            return ServiceResult<ParkingSpotResponse>.Invalid(errors);

        spot.Title = request.Title.Trim();
        spot.Description = request.Description?.Trim() ?? string.Empty;
        spot.Address = request.Address.Trim();
        spot.PricePerHour = request.PricePerHour;
        spot.IsAvailable = request.IsAvailable;

        _repository.Update(spot);
        await _repository.SaveChangesAsync();

        return ServiceResult<ParkingSpotResponse>.Ok(MapToResponse(spot));
    }

    public async Task<bool> DeleteAsync(int id, string ownerId)
    {
        var spot = await _repository.GetByIdAsync(id);
        if (spot == null || spot.OwnerId != ownerId) return false;

        _repository.Delete(spot);
        await _repository.SaveChangesAsync();
        return true;
    }

    public async Task<IEnumerable<ParkingSpotResponse>> SearchByLocationAsync(double latitude, double longitude, double radiusKm)
    {
        var spots = await _repository.GetByLocationAsync(latitude, longitude, radiusKm);
        return spots.Select(MapToResponse);
    }

    public async Task<IEnumerable<ParkingSpotResponse>> GetByOwnerAsync(string ownerId)
    {
        var spots = await _repository.GetByOwnerAsync(ownerId);
        return spots.Select(MapToResponse);
    }

    public async Task<ServiceResult<IEnumerable<ParkingSpotResponse>>> SearchAvailableAsync(
        DateTime start, DateTime end, double? latitude, double? longitude, double radiusKm)
    {
        var startUtc = start.ToUtc();
        var endUtc = end.ToUtc();

        if (startUtc >= endUtc)
            return ServiceResult<IEnumerable<ParkingSpotResponse>>.Invalid("Start date must be before end date");
        if (latitude.HasValue != longitude.HasValue)
            return ServiceResult<IEnumerable<ParkingSpotResponse>>.Invalid("Provide both 'lat' and 'lng', or neither");
        if (radiusKm <= 0)
            return ServiceResult<IEnumerable<ParkingSpotResponse>>.Invalid("Radius must be positive");

        var spots = await _repository.GetAvailableByDateAsync(startUtc, endUtc);

        if (latitude.HasValue && longitude.HasValue)
            spots = spots.Where(p =>
                GeoDistance.Kilometres(p.Latitude, p.Longitude, latitude.Value, longitude.Value) <= radiusKm);

        return ServiceResult<IEnumerable<ParkingSpotResponse>>.Ok(spots.Select(MapToResponse).ToList());
    }

    private static ParkingSpotResponse MapToResponse(ParkingSpot spot) => new()
    {
        Id = spot.Id,
        Title = spot.Title,
        Description = spot.Description,
        Address = spot.Address,
        Latitude = spot.Latitude,
        Longitude = spot.Longitude,
        PricePerHour = spot.PricePerHour,
        IsAvailable = spot.IsAvailable,
        OwnerId = spot.OwnerId,
        CreatedAt = spot.CreatedAt,
        ImageUrls = spot.Images.Select(i => i.ImageUrl).ToList(),
        AverageRating = spot.Reviews.Any() ? spot.Reviews.Average(r => r.Rating) : null,
        ReviewCount = spot.Reviews.Count
    };
}
