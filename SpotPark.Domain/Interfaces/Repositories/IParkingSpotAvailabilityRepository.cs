using SpotPark.Domain.Entities;

namespace SpotPark.Domain.Interfaces.Repositories;

public interface IParkingSpotAvailabilityRepository : IRepository<ParkingSpotAvailability>
{
    /// <summary>Windows of the spot, ordered by start; optionally only those overlapping [from, to).</summary>
    Task<IEnumerable<ParkingSpotAvailability>> GetBySpotAsync(int parkingSpotId, DateTime? from = null, DateTime? to = null);

    Task<bool> HasOverlapAsync(int parkingSpotId, DateTime start, DateTime end);
}
