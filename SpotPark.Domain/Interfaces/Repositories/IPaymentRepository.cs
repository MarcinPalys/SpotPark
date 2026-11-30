using SpotPark.Domain.Entities;

namespace SpotPark.Domain.Interfaces.Repositories;

public interface IPaymentRepository : IRepository<Payment>
{
    /// <summary>Payment with its reservation, by the session id sent to the gateway.</summary>
    Task<Payment?> GetBySessionIdAsync(string sessionId);

    Task<Payment?> GetByReservationIdAsync(int reservationId);

    /// <summary>Payment with its reservation.</summary>
    Task<Payment?> GetByIdWithReservationAsync(int id);
}
