using Microsoft.EntityFrameworkCore;
using SpotPark.Domain.Entities;
using SpotPark.Domain.Enums;
using SpotPark.Domain.Interfaces.Repositories;
using SpotPark.Infrastructure.Persistence;

namespace SpotPark.Infrastructure.Repositories;

public class ReservationRepository : Repository<Reservation>, IReservationRepository
{
    private readonly SpotParkDbContext _context;

    public ReservationRepository(SpotParkDbContext context) : base(context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Reservation>> GetByDriverAsync(string driverId)
    {
        return await _context.Reservations
            .Where(r => r.DriverId == driverId)
            .Include(r => r.ParkingSpot)
            .Include(r => r.Payment)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();
    }

    public async Task<IEnumerable<Reservation>> GetByParkingSpotAsync(int parkingSpotId)
    {
        return await _context.Reservations
            .Where(r => r.ParkingSpotId == parkingSpotId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();
    }

    public async Task<Reservation?> GetByIdWithDetailsAsync(int id)
    {
        return await _context.Reservations
            .Where(r => r.Id == id)
            .Include(r => r.ParkingSpot)
            .Include(r => r.Payment)
            .FirstOrDefaultAsync();
    }

    public async Task<IEnumerable<Reservation>> GetActiveOverlappingAsync(int parkingSpotId, DateTime start, DateTime end)
    {
        return await _context.Reservations
            .Where(r => r.ParkingSpotId == parkingSpotId &&
                        r.Status != ReservationStatus.Cancelled &&
                        r.StartDate < end && r.EndDate > start)
            .OrderBy(r => r.StartDate)
            .ToListAsync();
    }

    public async Task<IEnumerable<Reservation>> GetExpiredPendingAsync(DateTime now)
    {
        return await _context.Reservations
            .Where(r => r.Status == ReservationStatus.Pending &&
                        r.PaymentDeadline != null && r.PaymentDeadline <= now)
            .Include(r => r.Payment)
            .ToListAsync();
    }
}
