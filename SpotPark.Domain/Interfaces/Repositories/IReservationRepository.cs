using SpotPark.Domain.Entities;

namespace SpotPark.Domain.Interfaces.Repositories;

public interface IReservationRepository : IRepository<Reservation>
{
    Task<IEnumerable<Reservation>> GetByDriverAsync(string driverId);
    Task<IEnumerable<Reservation>> GetByParkingSpotAsync(int parkingSpotId);
    Task<Reservation?> GetByIdWithDetailsAsync(int id);

    /// <summary>Non-cancelled reservations of the spot overlapping [start, end), ordered by start.</summary>
    Task<IEnumerable<Reservation>> GetActiveOverlappingAsync(int parkingSpotId, DateTime start, DateTime end);

    /// <summary>Pending (unpaid) reservations whose payment deadline has passed, with their payment.</summary>
    Task<IEnumerable<Reservation>> GetExpiredPendingAsync(DateTime now);
}
