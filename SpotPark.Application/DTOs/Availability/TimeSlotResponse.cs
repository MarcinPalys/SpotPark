namespace SpotPark.Application.DTOs.Availability;

/// <summary>A period in which the spot can still be reserved (availability minus existing reservations).</summary>
public class TimeSlotResponse
{
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
}
