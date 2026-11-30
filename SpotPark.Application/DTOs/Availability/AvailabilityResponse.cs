namespace SpotPark.Application.DTOs.Availability;

public class AvailabilityResponse
{
    public int Id { get; set; }
    public int ParkingSpotId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
}
