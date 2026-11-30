using SpotPark.Domain.Enums;

namespace SpotPark.Domain.Entities;

public class Payment
{
    public int Id { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "PLN";
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;

    /// <summary>Our unique identifier of a payment attempt, sent to the gateway (Przelewy24 "sessionId").</summary>
    public string SessionId { get; set; } = string.Empty;

    /// <summary>Transaction number assigned by the gateway (Przelewy24 "orderId"), known after payment.</summary>
    public string? TransactionId { get; set; }

    public PaymentMethod Method { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? PaidAt { get; set; }

    public int ReservationId { get; set; }
    public Reservation Reservation { get; set; } = null!;
}
