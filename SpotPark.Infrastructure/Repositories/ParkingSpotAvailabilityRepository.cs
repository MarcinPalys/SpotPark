using Microsoft.EntityFrameworkCore;
using SpotPark.Domain.Entities;
using SpotPark.Domain.Interfaces.Repositories;
using SpotPark.Infrastructure.Persistence;

namespace SpotPark.Infrastructure.Repositories;

public class ParkingSpotAvailabilityRepository : Repository<ParkingSpotAvailability>, IParkingSpotAvailabilityRepository
{
    private readonly SpotParkDbContext _context;

    public ParkingSpotAvailabilityRepository(SpotParkDbContext context) : base(context)
    {
        _context = context;
    }

    public async Task<IEnumerable<ParkingSpotAvailability>> GetBySpotAsync(int parkingSpotId, DateTime? from = null, DateTime? to = null)
    {
        var query = _context.ParkingSpotAvailabilities.Where(a => a.ParkingSpotId == parkingSpotId);
        if (from.HasValue) query = query.Where(a => a.EndDate > from.Value);
        if (to.HasValue) query = query.Where(a => a.StartDate < to.Value);
        return await query.OrderBy(a => a.StartDate).ToListAsync();
    }

    public async Task<bool> HasOverlapAsync(int parkingSpotId, DateTime start, DateTime end)
    {
        return await _context.ParkingSpotAvailabilities.AnyAsync(a =>
            a.ParkingSpotId == parkingSpotId && a.StartDate < end && a.EndDate > start);
    }
}
