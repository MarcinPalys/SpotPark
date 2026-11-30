using SpotPark.Application.Common;
using SpotPark.Application.DTOs.Payments;

namespace SpotPark.Application.Interfaces;

public interface IPaymentService
{
    /// <summary>Starts (or retries) payment of the driver's pending reservation and returns the gateway redirect URL.</summary>
    Task<ServiceResult<PaymentResponse>> StartAsync(int reservationId, string userId);

    Task<ServiceResult<PaymentResponse>> GetAsync(int paymentId, string userId);

    /// <summary>
    /// Handles a gateway notification: checks signature and amount, verifies the transaction with the
    /// gateway and confirms the reservation. Safe to call more than once for the same payment.
    /// </summary>
    Task<ServiceResult<bool>> HandleNotificationAsync(string body);

    /// <summary>Cancels pending reservations whose payment deadline passed. Returns how many were cancelled.</summary>
    Task<int> ExpireUnpaidReservationsAsync();
}
