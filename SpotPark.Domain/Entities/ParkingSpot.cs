namespace SpotPark.Domain.Entities;

public class ParkingSpot
{
    // Limits shared by API validation and database constraints.
    public const int TitleMaxLength = 100;
    public const int AddressMaxLength = 200;
    public const int DescriptionMaxLength = 2000;
    public const decimal MaxPricePerHour = 1000m;

    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public decimal PricePerHour { get; set; }
    public bool IsAvailable { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public string OwnerId { get; set; } = string.Empty;

    public ICollection<ParkingSpotImage> Images { get; set; } = new List<ParkingSpotImage>();
    public ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
    public ICollection<Review> Reviews { get; set; } = new List<Review>();
    public ICollection<ParkingSpotAvailability> Availabilities { get; set; } = new List<ParkingSpotAvailability>();
}
