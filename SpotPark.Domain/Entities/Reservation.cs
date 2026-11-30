using SpotPark.Domain.Enums;

namespace SpotPark.Domain.Entities;

public class Reservation
{
    public int Id { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public decimal TotalCost { get; set; }
    public ReservationStatus Status { get; set; } = ReservationStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// While the reservation is Pending, the time by which it has to be paid.
    /// Unpaid reservations past this moment are cancelled and free the spot again.
    /// </summary>
    public DateTime? PaymentDeadline { get; set; }

    public string DriverId { get; set; } = string.Empty;

    public int ParkingSpotId { get; set; }
    public ParkingSpot ParkingSpot { get; set; } = null!;

    public Payment? Payment { get; set; }
}
