using Microsoft.Extensions.Options;
using SpotPark.Application.Common;
using SpotPark.Application.DTOs.Payments;
using SpotPark.Application.Interfaces;
using SpotPark.Domain.Entities;
using SpotPark.Domain.Enums;
using SpotPark.Domain.Interfaces.Repositories;

namespace SpotPark.Application.Services;

/// <summary>
/// Payment flow: reservation is created as Pending with a deadline → driver starts the payment and is
/// redirected to the gateway → gateway notifies us → we verify the transaction → reservation becomes Confirmed.
/// Unpaid reservations are cancelled after the deadline, which frees the time slot.
/// </summary>
public class PaymentService : IPaymentService
{
    /// <summary>Extra time after the deadline for notifications of payments made at the last moment.</summary>
    public static readonly TimeSpan NotificationGrace = TimeSpan.FromMinutes(5);

    private readonly IPaymentRepository _paymentRepository;
    private readonly IReservationRepository _reservationRepository;
    private readonly IPaymentGateway _gateway;
    private readonly IIdentityService _identityService;
    private readonly PaymentOptions _options;
    private readonly TimeProvider _timeProvider;

    public PaymentService(
        IPaymentRepository paymentRepository,
        IReservationRepository reservationRepository,
        IPaymentGateway gateway,
        IIdentityService identityService,
        IOptions<PaymentOptions> options,
        TimeProvider timeProvider)
    {
        _paymentRepository = paymentRepository;
        _reservationRepository = reservationRepository;
        _gateway = gateway;
        _identityService = identityService;
        _options = options.Value;
        _timeProvider = timeProvider;
    }

    private DateTime UtcNow => _timeProvider.GetUtcNow().UtcDateTime;

    public async Task<ServiceResult<PaymentResponse>> StartAsync(int reservationId, string userId)
    {
        var reservation = await _reservationRepository.GetByIdWithDetailsAsync(reservationId);
        if (reservation == null || reservation.DriverId != userId)
            return ServiceResult<PaymentResponse>.NotFound("Reservation not found");

        if (reservation.Status == ReservationStatus.Confirmed || reservation.Payment?.Status == PaymentStatus.Completed)
            return ServiceResult<PaymentResponse>.Conflict("Reservation is already paid");
        if (reservation.Status != ReservationStatus.Pending)
            return ServiceResult<PaymentResponse>.Conflict("Reservation is no longer awaiting payment");

        var now = UtcNow;
        if (reservation.PaymentDeadline is { } deadline && deadline <= now)
            return ServiceResult<PaymentResponse>.Conflict("Payment time for this reservation has expired");

        // One payment row per reservation; a retry starts a new gateway session on the same row.
        var payment = reservation.Payment;
        if (payment == null)
        {
            payment = new Payment { ReservationId = reservation.Id };
            await _paymentRepository.AddAsync(payment);
        }

        payment.SessionId = $"SP-{reservation.Id}-{Guid.NewGuid():N}";
        payment.Amount = reservation.TotalCost;
        payment.Currency = _options.Currency;
        payment.Status = PaymentStatus.Pending;
        payment.Method = _gateway.Method;
        payment.TransactionId = null;
        payment.CreatedAt = now;
        await _paymentRepository.SaveChangesAsync();

        var user = await _identityService.GetUserByIdAsync(userId);
        var minutesLeft = reservation.PaymentDeadline is { } d
            ? Math.Max(1, (int)Math.Ceiling((d - now).TotalMinutes))
            : _options.PaymentDeadlineMinutes;
        var separator = _options.ReturnUrl.Contains('?') ? '&' : '?';

        GatewayRegistration registration;
        try
        {
            registration = await _gateway.RegisterAsync(new GatewayRegisterRequest(
                payment.SessionId,
                ToMinorUnits(payment.Amount),
                payment.Currency,
                $"SpotPark - rezerwacja #{reservation.Id}",
                user?.Email ?? string.Empty,
                $"{_options.ReturnUrl}{separator}paymentId={payment.Id}",
                minutesLeft));
        }
        catch (Exception)
        {
            payment.Status = PaymentStatus.Failed;
            await _paymentRepository.SaveChangesAsync();
            return ServiceResult<PaymentResponse>.Unavailable("Payment gateway is unavailable, please try again");
        }

        return ServiceResult<PaymentResponse>.Ok(MapToResponse(payment, reservation, registration.RedirectUrl));
    }

    public async Task<ServiceResult<PaymentResponse>> GetAsync(int paymentId, string userId)
    {
        var payment = await _paymentRepository.GetByIdWithReservationAsync(paymentId);
        if (payment == null || payment.Reservation.DriverId != userId)
            return ServiceResult<PaymentResponse>.NotFound("Payment not found");

        return ServiceResult<PaymentResponse>.Ok(MapToResponse(payment, payment.Reservation, null));
    }

    public async Task<ServiceResult<bool>> HandleNotificationAsync(string body)
    {
        var notification = _gateway.ParseNotification(body);
        if (notification == null)
            return ServiceResult<bool>.Invalid("Invalid notification");

        var payment = await _paymentRepository.GetBySessionIdAsync(notification.SessionId);
        if (payment == null)
            return ServiceResult<bool>.NotFound("Payment not found");

        if (payment.Status == PaymentStatus.Completed)
            return ServiceResult<bool>.Ok(true); // repeated notification

        if (notification.AmountMinor != ToMinorUnits(payment.Amount) ||
            !string.Equals(notification.Currency, payment.Currency, StringComparison.OrdinalIgnoreCase))
            return ServiceResult<bool>.Invalid("Amount or currency does not match the payment");

        var reservation = payment.Reservation;
        if (reservation.Status != ReservationStatus.Pending)
        {
            // Not verifying leaves the money with the payer (Przelewy24 does not settle unverified transactions).
            payment.Status = PaymentStatus.Failed;
            await _paymentRepository.SaveChangesAsync();
            return ServiceResult<bool>.Conflict("Reservation is no longer awaiting payment");
        }

        bool verified;
        try
        {
            verified = await _gateway.VerifyAsync(notification);
        }
        catch (Exception)
        {
            verified = false;
        }

        if (!verified)
            return ServiceResult<bool>.Unavailable("Transaction verification failed");

        payment.Status = PaymentStatus.Completed;
        payment.TransactionId = notification.OrderId.ToString();
        payment.PaidAt = UtcNow;
        reservation.Status = ReservationStatus.Confirmed;
        reservation.PaymentDeadline = null;
        await _paymentRepository.SaveChangesAsync();

        return ServiceResult<bool>.Ok(true);
    }

    public async Task<int> ExpireUnpaidReservationsAsync()
    {
        var expired = (await _reservationRepository.GetExpiredPendingAsync(UtcNow - NotificationGrace)).ToList();
        foreach (var reservation in expired)
        {
            reservation.Status = ReservationStatus.Cancelled;
            if (reservation.Payment is { Status: PaymentStatus.Pending } payment)
                payment.Status = PaymentStatus.Failed;
        }

        if (expired.Count > 0)
            await _reservationRepository.SaveChangesAsync();

        return expired.Count;
    }

    private static int ToMinorUnits(decimal amount) => (int)Math.Round(amount * 100, MidpointRounding.AwayFromZero);

    private static PaymentResponse MapToResponse(Payment p, Reservation r, string? redirectUrl) => new()
    {
        Id = p.Id,
        ReservationId = p.ReservationId,
        Amount = p.Amount,
        Currency = p.Currency,
        Status = p.Status,
        Method = p.Method,
        CreatedAt = p.CreatedAt,
        PaidAt = p.PaidAt,
        ReservationStatus = r.Status,
        RedirectUrl = redirectUrl
    };
}
