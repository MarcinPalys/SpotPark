using SpotPark.Domain.Entities;
using SpotPark.Domain.Enums;
using SpotPark.Domain.Interfaces.Repositories;

namespace SpotPark.UnitTests.TestDoubles;

/// <summary>Shared in-memory "database" so repositories can resolve navigation properties like EF would.</summary>
public class InMemoryStore
{
    public InMemoryStore()
    {
        Spots = new InMemoryParkingSpotRepository();
        Availability = new InMemoryAvailabilityRepository();
        Reservations = new InMemoryReservationRepository(this);
        Payments = new InMemoryPaymentRepository(this);
    }

    public InMemoryParkingSpotRepository Spots { get; }
    public InMemoryAvailabilityRepository Availability { get; }
    public InMemoryReservationRepository Reservations { get; }
    public InMemoryPaymentRepository Payments { get; }

    public ParkingSpot AddSpot(string ownerId = "owner", decimal pricePerHour = 10m, bool isAvailable = true)
    {
        var spot = new ParkingSpot { OwnerId = ownerId, PricePerHour = pricePerHour, IsAvailable = isAvailable, Title = "Garaż" };
        Spots.AddAsync(spot).GetAwaiter().GetResult();
        return spot;
    }

    public ParkingSpotAvailability AddWindow(int spotId, DateTime start, DateTime end)
    {
        var window = new ParkingSpotAvailability { ParkingSpotId = spotId, StartDate = start, EndDate = end };
        Availability.AddAsync(window).GetAwaiter().GetResult();
        return window;
    }
}

public class InMemoryRepository<T> : IRepository<T> where T : class
{
    private int _nextId = 1;
    public List<T> Items { get; } = new();

    private static int IdOf(T entity) => (int)typeof(T).GetProperty("Id")!.GetValue(entity)!;

    public Task<T?> GetByIdAsync(int id) => Task.FromResult(Items.FirstOrDefault(e => IdOf(e) == id));
    public Task<IEnumerable<T>> GetAllAsync() => Task.FromResult<IEnumerable<T>>(Items.ToList());

    public Task AddAsync(T entity)
    {
        typeof(T).GetProperty("Id")!.SetValue(entity, _nextId++);
        Items.Add(entity);
        return Task.CompletedTask;
    }

    public void Update(T entity) { }
    public void Delete(T entity) => Items.Remove(entity);

    /// <summary>When set, the next save throws it (e.g. a database constraint violation) and rolls back the last add.</summary>
    public Exception? FailNextSave { get; set; }

    public Task SaveChangesAsync()
    {
        if (FailNextSave is { } ex)
        {
            FailNextSave = null;
            Items.RemoveAt(Items.Count - 1);
            throw ex;
        }
        return Task.CompletedTask;
    }
}

public class InMemoryParkingSpotRepository : InMemoryRepository<ParkingSpot>, IParkingSpotRepository
{
    public Task<IEnumerable<ParkingSpot>> GetAllWithDetailsAsync() => GetAllAsync();
    public Task<ParkingSpot?> GetByIdWithDetailsAsync(int id) => GetByIdAsync(id);

    public Task<IEnumerable<ParkingSpot>> GetByLocationAsync(double latitude, double longitude, double radiusKm) =>
        throw new NotSupportedException();

    public Task<IEnumerable<ParkingSpot>> GetAvailableByDateAsync(DateTime startDate, DateTime endDate) =>
        throw new NotSupportedException("Covered by integration tests (EF query).");

    public Task<IEnumerable<ParkingSpot>> GetByOwnerAsync(string userId) =>
        Task.FromResult<IEnumerable<ParkingSpot>>(Items.Where(s => s.OwnerId == userId).ToList());
}

public class InMemoryAvailabilityRepository : InMemoryRepository<ParkingSpotAvailability>, IParkingSpotAvailabilityRepository
{
    public Task<IEnumerable<ParkingSpotAvailability>> GetBySpotAsync(int parkingSpotId, DateTime? from = null, DateTime? to = null) =>
        Task.FromResult<IEnumerable<ParkingSpotAvailability>>(Items
            .Where(a => a.ParkingSpotId == parkingSpotId && (from == null || a.EndDate > from) && (to == null || a.StartDate < to))
            .OrderBy(a => a.StartDate)
            .ToList());

    public Task<bool> HasOverlapAsync(int parkingSpotId, DateTime start, DateTime end) =>
        Task.FromResult(Items.Any(a => a.ParkingSpotId == parkingSpotId && a.StartDate < end && a.EndDate > start));
}

public class InMemoryReservationRepository(InMemoryStore store) : InMemoryRepository<Reservation>, IReservationRepository
{
    private Reservation Link(Reservation r)
    {
        r.Payment = store.Payments.Items.FirstOrDefault(p => p.ReservationId == r.Id);
        r.ParkingSpot = store.Spots.Items.FirstOrDefault(s => s.Id == r.ParkingSpotId)!;
        return r;
    }

    public Task<IEnumerable<Reservation>> GetByDriverAsync(string driverId) =>
        Task.FromResult<IEnumerable<Reservation>>(Items.Where(r => r.DriverId == driverId).Select(Link).ToList());

    public Task<IEnumerable<Reservation>> GetByParkingSpotAsync(int parkingSpotId) =>
        Task.FromResult<IEnumerable<Reservation>>(Items.Where(r => r.ParkingSpotId == parkingSpotId).ToList());

    public Task<Reservation?> GetByIdWithDetailsAsync(int id) =>
        Task.FromResult(Items.FirstOrDefault(r => r.Id == id) is { } r ? Link(r) : null);

    public Task<IEnumerable<Reservation>> GetActiveOverlappingAsync(int parkingSpotId, DateTime start, DateTime end) =>
        Task.FromResult<IEnumerable<Reservation>>(Items
            .Where(r => r.ParkingSpotId == parkingSpotId && r.Status != ReservationStatus.Cancelled &&
                        r.StartDate < end && r.EndDate > start)
            .OrderBy(r => r.StartDate)
            .ToList());

    public Task<IEnumerable<Reservation>> GetExpiredPendingAsync(DateTime now) =>
        Task.FromResult<IEnumerable<Reservation>>(Items
            .Where(r => r.Status == ReservationStatus.Pending && r.PaymentDeadline != null && r.PaymentDeadline <= now)
            .Select(Link)
            .ToList());
}

public class InMemoryPaymentRepository(InMemoryStore store) : InMemoryRepository<Payment>, IPaymentRepository
{
    private Payment Link(Payment p)
    {
        p.Reservation = store.Reservations.Items.Single(r => r.Id == p.ReservationId);
        return p;
    }

    public Task<Payment?> GetBySessionIdAsync(string sessionId) =>
        Task.FromResult(Items.FirstOrDefault(p => p.SessionId == sessionId) is { } p ? Link(p) : null);

    public Task<Payment?> GetByReservationIdAsync(int reservationId) =>
        Task.FromResult(Items.FirstOrDefault(p => p.ReservationId == reservationId));

    public Task<Payment?> GetByIdWithReservationAsync(int id) =>
        Task.FromResult(Items.FirstOrDefault(p => p.Id == id) is { } p ? Link(p) : null);
}
