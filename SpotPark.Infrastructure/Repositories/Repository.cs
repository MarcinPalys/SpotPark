using Microsoft.EntityFrameworkCore;
using Npgsql;
using SpotPark.Domain.Exceptions;
using SpotPark.Domain.Interfaces.Repositories;
using SpotPark.Infrastructure.Persistence;

namespace SpotPark.Infrastructure.Repositories;

public class Repository<T> : IRepository<T> where T : class
{
    private readonly SpotParkDbContext _context;
    private readonly DbSet<T> _dbSet;

    public Repository(SpotParkDbContext context)
    {
        _context = context;
        _dbSet = context.Set<T>();
    }

    public async Task<T?> GetByIdAsync(int id) => await _dbSet.FindAsync(id);
    public async Task<IEnumerable<T>> GetAllAsync() => await _dbSet.ToListAsync();
    public async Task AddAsync(T entity) => await _dbSet.AddAsync(entity);
    public void Update(T entity) => _dbSet.Update(entity);
    public void Delete(T entity) => _dbSet.Remove(entity);

    public async Task SaveChangesAsync()
    {
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ExclusionViolation } pg)
        {
            // Forget the rejected changes so the DbContext stays usable for the rest of the request.
            foreach (var entry in ex.Entries)
                entry.State = EntityState.Detached;
            throw new OverlapConflictException(pg.ConstraintName ?? "exclusion constraint", ex);
        }
    }
}
