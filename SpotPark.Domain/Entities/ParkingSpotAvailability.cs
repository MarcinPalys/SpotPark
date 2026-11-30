namespace SpotPark.Domain.Entities;

/// <summary>
/// A time window in which the owner offers the parking spot for rent.
/// Reservations must fit entirely within the spot's availability windows.
/// </summary>
public class ParkingSpotAvailability
{
    public int Id { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public int ParkingSpotId { get; set; }
    public ParkingSpot ParkingSpot { get; set; } = null!;
}
