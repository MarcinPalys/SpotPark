using SpotPark.Application.Common;
using SpotPark.Application.DTOs.ParkingSpots;

namespace SpotPark.Application.Interfaces;

public interface IParkingSpotService
{
    Task<IEnumerable<ParkingSpotResponse>> GetAllAsync();
    Task<ParkingSpotResponse?> GetByIdAsync(int id);
    Task<ServiceResult<ParkingSpotResponse>> CreateAsync(string ownerId, CreateParkingSpotRequest request);
    Task<ServiceResult<ParkingSpotResponse>> UpdateAsync(int id, string ownerId, UpdateParkingSpotRequest request);
    Task<bool> DeleteAsync(int id, string ownerId);
    Task<IEnumerable<ParkingSpotResponse>> SearchByLocationAsync(double latitude, double longitude, double radiusKm);
    Task<IEnumerable<ParkingSpotResponse>> GetByOwnerAsync(string ownerId);

    /// <summary>
    /// Spots bookable for the whole [start, end) period: covered by availability windows and free of reservations.
    /// Optionally limited to a radius around a point.
    /// </summary>
    Task<ServiceResult<IEnumerable<ParkingSpotResponse>>> SearchAvailableAsync(
        DateTime start, DateTime end, double? latitude, double? longitude, double radiusKm);
}
