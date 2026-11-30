using Microsoft.EntityFrameworkCore;
using SpotPark.Domain.Entities;
using SpotPark.Domain.Enums;
using SpotPark.Domain.Interfaces.Repositories;
using SpotPark.Domain.Services;
using SpotPark.Infrastructure.Persistence;

namespace SpotPark.Infrastructure.Repositories;

public class ParkingSpotRepository : Repository<ParkingSpot>, IParkingSpotRepository
{
    private readonly SpotParkDbContext _context;

    public ParkingSpotRepository(SpotParkDbContext context) : base(context)
    {
        _context = context;
    }

    public async Task<IEnumerable<ParkingSpot>> GetAllWithDetailsAsync()
    {
        return await _context.ParkingSpots
            .Include(p => p.Images)
            .Include(p => p.Reviews)
            .ToListAsync();
    }

    public async Task<ParkingSpot?> GetByIdWithDetailsAsync(int id)
    {
        return await _context.ParkingSpots
            .Where(p => p.Id == id)
            .Include(p => p.Images)
            .Include(p => p.Reviews)
            .FirstOrDefaultAsync();
    }

    public async Task<IEnumerable<ParkingSpot>> GetByLocationAsync(double latitude, double longitude, double radiusKm)
    {
        var spots = await _context.ParkingSpots.Include(p => p.Images).ToListAsync();
        return spots.Where(p => GeoDistance.Kilometres(p.Latitude, p.Longitude, latitude, longitude) <= radiusKm);
    }

    public async Task<IEnumerable<ParkingSpot>> GetAvailableByDateAsync(DateTime startDate, DateTime endDate)
    {
        // The database narrows the candidates: active spot, no conflicting reservation and at least
        // one availability window touching the range. Whether the windows cover the whole range
        // (possibly as several back-to-back windows) is checked in memory.
        var candidates = await _context.ParkingSpots
            .Where(p => p.IsAvailable &&
                        p.Availabilities.Any(a => a.StartDate < endDate && a.EndDate > startDate) &&
                        !p.Reservations.Any(r =>
                            r.Status != ReservationStatus.Cancelled &&
                            r.StartDate < endDate && r.EndDate > startDate))
            .Include(p => p.Images)
            .Include(p => p.Reviews)
            .Include(p => p.Availabilities.Where(a => a.StartDate < endDate && a.EndDate > startDate))
            .AsSplitQuery()
            .ToListAsync();

        return candidates.Where(p => TimeRangeCalculator.Covers(
            p.Availabilities.Select(a => (a.StartDate, a.EndDate)), startDate, endDate));
    }

    public async Task<IEnumerable<ParkingSpot>> GetByOwnerAsync(string userId)
    {
        return await _context.ParkingSpots
            .Where(p => p.OwnerId == userId)
            .Include(p => p.Images)
            .ToListAsync();
    }
}
