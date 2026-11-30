using Microsoft.EntityFrameworkCore;
using SpotPark.Domain.Entities;
using SpotPark.Domain.Interfaces.Repositories;
using SpotPark.Infrastructure.Persistence;

namespace SpotPark.Infrastructure.Repositories;

public class PaymentRepository : Repository<Payment>, IPaymentRepository
{
    private readonly SpotParkDbContext _context;

    public PaymentRepository(SpotParkDbContext context) : base(context)
    {
        _context = context;
    }

    public async Task<Payment?> GetBySessionIdAsync(string sessionId)
    {
        return await _context.Payments
            .Include(p => p.Reservation)
            .FirstOrDefaultAsync(p => p.SessionId == sessionId);
    }

    public async Task<Payment?> GetByReservationIdAsync(int reservationId)
    {
        return await _context.Payments.FirstOrDefaultAsync(p => p.ReservationId == reservationId);
    }

    public async Task<Payment?> GetByIdWithReservationAsync(int id)
    {
        return await _context.Payments
            .Include(p => p.Reservation)
            .FirstOrDefaultAsync(p => p.Id == id);
    }
}
