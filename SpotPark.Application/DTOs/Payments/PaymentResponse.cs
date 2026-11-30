using SpotPark.Domain.Enums;

namespace SpotPark.Application.DTOs.Payments;

public class PaymentResponse
{
    public int Id { get; set; }
    public int ReservationId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "PLN";
    public PaymentStatus Status { get; set; }
    public PaymentMethod Method { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public ReservationStatus ReservationStatus { get; set; }

    /// <summary>Gateway page the payer should be redirected to (only when a payment is started).</summary>
    public string? RedirectUrl { get; set; }
}
