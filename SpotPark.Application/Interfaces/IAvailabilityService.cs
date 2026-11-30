using SpotPark.Application.Common;
using SpotPark.Application.DTOs.Availability;

namespace SpotPark.Application.Interfaces;

public interface IAvailabilityService
{
    /// <summary>Availability windows of a spot overlapping [from, to).</summary>
    Task<ServiceResult<IEnumerable<AvailabilityResponse>>> GetWindowsAsync(int parkingSpotId, DateTime? from, DateTime? to);

    /// <summary>Periods that can still be booked: windows minus active reservations, within [from, to).</summary>
    Task<ServiceResult<IEnumerable<TimeSlotResponse>>> GetFreeSlotsAsync(int parkingSpotId, DateTime? from, DateTime? to);

    Task<ServiceResult<AvailabilityResponse>> AddAsync(int parkingSpotId, string ownerId, CreateAvailabilityRequest request);

    Task<ServiceResult<bool>> DeleteAsync(int parkingSpotId, int availabilityId, string ownerId);
}
