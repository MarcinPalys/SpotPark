using Microsoft.EntityFrameworkCore;
using SpotPark.Application.Interfaces;

namespace SpotPark.Infrastructure.Persistence;

/// <summary>
/// Row lock on "ParkingSpots" (SELECT … FOR UPDATE) held for the whole check-then-insert. Without it, parallel
/// inserts checked by the EXCLUDE constraints wait on each other's uncommitted rows and PostgreSQL resolves that
/// with deadlocks (40P01); with it, they simply queue per spot. The EXCLUDE constraints remain the final guard.
/// </summary>
public class ParkingSpotLock : IParkingSpotLock
{
    private readonly SpotParkDbContext _context;

    public ParkingSpotLock(SpotParkDbContext context)
    {
        _context = context;
    }

    public async Task<T> RunExclusiveAsync<T>(int parkingSpotId, Func<Task<T>> work)
    {
        if (_context.Database.CurrentTransaction != null)
            return await work(); // already inside a locked unit of work

        await using var transaction = await _context.Database.BeginTransactionAsync();
        await _context.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM \"ParkingSpots\" WHERE \"Id\" = {parkingSpotId} FOR UPDATE");

        var result = await work();

        await transaction.CommitAsync();
        return result;
    }
}
